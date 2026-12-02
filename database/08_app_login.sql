/* =====================================================================
   SalesPulse (ZoeNur Analytics) — 08_app_login.sql
   F4 · Uygulama için en düşük yetkili erişim (docs/security.md S3).

   Tasarım:
   - Veritabanı rolü  app_salespulse_reader : YALNIZ dbo.usp_* prosedürlerinde EXECUTE.
     Tablolara doğrudan SELECT verilmez; prosedürler sahiplik zinciriyle okur.
     INSERT/UPDATE/DELETE ve ALTER şema düzeyinde açıkça DENY.
   - Sunucu login'i ve veritabanı kullanıcısı  salespulse_app  bu role üye olur.
     ⚠️ Login/kullanıcı oluşturma CreateLogin=1 ile çalışır ve KULLANICI ONAYI gerektirir.
     Şifre script'te veya komut satırında YAZILMAZ: ortam değişkeni SALESPULSE_APP_PASSWORD'tan okunur
     (sqlcmd ortam değişkenlerini $(…) olarak görür).

   Çalıştırma:
     # Rol + izinler + öz-test (login yok, onay gerekmez):
     $env:SALESPULSE_APP_PASSWORD = 'unused'
     sqlcmd -S "MEHMET\SQLEXPRESS" -E -I -C -b -f 65001 -d ZoeNurAnalyticsDb -i database\08_app_login.sql -v CreateLogin=0 SelfTest=1
     # Login + kullanıcı (ONAY SONRASI; güçlü şifre ortam değişkeninde):
     sqlcmd ... -v CreateLogin=1 SelfTest=1

   Tekrar çalıştırılabilir; veri değiştirmez. Öz-test geçici bir "WITHOUT LOGIN" kullanıcıyla yapılır
   ve kullanıcı test sonunda (hata olsa da) silinir. Transaction kullanılmaz: yetki hatası (229)
   açık bir transaction'ı "uncommittable" yapar ve test kayıtlarını engeller.
   ===================================================================== */

:on error exit
SET NOCOUNT ON;
GO

IF DB_NAME() <> N'ZoeNurAnalyticsDb' THROW 50800, N'Yalnız ZoeNurAnalyticsDb.', 1;
GO

/* ---------- 1. Rol ve izinler (veritabanı düzeyi) ---------- */
IF DATABASE_PRINCIPAL_ID(N'app_salespulse_reader') IS NULL
BEGIN
    CREATE ROLE app_salespulse_reader AUTHORIZATION dbo;
    PRINT N'Rol oluşturuldu: app_salespulse_reader';
END
GO

GRANT EXECUTE ON OBJECT::dbo.usp_GetDashboardKpis      TO app_salespulse_reader;
GRANT EXECUTE ON OBJECT::dbo.usp_SearchOrders          TO app_salespulse_reader;
GRANT EXECUTE ON OBJECT::dbo.usp_GetTopCategories      TO app_salespulse_reader;
GRANT EXECUTE ON OBJECT::dbo.usp_GetRepeatCustomerRate TO app_salespulse_reader;
DENY INSERT, UPDATE, DELETE, ALTER ON SCHEMA::dbo      TO app_salespulse_reader;
PRINT N'İzinler: 4 prosedürde EXECUTE; dbo şemasında INSERT/UPDATE/DELETE/ALTER DENY.';
GO

