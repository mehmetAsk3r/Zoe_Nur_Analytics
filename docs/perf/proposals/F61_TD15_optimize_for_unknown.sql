/* =====================================================================
   SalesPulse (ZoeNur Analytics) — F6.1 ÖNERİSİ · TD15 parameter sniffing
   DURUM: ÖNERİ — UYGULANMADI. Kullanıcı onayı olmadan ÇALIŞTIRILMAZ.

   Değişiklik: Q01, Q03 ve Q04 SP'lerindeki tek SELECT'e OPTION (OPTIMIZE FOR UNKNOWN).
              Q02 (usp_SearchOrders) DEĞİŞMEZ (ölçümde hedefin içinde; ipucu sayfa 1000'i kötüleştiriyor).
   Sorgu mantığı, kolonlar, sıralama, doğrulama ve hata kodları AYNEN korunur → sonuçlar değişmez.
   Kanıt: docs/performance.md §10 · docs/perf/results/F61_*.

   Onay sonrası çalıştırma (repo kökünden; Approved=YES olmadan durur):
     sqlcmd -S "MEHMET\SQLEXPRESS" -E -I -C -b -f 65001 -d ZoeNurAnalyticsDb -v Approved=YES -i docs\perf\proposals\F61_TD15_optimize_for_unknown.sql
   Onaylanırsa aynı değişiklik database/05_procedures.sql'e de işlenir (tek kaynak).

   GERİ DÖNÜŞ: database/05_procedures.sql'i yeniden çalıştırmak (CREATE OR ALTER) üç SP'yi bugünkü
               tanımına döndürür. Veri, indeks, izin değişmez.
   ===================================================================== */
:on error exit
SET NOCOUNT ON;
GO
IF DB_NAME() <> N'ZoeNurAnalyticsDb' THROW 50700, N'Prosedürler yalnız ZoeNurAnalyticsDb üzerinde oluşturulur.', 1;
IF N'$(Approved)' <> N'YES'          THROW 50790, N'Bu bir öneridir: kullanıcı onayı (Approved=YES) olmadan çalıştırılmaz.', 1;
GO

CREATE OR ALTER PROCEDURE dbo.usp_GetDashboardKpis
    @StartDate date,
    @EndDate   date
AS
BEGIN
    SET NOCOUNT ON;

    IF @StartDate IS NULL OR @EndDate IS NULL           THROW 50701, N'StartDate ve EndDate zorunludur.', 1;
    IF @StartDate > @EndDate                            THROW 50702, N'StartDate, EndDate''ten sonra olamaz.', 1;
    IF DATEDIFF(day, @StartDate, @EndDate) > 1100       THROW 50703, N'Tarih aralığı en fazla 1.100 gün olabilir.', 1;

    /* Ciro = Σ LineTotal; sipariş düzeyinde saklanan Subtotal üzerinden (D46). COUNT(DISTINCT) yok.
       TD15: plan ilk çağrının tarih aralığına göre derlenmesin (F6.1 ölçümü). */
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

CREATE OR ALTER PROCEDURE dbo.usp_GetTopCategories
    @StartDate date,
    @EndDate   date
AS
BEGIN
    SET NOCOUNT ON;

    IF @StartDate IS NULL OR @EndDate IS NULL           THROW 50701, N'StartDate ve EndDate zorunludur.', 1;
    IF @StartDate > @EndDate                            THROW 50702, N'StartDate, EndDate''ten sonra olamaz.', 1;
    IF DATEDIFF(day, @StartDate, @EndDate) > 1100       THROW 50703, N'Tarih aralığı en fazla 1.100 gün olabilir.', 1;

    /* (sipariş, kategori) ön toplaması; kalem tutarı LineTotal'ın tanımıyla (D47).
       TD15: boş/dar aralıkla derlenen Nested Loops planı geniş aralıkta ×20–40 yavaşlıyordu (F6.1). */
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

CREATE OR ALTER PROCEDURE dbo.usp_GetRepeatCustomerRate
    @StartDate date,
    @EndDate   date
AS
BEGIN
    SET NOCOUNT ON;

    IF @StartDate IS NULL OR @EndDate IS NULL           THROW 50701, N'StartDate ve EndDate zorunludur.', 1;
    IF @StartDate > @EndDate                            THROW 50702, N'StartDate, EndDate''ten sonra olamaz.', 1;
    IF DATEDIFF(day, @StartDate, @EndDate) > 1100       THROW 50703, N'Tarih aralığı en fazla 1.100 gün olabilir.', 1;

    /* Tek geçiş; HAVING = en az bir satın alması olan müşteri (D40).
       TD15: plan ilk çağrının tarih aralığına göre derlenmesin (F6.1 ölçümü). */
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
