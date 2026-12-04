/* =====================================================================
   SalesPulse (ZoeNur Analytics) — 05_procedures.sql
   F4 · Aşama D: stored procedure'ler. Gövdeler database/queries/optimized/ ile AYNI mantıktadır.

   Çalıştırma:
     sqlcmd -S "MEHMET\SQLEXPRESS" -E -I -C -b -f 65001 -d ZoeNurAnalyticsDb -i database\05_procedures.sql

   Kurallar (docs/security.md S1–S3, S7–S8):
   - Yalnız parametre; dinamik SQL YOK → SQL injection yüzeyi yok.
   - Girdi doğrulaması: tarih aralığı zorunlu ve sıralı, en fazla 3 yıl (1.100 gün); sayfa boyutu beyaz listesi (25/50/100).
   - Deterministik sıralama; SET NOCOUNT ON; yalnız ekranın ihtiyaç duyduğu kolonlar.
   - Sonuç kolon adları Entity DTO özellik adlarıyla birebir (Dapper eşlemesi).
   - Hata kodları 50700–50709 (THROW, uygulama ProblemDetails'e çevirir).
   - F6.2 · TD15 (parameter sniffing): tarih aralığı alan üç raporun (Q01, Q03, Q04) ana SELECT'inde
     OPTION (OPTIMIZE FOR UNKNOWN) — plan ilk çağrının aralığına göre değil, ortalama yoğunluğa göre derlenir.
     usp_SearchOrders (Q02) bilerek DEĞİŞMEDİ (ipucu sayfa 1000'i kötüleştiriyordu). Kanıt: docs/performance.md §10–§11.
     F6.2 öncesi tanımların bağımsız yedeği: database/rollback/F62_rollback_procedures.sql.
   CREATE OR ALTER → tekrar çalıştırılabilir. Veri değiştirmez.
   ===================================================================== */

:on error exit
SET NOCOUNT ON;
GO

IF DB_NAME() <> N'ZoeNurAnalyticsDb' THROW 50700, N'Prosedürler yalnız ZoeNurAnalyticsDb üzerinde oluşturulur.', 1;
GO

/* ---------- Q01 · Dashboard KPI ---------- */
CREATE OR ALTER PROCEDURE dbo.usp_GetDashboardKpis
    @StartDate date,
    @EndDate   date
AS
BEGIN
    SET NOCOUNT ON;

    IF @StartDate IS NULL OR @EndDate IS NULL           THROW 50701, N'StartDate ve EndDate zorunludur.', 1;
    IF @StartDate > @EndDate                            THROW 50702, N'StartDate, EndDate''ten sonra olamaz.', 1;
    IF DATEDIFF(day, @StartDate, @EndDate) > 1100       THROW 50703, N'Tarih aralığı en fazla 1.100 gün olabilir.', 1;

    /* Ciro = Σ LineTotal; sipariş düzeyinde saklanan Subtotal üzerinden (D46). COUNT(DISTINCT) yok. */
    SELECT /*SP:Q01D*/
           SUM(c.Orders)                                                    AS TotalOrders,
           SUM(c.Revenue)                                                   AS Revenue,
           COUNT(*)                                                         AS CustomerCount,
           SUM(c.RevenueOrders)                                             AS RevenueOrders,
           CAST(SUM(c.Revenue) / NULLIF(SUM(c.RevenueOrders), 0) AS decimal(18,2)) AS AverageBasket
    FROM (
        SELECT o.CustomerId,
               COUNT(*)                                                         AS Orders,
               SUM(CASE WHEN o.Status NOT IN (4, 5) THEN o.Subtotal ELSE 0 END) AS Revenue,
               SUM(CASE WHEN o.Status NOT IN (4, 5) THEN 1 ELSE 0 END)          AS RevenueOrders
        FROM dbo.Orders o
        WHERE o.OrderDate >= @StartDate
          AND o.OrderDate <  DATEADD(day, 1, @EndDate)
        GROUP BY o.CustomerId
    ) c
    OPTION (OPTIMIZE FOR UNKNOWN);
END
GO

/* ---------- Q02 · Order Explorer ---------- */
CREATE OR ALTER PROCEDURE dbo.usp_SearchOrders
    @StartDate  date,
    @EndDate    date,
    @CityId     tinyint,
    @Status     tinyint,
    @PageNumber int = 1,
    @PageSize   int = 50
