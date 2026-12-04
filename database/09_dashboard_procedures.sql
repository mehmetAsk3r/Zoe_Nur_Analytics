/* =====================================================================
   Zonurix Analytics (teknik ad: ZoeNur Analytics) — 09_dashboard_procedures.sql
   F7 · Dashboard'un eksik veri kaynakları (sürüm 1 · 04.12.2026). Mevcut dört prosedüre DOKUNMAZ.

   Çalıştırma (05_procedures.sql ve 08_app_login.sql'den SONRA; rol 08'de oluşur):
     sqlcmd -S "MEHMET\SQLEXPRESS" -E -I -C -b -f 65001 -d ZoeNurAnalyticsDb -v SelfTest=0 -i database\09_dashboard_procedures.sql
     SelfTest=1 → geçici WITHOUT LOGIN kullanıcıyla yetki öz-testi (login OLUŞTURULMAZ; kullanıcı sonunda silinir).

   Prosedürler (kararlar docs/decisions.md D84–D89; veri kaynakları D87):
     usp_GetDataCoverage              veri setinin ilk/son sipariş günü + sipariş sayısı (hazır tarih filtreleri, D81)
     usp_GetMonthlySalesTrend         aylık sipariş adedi ve ciro (aralık Business'ta: bitiş ayı dahil son 12 ay)
     usp_GetTopCities                 ciroya göre ilk 10 teslimat ili + ciro payı
     usp_GetOrderStatusDistribution   5 durumun adedi ve payı (sıfır olan durum da satır olarak döner)
     usp_GetTopProducts               ciroya göre ilk 10 ürün + satış adedi + ciro payı (stok YOK, R3)

   Kurallar (docs/security.md S1–S3, S7–S8 · docs/decisions.md R1):
   - Yalnız parametre; dinamik SQL YOK. Tablo/veri DEĞİŞMEZ; indeks EKLENMEZ.
   - Ciro (R1) = Σ LineTotal, durum 4 (İptal) ve 5 (İade) hariç. Sipariş düzeyinde Subtotal (= Σ LineTotal, D46),
     kalem düzeyinde CAST(Quantity * UnitPrice AS decimal(18,2)) (= LineTotal'ın tanımı, columnstore'da var, D47).
   - Payların paydası aynı aralıktaki TOPLAM ciro (= usp_GetDashboardKpis.Revenue); pay SQL'de hesaplanır.
   - Tarih filtresi diğer raporlarla aynı: OrderDate >= @StartDate AND < @EndDate + 1 gün; hata kodları 50701–50703.
   - TD15 dersi: tarih aralığı alan her ana SELECT'te OPTION (OPTIMIZE FOR UNKNOWN) — plan ilk çağrının aralığına bağlanmaz.
   - Deterministik sıralama (eşitlikte kimlik). Sonuç kolon adları Entity DTO özellik adlarıyla birebir.
   CREATE OR ALTER → tekrar çalıştırılabilir.
   ===================================================================== */

:on error exit
SET NOCOUNT ON;
GO

IF DB_NAME() <> N'ZoeNurAnalyticsDb' THROW 50700, N'Prosedürler yalnız ZoeNurAnalyticsDb üzerinde oluşturulur.', 1;
GO

/* ---------- D01 · Veri kapsamı ---------- */
CREATE OR ALTER PROCEDURE dbo.usp_GetDataCoverage
AS
BEGIN
    SET NOCOUNT ON;

    /* Columnstore (NCCI_Orders) üzerinde tek geçiş; MIN/MAX satır grubu meta verisinden. Boş tabloda tarihler NULL. */
    SELECT /*SP:D01*/
           CAST(MIN(o.OrderDate) AS date) AS FirstOrderDate,
           CAST(MAX(o.OrderDate) AS date) AS LastOrderDate,
           COUNT(*)                       AS TotalOrders
    FROM dbo.Orders o;
END
GO

/* ---------- D02 · Aylık satış trendi ---------- */
CREATE OR ALTER PROCEDURE dbo.usp_GetMonthlySalesTrend
    @StartDate date,
    @EndDate   date
