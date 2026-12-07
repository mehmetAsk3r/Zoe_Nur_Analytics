/* =====================================================================
   Zonurix Analytics (teknik ad: ZoeNur Analytics) — 11_sales_intelligence_procedures.sql
   F9-A · Sales Intelligence'ın eksik veri kaynakları (sürüm 1 · 05.12.2026). Mevcut prosedürlere DOKUNMAZ.

   Çalıştırma (05, 08, 09 ve 10'dan SONRA; rol 08'de oluşur):
     sqlcmd -S "MEHMET\SQLEXPRESS" -E -I -C -b -f 65001 -d ZoeNurAnalyticsDb -v SelfTest=0 -i database\11_sales_intelligence_procedures.sql
     SelfTest=1 → geçici WITHOUT LOGIN kullanıcıyla yetki öz-testi (login OLUŞTURULMAZ; kullanıcı sonunda silinir).

   Prosedürler (kararlar docs/decisions.md D117–D118):
     usp_GetTopCustomers          Case §06 S1 · ciroya göre ilk 20 müşteri (sayfalama yok, R10)
     usp_GetCategoryMonthlySales  Case §06 S3 · aralığın cirosuna göre ilk 5 kategorinin aylık ciro ve adedi

   Yeniden kullanılanlar (yeni prosedür YAZILMADI): S2 usp_GetTopCities · S4 usp_GetTopProducts ·
   S5 usp_GetRepeatCustomerRate (HAVING) · S6 dönem karşılaştırması = usp_GetDashboardKpis + usp_GetRepeatCustomerRate,
   iki dönem için Business'ta birleştirilir (D119).

   Kurallar (docs/security.md S1–S3, S7–S8 · docs/decisions.md R1):
   - Yalnız parametre; dinamik SQL YOK. Tablo/veri DEĞİŞMEZ; indeks EKLENMEZ.
   - Ciro (R1) = Σ LineTotal, durum 4 (İptal) ve 5 (İade) hariç. Sipariş düzeyinde Subtotal (= Σ LineTotal, D46),
     kalem düzeyinde CAST(Quantity * UnitPrice AS decimal(18,2)) (= LineTotal'ın tanımı, D47).
   - Pay paydası aynı aralıktaki TOPLAM ciro (= usp_GetDashboardKpis.Revenue); pay SQL'de hesaplanır.
   - Tarih filtresi diğer raporlarla aynı: OrderDate >= @StartDate AND < @EndDate + 1 gün; hata kodları 50701–50703.
   - TD15 dersi: tarih aralığı alan ana SELECT'te OPTION (OPTIMIZE FOR UNKNOWN).
   - Deterministik sıralama (eşitlikte kimlik). Sonuç kolon adları Entity DTO özellik adlarıyla birebir.
   CREATE OR ALTER → tekrar çalıştırılabilir.
   ===================================================================== */

:on error exit
SET NOCOUNT ON;
GO

IF DB_NAME() <> N'ZoeNurAnalyticsDb' THROW 50700, N'Prosedürler yalnız ZoeNurAnalyticsDb üzerinde oluşturulur.', 1;
GO

/* ---------- S1 · İlk 20 müşteri (ciro) ---------- */
CREATE OR ALTER PROCEDURE dbo.usp_GetTopCustomers
    @StartDate date,
    @EndDate   date
