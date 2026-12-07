/* =====================================================================
   Zonurix Analytics — 12_top_products_by_units.sql
   F10-B1 · Case D11: satış adedine göre bağımsız ilk 10 ürün.
   Mevcut dbo.usp_GetTopProducts (ciro sıralaması) DEĞİŞTİRİLMEZ.

   Çalıştırma (08 ve 09'dan sonra):
     sqlcmd -S "MEHMET\SQLEXPRESS" -E -I -C -b -f 65001 -d ZoeNurAnalyticsDb -v SelfTest=0 -i database\12_top_products_by_units.sql
     SelfTest=1 → geçici WITHOUT LOGIN kullanıcıyla yetki öz-testi.

   Kurallar:
   - Yalnız parametreli, dinamik SQL yok; veri/şema/indeks değişmez.
   - R1: ciro = Σ(Quantity × UnitPrice), durum 4 (İptal) ve 5 (İade) hariç.
   - Ciro payı paydası aralıktaki tüm uygun ürünlerin toplam cirosudur.
   - Deterministik sıralama: UnitsSold DESC, ProductId.
   ===================================================================== */

:on error exit
SET NOCOUNT ON;
GO

IF DB_NAME() <> N'ZoeNurAnalyticsDb' THROW 50700, N'Prosedür yalnız ZoeNurAnalyticsDb üzerinde oluşturulur.', 1;
GO

CREATE OR ALTER PROCEDURE dbo.usp_GetTopProductsByUnits
    @StartDate date,
    @EndDate   date
AS
BEGIN
    SET NOCOUNT ON;

    IF @StartDate IS NULL OR @EndDate IS NULL           THROW 50701, N'StartDate ve EndDate zorunludur.', 1;
    IF @StartDate > @EndDate                            THROW 50702, N'StartDate, EndDate''ten sonra olamaz.', 1;
    IF DATEDIFF(day, @StartDate, @EndDate) > 1100       THROW 50703, N'Tarih aralığı en fazla 1.100 gün olabilir.', 1;

    SELECT /*SP:D11*/ TOP (10)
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
    JOIN dbo.Products p   ON p.ProductId = x.ProductId
    JOIN dbo.Categories k ON k.CategoryId = p.CategoryId
    ORDER BY x.UnitsSold DESC, x.ProductId
    OPTION (OPTIMIZE FOR UNKNOWN);
END
GO

IF DATABASE_PRINCIPAL_ID(N'app_salespulse_reader') IS NULL
    THROW 50710, N'Rol app_salespulse_reader yok: önce database/08_app_login.sql çalıştırılmalı.', 1;
GO

GRANT EXECUTE ON OBJECT::dbo.usp_GetTopProductsByUnits TO app_salespulse_reader;
PRINT N'İzinler: usp_GetTopProductsByUnits için yalnız EXECUTE (app_salespulse_reader).';
GO

IF $(SelfTest) = 1
BEGIN
    DECLARE @R TABLE (Probe nvarchar(80), Expected int, Actual int);
    DECLARE @e int;
    IF DATABASE_PRINCIPAL_ID(N'app_selftest_f10b1') IS NULL CREATE USER app_selftest_f10b1 WITHOUT LOGIN;
    ALTER ROLE app_salespulse_reader ADD MEMBER app_selftest_f10b1;

    EXECUTE AS USER = N'app_selftest_f10b1';
    BEGIN TRY EXEC dbo.usp_GetTopProductsByUnits @StartDate = '2025-01-01', @EndDate = '2025-01-31'; SET @e = 0; END TRY BEGIN CATCH SET @e = ERROR_NUMBER(); END CATCH
    INSERT @R VALUES (N'EXEC usp_GetTopProductsByUnits', 0, @e);
    BEGIN TRY EXEC dbo.usp_GetTopProductsByUnits @StartDate = '2025-02-01', @EndDate = '2025-01-31'; SET @e = 0; END TRY BEGIN CATCH SET @e = ERROR_NUMBER(); END CATCH
    INSERT @R VALUES (N'usp_GetTopProductsByUnits ters aralık', 50702, @e);
    BEGIN TRY DECLARE @n int = (SELECT COUNT(*) FROM dbo.Products); SET @e = 0; END TRY BEGIN CATCH SET @e = ERROR_NUMBER(); END CATCH
    INSERT @R VALUES (N'SELECT dbo.Products (tablo izni yok)', 229, @e);
    REVERT;

    ALTER ROLE app_salespulse_reader DROP MEMBER app_selftest_f10b1;
    DROP USER app_selftest_f10b1;
    SELECT 'SELFTEST' AS Tag, Probe, Expected, Actual, CASE WHEN Expected = Actual THEN 'OK' ELSE 'FAIL' END AS Result FROM @R;
    IF DATABASE_PRINCIPAL_ID(N'app_selftest_f10b1') IS NOT NULL THROW 50712, N'D11 yetki öz-testi geçici kullanıcı bıraktı.', 1;
    IF EXISTS (SELECT 1 FROM @R WHERE Expected <> Actual) THROW 50711, N'D11 yetki öz-testi BAŞARISIZ.', 1;
END
GO