AS
BEGIN
    SET NOCOUNT ON;

    IF @StartDate IS NULL OR @EndDate IS NULL           THROW 50701, N'StartDate ve EndDate zorunludur.', 1;
    IF @StartDate > @EndDate                            THROW 50702, N'StartDate, EndDate''ten sonra olamaz.', 1;
    IF DATEDIFF(day, @StartDate, @EndDate) > 1100       THROW 50703, N'Tarih aralığı en fazla 1.100 gün olabilir.', 1;

    /* Sipariş adedi = tüm durumlar (R1 "Toplam Sipariş"); ciro ve ciroya giren sipariş = durum 4/5 hariç. */
    SELECT /*SP:D02*/
           YEAR(o.OrderDate)                                                AS [Year],
           MONTH(o.OrderDate)                                               AS [Month],
           COUNT(*)                                                         AS OrderCount,
           SUM(CASE WHEN o.Status NOT IN (4, 5) THEN o.Subtotal ELSE 0 END) AS Revenue,
           SUM(CASE WHEN o.Status NOT IN (4, 5) THEN 1 ELSE 0 END)          AS RevenueOrders
    FROM dbo.Orders o
    WHERE o.OrderDate >= @StartDate
      AND o.OrderDate <  DATEADD(day, 1, @EndDate)
    GROUP BY YEAR(o.OrderDate), MONTH(o.OrderDate)
    ORDER BY [Year], [Month]
    OPTION (OPTIMIZE FOR UNKNOWN);
END
GO

/* ---------- D03 · İlk 10 teslimat ili ---------- */
CREATE OR ALTER PROCEDURE dbo.usp_GetTopCities
    @StartDate date,
    @EndDate   date
AS
BEGIN
    SET NOCOUNT ON;

    IF @StartDate IS NULL OR @EndDate IS NULL           THROW 50701, N'StartDate ve EndDate zorunludur.', 1;
    IF @StartDate > @EndDate                            THROW 50702, N'StartDate, EndDate''ten sonra olamaz.', 1;
    IF DATEDIFF(day, @StartDate, @EndDate) > 1100       THROW 50703, N'Tarih aralığı en fazla 1.100 gün olabilir.', 1;

    /* İl = sipariş anındaki teslimat ili (ShipCityId, D20). Pencere fonksiyonu TOP'tan ÖNCE, 81 ilin tamamı
       üzerinden hesaplanır → pay paydası aralığın toplam cirosudur. OrderCount = ciroya giren sipariş. */
    SELECT /*SP:D03*/ TOP (10)
           c.CityId,
           ci.Name               AS CityName,
           c.Revenue,
           c.OrderCount,
           c.RevenueSharePct
    FROM (
        SELECT o.ShipCityId                                                              AS CityId,
               SUM(o.Subtotal)                                                           AS Revenue,
               COUNT(*)                                                                  AS OrderCount,
               CAST(100.0 * SUM(o.Subtotal) / NULLIF(SUM(SUM(o.Subtotal)) OVER (), 0) AS decimal(5,2)) AS RevenueSharePct
        FROM dbo.Orders o
        WHERE o.OrderDate >= @StartDate
          AND o.OrderDate <  DATEADD(day, 1, @EndDate)
          AND o.Status NOT IN (4, 5)
        GROUP BY o.ShipCityId
    ) c
    JOIN dbo.Cities ci ON ci.CityId = c.CityId
    ORDER BY c.Revenue DESC, c.CityId
    OPTION (OPTIMIZE FOR UNKNOWN);
END
GO

/* ---------- D04 · Sipariş durumu dağılımı ---------- */
CREATE OR ALTER PROCEDURE dbo.usp_GetOrderStatusDistribution
    @StartDate date,
    @EndDate   date