AS
BEGIN
    SET NOCOUNT ON;

    IF @StartDate IS NULL OR @EndDate IS NULL           THROW 50701, N'StartDate ve EndDate zorunludur.', 1;
    IF @StartDate > @EndDate                            THROW 50702, N'StartDate, EndDate''ten sonra olamaz.', 1;
    IF DATEDIFF(day, @StartDate, @EndDate) > 1100       THROW 50703, N'Tarih aralığı en fazla 1.100 gün olabilir.', 1;

    /* Müşteri başına ciro (Subtotal, R1) yalnız ciroya giren siparişlerden. Pay penceresi TOP'tan ÖNCE, aralıktaki bütün
       müşteriler üzerinden → payda aralığın toplam cirosu. Ortalama sepet R1 ile aynı: ciro ÷ ciroya giren sipariş (Q01 gibi
       decimal(18,2)'ye CAST). İl = müşterinin GÜNCEL adresi (Customers.CityId); e-posta döndürülmez (gerekmiyor, S12). */
    SELECT /*SP:S01*/ TOP (20)
           c.CustomerId,
           cu.CustomerNo,
           cu.Name                                              AS CustomerName,
           cu.Segment,
           cu.CityId,
           ci.Name                                              AS CityName,
           c.Revenue,
           c.OrderCount,
           CAST(c.Revenue / c.OrderCount AS decimal(18,2))      AS AverageBasket,
           c.RevenueSharePct,
           c.LastOrderDate
    FROM (
        SELECT o.CustomerId,
               SUM(o.Subtotal)                                                           AS Revenue,
               COUNT(*)                                                                  AS OrderCount,
               CAST(MAX(o.OrderDate) AS date)                                            AS LastOrderDate,
               CAST(100.0 * SUM(o.Subtotal) / NULLIF(SUM(SUM(o.Subtotal)) OVER (), 0) AS decimal(5,2)) AS RevenueSharePct
        FROM dbo.Orders o
        WHERE o.OrderDate >= @StartDate
          AND o.OrderDate <  DATEADD(day, 1, @EndDate)
          AND o.Status NOT IN (4, 5)
        GROUP BY o.CustomerId
    ) c
    JOIN dbo.Customers cu ON cu.CustomerId = c.CustomerId
    JOIN dbo.Cities ci    ON ci.CityId     = cu.CityId
    ORDER BY c.Revenue DESC, c.CustomerId
    OPTION (OPTIMIZE FOR UNKNOWN);
END
GO

/* ---------- S3 · Kategorilerin aylık performansı (ilk 5 kategori) ---------- */
CREATE OR ALTER PROCEDURE dbo.usp_GetCategoryMonthlySales
    @StartDate date,
    @EndDate   date
AS
BEGIN
    SET NOCOUNT ON;

    IF @StartDate IS NULL OR @EndDate IS NULL           THROW 50701, N'StartDate ve EndDate zorunludur.', 1;
    IF @StartDate > @EndDate                            THROW 50702, N'StartDate, EndDate''ten sonra olamaz.', 1;
    IF DATEDIFF(day, @StartDate, @EndDate) > 1100       THROW 50703, N'Tarih aralığı en fazla 1.100 gün olabilir.', 1;

    /* Tek geçiş: (ay, kategori) toplamı; kategorinin aralık cirosu ve aralığın toplam cirosu aynı seviyede pencereyle.
       Sıra (CategoryRank) kategori cirosu azalan, eşitlikte CategoryId → her kategoriye ayrı sıra; ilk 5 döner.
       Veri olmayan (ay, kategori) satırı uydurulmaz (D85 ile aynı ilke); doldurma Business'ta yalnız verili aylarda yapılır. */
    SELECT /*SP:S03*/
           y.[Year],
           y.[Month],
           y.CategoryId,
           k.Name                                                                       AS CategoryName,
           y.Revenue,
           y.UnitsSold,
           CAST(y.CategoryRank AS int)                                                  AS CategoryRank,
           y.CategoryRevenue,
           CAST(100.0 * y.CategoryRevenue / NULLIF(y.TotalRevenue, 0) AS decimal(5,2))  AS CategoryRevenueSharePct
    FROM (
        SELECT x.[Year], x.[Month], x.CategoryId, x.Revenue, x.UnitsSold, x.CategoryRevenue, x.TotalRevenue,
               DENSE_RANK() OVER (ORDER BY x.CategoryRevenue DESC, x.CategoryId)        AS CategoryRank
        FROM (
            SELECT YEAR(o.OrderDate)                                                    AS [Year],
                   MONTH(o.OrderDate)                                                   AS [Month],
                   p.CategoryId,
                   SUM(CAST(d.Quantity * d.UnitPrice AS decimal(18,2)))                 AS Revenue,
                   SUM(d.Quantity)                                                      AS UnitsSold,
                   SUM(SUM(CAST(d.Quantity * d.UnitPrice AS decimal(18,2)))) OVER (PARTITION BY p.CategoryId) AS CategoryRevenue,
                   SUM(SUM(CAST(d.Quantity * d.UnitPrice AS decimal(18,2)))) OVER ()    AS TotalRevenue
            FROM dbo.Orders o
            JOIN dbo.OrderDetails d ON d.OrderId   = o.OrderId
            JOIN dbo.Products p     ON p.ProductId = d.ProductId
            WHERE o.OrderDate >= @StartDate
              AND o.OrderDate <  DATEADD(day, 1, @EndDate)
              AND o.Status NOT IN (4, 5)
            GROUP BY YEAR(o.OrderDate), MONTH(o.OrderDate), p.CategoryId
        ) x
    ) y
    JOIN dbo.Categories k ON k.CategoryId = y.CategoryId
    WHERE y.CategoryRank <= 5
    ORDER BY y.CategoryRank, y.[Year], y.[Month]
    OPTION (OPTIMIZE FOR UNKNOWN);