AS
BEGIN
    SET NOCOUNT ON;

    IF @StartDate IS NULL OR @EndDate IS NULL           THROW 50701, N'StartDate ve EndDate zorunludur.', 1;
    IF @StartDate > @EndDate                            THROW 50702, N'StartDate, EndDate''ten sonra olamaz.', 1;
    IF DATEDIFF(day, @StartDate, @EndDate) > 1100       THROW 50703, N'Tarih aralığı en fazla 1.100 gün olabilir.', 1;
    IF @CityId IS NULL OR @Status IS NULL               THROW 50704, N'CityId ve Status zorunludur.', 1;
    IF @Status NOT BETWEEN 1 AND 5                      THROW 50705, N'Status 1–5 olmalı.', 1;
    IF @PageSize NOT IN (25, 50, 100)                   THROW 50706, N'PageSize yalnız 25, 50 veya 100 olabilir.', 1;
    IF @PageNumber IS NULL OR @PageNumber < 1 OR @PageNumber > 100000
                                                        THROW 50707, N'PageNumber 1–100000 olmalı.', 1;

    /* Önce sayfanın OrderId'leri (indeks: IX_Orders_ShipCity_Status_OrderDate), JOIN'ler yalnız bu satırlara.
       Sıralama: OrderDate DESC, OrderId DESC (benzersiz ikinci anahtar → deterministik). */
    SELECT /*SP:Q02D*/
           o.OrderId,
           o.OrderNo,
           c.Name       AS CustomerName,
           ci.Name      AS CityName,
           o.OrderDate,
           o.TotalAmount,
           p.Method     AS PaymentMethod,
           o.Status
    FROM (
        SELECT po.OrderId
        FROM dbo.Orders po
        WHERE po.OrderDate >= @StartDate
          AND po.OrderDate <  DATEADD(day, 1, @EndDate)
          AND po.ShipCityId = @CityId
          AND po.Status     = @Status
        ORDER BY po.OrderDate DESC, po.OrderId DESC
        OFFSET (@PageNumber - 1) * @PageSize ROWS
        FETCH NEXT @PageSize ROWS ONLY
    ) pg
    JOIN dbo.Orders o    ON o.OrderId    = pg.OrderId
    JOIN dbo.Customers c ON c.CustomerId = o.CustomerId
    JOIN dbo.Cities ci   ON ci.CityId    = o.ShipCityId
    JOIN dbo.Payments p  ON p.OrderId    = o.OrderId
    ORDER BY o.OrderDate DESC, o.OrderId DESC;
END
GO

/* ---------- Q03 · Top 10 Categories ---------- */
CREATE OR ALTER PROCEDURE dbo.usp_GetTopCategories
    @StartDate date,
    @EndDate   date
AS
BEGIN
    SET NOCOUNT ON;

    IF @StartDate IS NULL OR @EndDate IS NULL           THROW 50701, N'StartDate ve EndDate zorunludur.', 1;
    IF @StartDate > @EndDate                            THROW 50702, N'StartDate, EndDate''ten sonra olamaz.', 1;
    IF DATEDIFF(day, @StartDate, @EndDate) > 1100       THROW 50703, N'Tarih aralığı en fazla 1.100 gün olabilir.', 1;

    /* (sipariş, kategori) ön toplaması; kalem tutarı LineTotal'ın tanımıyla (D47). */
    SELECT /*SP:Q03D*/ TOP (10)
           k.CategoryId,
           k.Name            AS CategoryName,
           SUM(oc.Revenue)   AS Revenue,
           SUM(oc.Units)     AS UnitsSold,
           COUNT(*)          AS OrderCount
    FROM (
        SELECT d.OrderId,
               p.CategoryId,
               SUM(CAST(d.Quantity * d.UnitPrice AS decimal(18,2))) AS Revenue,
               SUM(d.Quantity)                                      AS Units
        FROM dbo.Orders o
        JOIN dbo.OrderDetails d ON d.OrderId   = o.OrderId
        JOIN dbo.Products p     ON p.ProductId = d.ProductId
        WHERE o.OrderDate >= @StartDate
          AND o.OrderDate <  DATEADD(day, 1, @EndDate)
          AND o.Status NOT IN (4, 5)
        GROUP BY d.OrderId, p.CategoryId
    ) oc
    JOIN dbo.Categories k ON k.CategoryId = oc.CategoryId
    GROUP BY k.CategoryId, k.Name
    ORDER BY Revenue DESC, k.CategoryId
    OPTION (OPTIMIZE FOR UNKNOWN);
END
GO

/* ---------- Q04 · Repeat Customer Rate ---------- */
CREATE OR ALTER PROCEDURE dbo.usp_GetRepeatCustomerRate
    @StartDate date,
    @EndDate   date
AS
BEGIN
    SET NOCOUNT ON;

    IF @StartDate IS NULL OR @EndDate IS NULL           THROW 50701, N'StartDate ve EndDate zorunludur.', 1;
    IF @StartDate > @EndDate                            THROW 50702, N'StartDate, EndDate''ten sonra olamaz.', 1;
    IF DATEDIFF(day, @StartDate, @EndDate) > 1100       THROW 50703, N'Tarih aralığı en fazla 1.100 gün olabilir.', 1;

    /* Tek geçiş; HAVING = en az bir satın alması olan müşteri (D40). */
    SELECT /*SP:Q04D*/
           COUNT(*)                                           AS PurchasingCustomers,
           SUM(CASE WHEN g.Purchases >= 2 THEN 1 ELSE 0 END)  AS RepeatCustomers,
           CAST(100.0 * SUM(CASE WHEN g.Purchases >= 2 THEN 1 ELSE 0 END) / NULLIF(COUNT(*), 0) AS decimal(5,2)) AS RepeatRatePct
    FROM (
        SELECT o.CustomerId,
               SUM(CASE WHEN o.Status NOT IN (4, 5) THEN 1 ELSE 0 END) AS Purchases
        FROM dbo.Orders o
        WHERE o.OrderDate >= @StartDate
          AND o.OrderDate <  DATEADD(day, 1, @EndDate)
        GROUP BY o.CustomerId
        HAVING SUM(CASE WHEN o.Status NOT IN (4, 5) THEN 1 ELSE 0 END) >= 1
    ) g
    OPTION (OPTIMIZE FOR UNKNOWN);
END
GO

SELECT 'PROC' AS Tag, name, CONVERT(varchar(19), modify_date, 120) AS ModifiedAt FROM sys.procedures WHERE name LIKE N'usp[_]%' ORDER BY name;
GO