AS
BEGIN
    SET NOCOUNT ON;

    IF @StartDate IS NULL OR @EndDate IS NULL           THROW 50701, N'StartDate ve EndDate zorunludur.', 1;
    IF @StartDate > @EndDate                            THROW 50702, N'StartDate, EndDate''ten sonra olamaz.', 1;
    IF DATEDIFF(day, @StartDate, @EndDate) > 1100       THROW 50703, N'Tarih aralığı en fazla 1.100 gün olabilir.', 1;

    /* Beş durumun her biri satır olarak döner (aralıkta olmayan durum = gerçek 0). Pay = adet / tüm siparişler. */
    SELECT /*SP:D04*/
           s.Status,
           ISNULL(g.OrderCount, 0)                                                         AS OrderCount,
           CAST(100.0 * ISNULL(g.OrderCount, 0) / NULLIF(SUM(ISNULL(g.OrderCount, 0)) OVER (), 0) AS decimal(5,2)) AS SharePct
    FROM (VALUES (CAST(1 AS tinyint)), (2), (3), (4), (5)) s (Status)
    LEFT JOIN (
        SELECT o.Status, COUNT(*) AS OrderCount
        FROM dbo.Orders o
        WHERE o.OrderDate >= @StartDate
          AND o.OrderDate <  DATEADD(day, 1, @EndDate)
        GROUP BY o.Status
    ) g ON g.Status = s.Status
    ORDER BY s.Status
    OPTION (OPTIMIZE FOR UNKNOWN);
END
GO

/* ---------- D05 · İlk 10 ürün ---------- */
CREATE OR ALTER PROCEDURE dbo.usp_GetTopProducts
    @StartDate date,
    @EndDate   date
AS
BEGIN
    SET NOCOUNT ON;

    IF @StartDate IS NULL OR @EndDate IS NULL           THROW 50701, N'StartDate ve EndDate zorunludur.', 1;
    IF @StartDate > @EndDate                            THROW 50702, N'StartDate, EndDate''ten sonra olamaz.', 1;
    IF DATEDIFF(day, @StartDate, @EndDate) > 1100       THROW 50703, N'Tarih aralığı en fazla 1.100 gün olabilir.', 1;

    /* Sıralama ciroya göre (eşitlikte ProductId). Stok bilgisi veritabanında YOK (D23) → yerine ciro payı (R3).
       Pay paydası 5.000 ürünün tamamının cirosu = aralığın toplam cirosu. */
    SELECT /*SP:D05*/ TOP (10)
           x.ProductId,
           p.Sku,
           p.Name               AS ProductName,
           k.Name               AS CategoryName,
           x.UnitsSold,
           x.Revenue,
           x.RevenueSharePct
    FROM (
        SELECT d.ProductId,
               SUM(d.Quantity)                                      AS UnitsSold,
               SUM(CAST(d.Quantity * d.UnitPrice AS decimal(18,2))) AS Revenue,
               CAST(100.0 * SUM(CAST(d.Quantity * d.UnitPrice AS decimal(18,2)))
                    / NULLIF(SUM(SUM(CAST(d.Quantity * d.UnitPrice AS decimal(18,2)))) OVER (), 0) AS decimal(5,2)) AS RevenueSharePct
        FROM dbo.Orders o
        JOIN dbo.OrderDetails d ON d.OrderId = o.OrderId
        WHERE o.OrderDate >= @StartDate
          AND o.OrderDate <  DATEADD(day, 1, @EndDate)
          AND o.Status NOT IN (4, 5)
        GROUP BY d.ProductId
    ) x
    JOIN dbo.Products p   ON p.ProductId  = x.ProductId
    JOIN dbo.Categories k ON k.CategoryId = p.CategoryId
    ORDER BY x.Revenue DESC, x.ProductId
    OPTION (OPTIMIZE FOR UNKNOWN);
END
GO

/* ---------- İzinler: mevcut salt okunur rol, yalnız yeni prosedürlerde EXECUTE (S3, en az yetki) ---------- */
IF DATABASE_PRINCIPAL_ID(N'app_salespulse_reader') IS NULL
    THROW 50710, N'Rol app_salespulse_reader yok: önce database/08_app_login.sql çalıştırılmalı.', 1;
GO
GRANT EXECUTE ON OBJECT::dbo.usp_GetDataCoverage            TO app_salespulse_reader;
GRANT EXECUTE ON OBJECT::dbo.usp_GetMonthlySalesTrend       TO app_salespulse_reader;
GRANT EXECUTE ON OBJECT::dbo.usp_GetTopCities               TO app_salespulse_reader;
GRANT EXECUTE ON OBJECT::dbo.usp_GetOrderStatusDistribution TO app_salespulse_reader;
GRANT EXECUTE ON OBJECT::dbo.usp_GetTopProducts             TO app_salespulse_reader;
PRINT N'İzinler: 5 yeni prosedürde EXECUTE (app_salespulse_reader). Tablo izni verilmedi.';
GO