END
GO

/* ---------- İzinler: mevcut salt okunur rol, yalnız yeni prosedürlerde EXECUTE (S3, en az yetki) ---------- */
IF DATABASE_PRINCIPAL_ID(N'app_salespulse_reader') IS NULL
    THROW 50710, N'Rol app_salespulse_reader yok: önce database/08_app_login.sql çalıştırılmalı.', 1;
GO
GRANT EXECUTE ON OBJECT::dbo.usp_GetTopCustomers         TO app_salespulse_reader;
GRANT EXECUTE ON OBJECT::dbo.usp_GetCategoryMonthlySales TO app_salespulse_reader;
PRINT N'İzinler: 2 yeni prosedürde EXECUTE (app_salespulse_reader). Tablo izni verilmedi.';
GO

/* ---------- İsteğe bağlı yetki öz-testi (SelfTest=1) ---------- */
IF $(SelfTest) = 1
BEGIN
    DECLARE @R TABLE (Probe nvarchar(60), Expected int, Actual int);
    DECLARE @e int;
    IF DATABASE_PRINCIPAL_ID(N'app_selftest_f9') IS NULL CREATE USER app_selftest_f9 WITHOUT LOGIN;
    ALTER ROLE app_salespulse_reader ADD MEMBER app_selftest_f9;

    EXECUTE AS USER = N'app_selftest_f9';
    BEGIN TRY EXEC dbo.usp_GetTopCustomers @StartDate = '2025-01-01', @EndDate = '2025-01-31'; SET @e = 0; END TRY BEGIN CATCH SET @e = ERROR_NUMBER(); END CATCH
    INSERT @R VALUES (N'EXEC usp_GetTopCustomers', 0, @e);
    BEGIN TRY EXEC dbo.usp_GetCategoryMonthlySales @StartDate = '2025-01-01', @EndDate = '2025-01-31'; SET @e = 0; END TRY BEGIN CATCH SET @e = ERROR_NUMBER(); END CATCH
    INSERT @R VALUES (N'EXEC usp_GetCategoryMonthlySales', 0, @e);
    BEGIN TRY EXEC dbo.usp_GetTopCustomers @StartDate = '2025-02-01', @EndDate = '2025-01-31'; SET @e = 0; END TRY BEGIN CATCH SET @e = ERROR_NUMBER(); END CATCH
    INSERT @R VALUES (N'usp_GetTopCustomers ters aralık', 50702, @e);
    BEGIN TRY EXEC dbo.usp_GetCategoryMonthlySales @StartDate = '2023-01-01', @EndDate = '2026-01-31'; SET @e = 0; END TRY BEGIN CATCH SET @e = ERROR_NUMBER(); END CATCH
    INSERT @R VALUES (N'usp_GetCategoryMonthlySales 1.100 gün aşımı', 50703, @e);
    BEGIN TRY DECLARE @n int = (SELECT COUNT(*) FROM dbo.Customers); SET @e = 0; END TRY BEGIN CATCH SET @e = ERROR_NUMBER(); END CATCH
    INSERT @R VALUES (N'SELECT dbo.Customers (tablo izni yok)', 229, @e);
    REVERT;

    ALTER ROLE app_salespulse_reader DROP MEMBER app_selftest_f9;
    DROP USER app_selftest_f9;
    SELECT 'SELFTEST' AS Tag, Probe, Expected, Actual, CASE WHEN Expected = Actual THEN 'OK' ELSE 'FAIL' END AS Result FROM @R;
    IF DATABASE_PRINCIPAL_ID(N'app_selftest_f9') IS NOT NULL THROW 50712, N'Geçici test kullanıcısı kaldı.', 1;
    IF EXISTS (SELECT 1 FROM @R WHERE Expected <> Actual) THROW 50711, N'F9 yetki öz-testi BAŞARISIZ.', 1;
END
GO

SELECT 'PROC' AS Tag, name, CONVERT(varchar(19), modify_date, 120) AS ModifiedAt FROM sys.procedures WHERE name LIKE N'usp[_]%' ORDER BY name;
GO