/* ---------- 2. Login + kullanıcı (yalnız CreateLogin=1, ONAY GEREKİR) ---------- */
IF $(CreateLogin) = 1
BEGIN
    IF LEN(N'$(SALESPULSE_APP_PASSWORD)') < 16 OR N'$(SALESPULSE_APP_PASSWORD)' = N'unused'
        THROW 50801, N'SALESPULSE_APP_PASSWORD ortam değişkeninde en az 16 karakterlik güçlü bir şifre olmalı.', 1;

    IF SUSER_ID(N'salespulse_app') IS NULL
    BEGIN
        DECLARE @sql nvarchar(400) = N'CREATE LOGIN salespulse_app WITH PASSWORD = N' + QUOTENAME(N'$(SALESPULSE_APP_PASSWORD)', '''')
                                   + N', DEFAULT_DATABASE = ZoeNurAnalyticsDb, CHECK_POLICY = ON, CHECK_EXPIRATION = OFF;';
        EXEC master.sys.sp_executesql @sql;
        PRINT N'Login oluşturuldu: salespulse_app';
    END
    IF DATABASE_PRINCIPAL_ID(N'salespulse_app') IS NULL
    BEGIN
        CREATE USER salespulse_app FOR LOGIN salespulse_app WITH DEFAULT_SCHEMA = dbo;
        PRINT N'Kullanıcı oluşturuldu: salespulse_app';
    END
    IF IS_ROLEMEMBER(N'app_salespulse_reader', N'salespulse_app') = 0
        ALTER ROLE app_salespulse_reader ADD MEMBER salespulse_app;
END
GO

/* ---------- 3. Öz-test (geçici WITHOUT LOGIN kullanıcı; sonunda silinir) ---------- */
IF $(SelfTest) = 1
BEGIN
    DECLARE @R TABLE (Test nvarchar(80), Expected nvarchar(20), Actual nvarchar(40));
    DECLARE @e int;

    IF DATABASE_PRINCIPAL_ID(N'app_selftest') IS NULL CREATE USER app_selftest WITHOUT LOGIN;
    ALTER ROLE app_salespulse_reader ADD MEMBER app_selftest;

    EXECUTE AS USER = N'app_selftest';

    BEGIN TRY EXEC dbo.usp_GetRepeatCustomerRate @StartDate = '2025-01-01', @EndDate = '2025-01-31'; SET @e = 0; END TRY BEGIN CATCH SET @e = ERROR_NUMBER(); END CATCH
    INSERT @R VALUES (N'Prosedür çalıştırma (EXECUTE)', N'izin var', CASE WHEN @e = 0 THEN N'izin var' ELSE CONCAT(N'hata ', @e) END);

    BEGIN TRY DECLARE @x int = (SELECT TOP (1) OrderId FROM dbo.Orders); SET @e = 0; END TRY BEGIN CATCH SET @e = ERROR_NUMBER(); END CATCH
    INSERT @R VALUES (N'Tabloya doğrudan SELECT', N'reddedildi', CASE WHEN @e = 229 THEN N'reddedildi' ELSE CONCAT(N'beklenmedik ', @e) END);

    BEGIN TRY UPDATE dbo.Cities SET Name = Name WHERE CityId = 1; SET @e = 0; END TRY BEGIN CATCH SET @e = ERROR_NUMBER(); END CATCH
    INSERT @R VALUES (N'UPDATE', N'reddedildi', CASE WHEN @e = 229 THEN N'reddedildi' ELSE CONCAT(N'beklenmedik ', @e) END);

    BEGIN TRY DELETE FROM dbo.SeedRuns WHERE 1 = 0; SET @e = 0; END TRY BEGIN CATCH SET @e = ERROR_NUMBER(); END CATCH
    INSERT @R VALUES (N'DELETE', N'reddedildi', CASE WHEN @e = 229 THEN N'reddedildi' ELSE CONCAT(N'beklenmedik ', @e) END);

    BEGIN TRY EXEC (N'CREATE TABLE dbo.zz_selftest (Id int);'); SET @e = 0; END TRY BEGIN CATCH SET @e = ERROR_NUMBER(); END CATCH
    INSERT @R VALUES (N'Tablo oluşturma (DDL)', N'reddedildi', CASE WHEN @e IN (262, 229, 2760) THEN N'reddedildi' ELSE CONCAT(N'beklenmedik ', @e) END);

    BEGIN TRY EXEC dbo.usp_SearchOrders @StartDate = '2025-01-01', @EndDate = '2025-01-31', @CityId = 34, @Status = 3, @PageNumber = 1, @PageSize = 999; SET @e = 0; END TRY BEGIN CATCH SET @e = ERROR_NUMBER(); END CATCH
    INSERT @R VALUES (N'Beyaz liste dışı PageSize (999)', N'50706', CONCAT(N'', @e));

    REVERT;
    DROP USER app_selftest;

    SELECT 'SELFTEST' AS Tag, CASE WHEN Expected = Actual THEN 'PASS' ELSE 'FAIL' END AS Result, Test, Expected, Actual FROM @R;
    IF DATABASE_PRINCIPAL_ID(N'app_selftest') IS NOT NULL THROW 50803, N'Geçici test kullanıcısı kaldı.', 1;
    IF EXISTS (SELECT 1 FROM @R WHERE Expected <> Actual) THROW 50802, N'Yetki öz-testi BAŞARISIZ.', 1;
    PRINT N'Yetki öz-testi başarılı; geçici kullanıcı silindi.';
END
GO