/* ---------- İsteğe bağlı yetki öz-testi (SelfTest=1) ---------- */
IF $(SelfTest) = 1
BEGIN
    DECLARE @R TABLE (Probe nvarchar(60), Expected int, Actual int);
    DECLARE @e int;
    IF DATABASE_PRINCIPAL_ID(N'app_selftest_f7') IS NULL CREATE USER app_selftest_f7 WITHOUT LOGIN;
    ALTER ROLE app_salespulse_reader ADD MEMBER app_selftest_f7;

    EXECUTE AS USER = N'app_selftest_f7';
    BEGIN TRY EXEC dbo.usp_GetDataCoverage; SET @e = 0; END TRY BEGIN CATCH SET @e = ERROR_NUMBER(); END CATCH
    INSERT @R VALUES (N'EXEC usp_GetDataCoverage', 0, @e);
    BEGIN TRY EXEC dbo.usp_GetMonthlySalesTrend @StartDate = '2025-01-01', @EndDate = '2025-01-31'; SET @e = 0; END TRY BEGIN CATCH SET @e = ERROR_NUMBER(); END CATCH
    INSERT @R VALUES (N'EXEC usp_GetMonthlySalesTrend', 0, @e);
    BEGIN TRY EXEC dbo.usp_GetTopCities @StartDate = '2025-01-01', @EndDate = '2025-01-31'; SET @e = 0; END TRY BEGIN CATCH SET @e = ERROR_NUMBER(); END CATCH
    INSERT @R VALUES (N'EXEC usp_GetTopCities', 0, @e);
    BEGIN TRY EXEC dbo.usp_GetOrderStatusDistribution @StartDate = '2025-01-01', @EndDate = '2025-01-31'; SET @e = 0; END TRY BEGIN CATCH SET @e = ERROR_NUMBER(); END CATCH
    INSERT @R VALUES (N'EXEC usp_GetOrderStatusDistribution', 0, @e);
    BEGIN TRY EXEC dbo.usp_GetTopProducts @StartDate = '2025-01-01', @EndDate = '2025-01-31'; SET @e = 0; END TRY BEGIN CATCH SET @e = ERROR_NUMBER(); END CATCH
    INSERT @R VALUES (N'EXEC usp_GetTopProducts', 0, @e);
    BEGIN TRY EXEC dbo.usp_GetTopProducts @StartDate = '2025-02-01', @EndDate = '2025-01-31'; SET @e = 0; END TRY BEGIN CATCH SET @e = ERROR_NUMBER(); END CATCH
    INSERT @R VALUES (N'usp_GetTopProducts ters aralık', 50702, @e);
    BEGIN TRY DECLARE @n int = (SELECT COUNT(*) FROM dbo.Cities); SET @e = 0; END TRY BEGIN CATCH SET @e = ERROR_NUMBER(); END CATCH
    INSERT @R VALUES (N'SELECT dbo.Cities (tablo izni yok)', 229, @e);
    REVERT;

    ALTER ROLE app_salespulse_reader DROP MEMBER app_selftest_f7;
    DROP USER app_selftest_f7;
    SELECT 'SELFTEST' AS Tag, Probe, Expected, Actual, CASE WHEN Expected = Actual THEN 'OK' ELSE 'FAIL' END AS Result FROM @R;
    IF DATABASE_PRINCIPAL_ID(N'app_selftest_f7') IS NOT NULL THROW 50712, N'Geçici test kullanıcısı kaldı.', 1;
    IF EXISTS (SELECT 1 FROM @R WHERE Expected <> Actual) THROW 50711, N'F7 yetki öz-testi BAŞARISIZ.', 1;
END
GO

SELECT 'PROC' AS Tag, name, CONVERT(varchar(19), modify_date, 120) AS ModifiedAt FROM sys.procedures WHERE name LIKE N'usp[_]%' ORDER BY name;
GO
