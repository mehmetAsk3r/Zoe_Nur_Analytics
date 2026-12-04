/* =====================================================================
   SalesPulse (ZoeNur Analytics) — F6.2 BAĞIMSIZ GERİ DÖNÜŞ · 4 stored procedure
   Kaynak: CANLI veritabanındaki tanımlar (sys.sql_modules), TD15 değişikliğinden ÖNCE, birebir.
   Okunma: 2026-12-04 02:54:59.027 · database/05_procedures.sql'e BAĞLI DEĞİLDİR (o dosya F6.2'de güncellendi).

   Çalıştırma (ZoeNurAnalyticsDb üzerinde; Approved=YES olmadan durur):
     Doğrulama (değişiklik yapmaz; geri yüklemeyi bir transaction içinde dener ve GERİ ALIR):
       sqlcmd -S "MEHMET\SQLEXPRESS" -E -I -C -b -f 65001 -d ZoeNurAnalyticsDb -v Approved=YES Mode=VERIFY  -i database\rollback\F62_rollback_procedures.sql
     Geri dönüş (tanımı yedekten farklı olan prosedürleri yedekteki hâline döndürür):
       sqlcmd -S "MEHMET\SQLEXPRESS" -E -I -C -b -f 65001 -d ZoeNurAnalyticsDb -v Approved=YES Mode=RESTORE -i database\rollback\F62_rollback_procedures.sql

   Güvenlik: veri, indeks, izin değiştirmez (CREATE OR ALTER izinleri korur). Dinamik SQL yalnız bu
   dosyadaki sabit tanımları çalıştırır. Her tanımın SHA-256'sı (UTF-16, HASHBYTES) önce doğrulanır.
   ===================================================================== */
:on error exit
SET NOCOUNT ON;
SET XACT_ABORT ON;
IF N'$(Approved)' <> N'YES'                  THROW 50795, N'Geri dönüş betiği: Approved=YES olmadan çalıştırılmaz.', 1;
IF N'$(Mode)' NOT IN (N'VERIFY', N'RESTORE') THROW 50796, N'Mode VERIFY veya RESTORE olmalı.', 1;
IF DB_NAME() <> N'ZoeNurAnalyticsDb'          THROW 50797, N'Yalnız ZoeNurAnalyticsDb.', 1;

DECLARE @Backup TABLE (Name sysname PRIMARY KEY, Sha varchar(64) NOT NULL, Def nvarchar(max) NOT NULL);
/* ---- dbo.usp_GetDashboardKpis · SHA-256 AA2A596943A4001AFC62EA7DFDB6E7E144D58848A418B9A2373DD1341620E5FE · modify_date 2026-12-02 01:04:19.547 ---- */
INSERT @Backup (Name, Sha, Def) VALUES (N'usp_GetDashboardKpis', 'AA2A596943A4001AFC62EA7DFDB6E7E144D58848A418B9A2373DD1341620E5FE', N'
/* ---------- Q01 · Dashboard KPI ---------- */
CREATE   PROCEDURE dbo.usp_GetDashboardKpis
    @StartDate date,
    @EndDate   date
AS
BEGIN
    SET NOCOUNT ON;

    IF @StartDate IS NULL OR @EndDate IS NULL           THROW 50701, N''StartDate ve EndDate zorunludur.'', 1;
    IF @StartDate > @EndDate                            THROW 50702, N''StartDate, EndDate''''ten sonra olamaz.'', 1;
    IF DATEDIFF(day, @StartDate, @EndDate) > 1100       THROW 50703, N''Tarih aralığı en fazla 1.100 gün olabilir.'', 1;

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
    ) c;
END
');

/* ---- dbo.usp_GetRepeatCustomerRate · SHA-256 CB0FA90E06A66563C66A8F6137ECD91649BF7F51DEEE4A605118A2365A82D496 · modify_date 2026-12-02 01:04:19.553 ---- */
INSERT @Backup (Name, Sha, Def) VALUES (N'usp_GetRepeatCustomerRate', 'CB0FA90E06A66563C66A8F6137ECD91649BF7F51DEEE4A605118A2365A82D496', N'
/* ---------- Q04 · Repeat Customer Rate ---------- */
CREATE   PROCEDURE dbo.usp_GetRepeatCustomerRate
    @StartDate date,
    @EndDate   date
AS
BEGIN
    SET NOCOUNT ON;

    IF @StartDate IS NULL OR @EndDate IS NULL           THROW 50701, N''StartDate ve EndDate zorunludur.'', 1;
    IF @StartDate > @EndDate                            THROW 50702, N''StartDate, EndDate''''ten sonra olamaz.'', 1;
    IF DATEDIFF(day, @StartDate, @EndDate) > 1100       THROW 50703, N''Tarih aralığı en fazla 1.100 gün olabilir.'', 1;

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
    ) g;
END
');

/* ---- dbo.usp_GetTopCategories · SHA-256 AD188EA37EC6B27E13A93C2BE05094AB9D5216491022F0E69E15DB0C592DE93A · modify_date 2026-12-02 01:04:19.553 ---- */
INSERT @Backup (Name, Sha, Def) VALUES (N'usp_GetTopCategories', 'AD188EA37EC6B27E13A93C2BE05094AB9D5216491022F0E69E15DB0C592DE93A', N'
/* ---------- Q03 · Top 10 Categories ---------- */
CREATE   PROCEDURE dbo.usp_GetTopCategories
    @StartDate date,
    @EndDate   date
AS
BEGIN
    SET NOCOUNT ON;

    IF @StartDate IS NULL OR @EndDate IS NULL           THROW 50701, N''StartDate ve EndDate zorunludur.'', 1;
    IF @StartDate > @EndDate                            THROW 50702, N''StartDate, EndDate''''ten sonra olamaz.'', 1;
    IF DATEDIFF(day, @StartDate, @EndDate) > 1100       THROW 50703, N''Tarih aralığı en fazla 1.100 gün olabilir.'', 1;

    /* (sipariş, kategori) ön toplaması; kalem tutarı LineTotal''ın tanımıyla (D47). */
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
    ORDER BY Revenue DESC, k.CategoryId;
END
');

/* ---- dbo.usp_SearchOrders · SHA-256 4A76D70B755585EA797708397C809DD7971E62F26056DEAC3F580284174C1E35 · modify_date 2026-12-02 01:04:19.550 ---- */
INSERT @Backup (Name, Sha, Def) VALUES (N'usp_SearchOrders', '4A76D70B755585EA797708397C809DD7971E62F26056DEAC3F580284174C1E35', N'
/* ---------- Q02 · Order Explorer ---------- */
CREATE   PROCEDURE dbo.usp_SearchOrders
    @StartDate  date,
    @EndDate    date,
    @CityId     tinyint,
    @Status     tinyint,
    @PageNumber int = 1,
    @PageSize   int = 50
AS
BEGIN
    SET NOCOUNT ON;

    IF @StartDate IS NULL OR @EndDate IS NULL           THROW 50701, N''StartDate ve EndDate zorunludur.'', 1;
    IF @StartDate > @EndDate                            THROW 50702, N''StartDate, EndDate''''ten sonra olamaz.'', 1;
    IF DATEDIFF(day, @StartDate, @EndDate) > 1100       THROW 50703, N''Tarih aralığı en fazla 1.100 gün olabilir.'', 1;
    IF @CityId IS NULL OR @Status IS NULL               THROW 50704, N''CityId ve Status zorunludur.'', 1;
    IF @Status NOT BETWEEN 1 AND 5                      THROW 50705, N''Status 1–5 olmalı.'', 1;
    IF @PageSize NOT IN (25, 50, 100)                   THROW 50706, N''PageSize yalnız 25, 50 veya 100 olabilir.'', 1;
    IF @PageNumber IS NULL OR @PageNumber < 1 OR @PageNumber > 100000
                                                        THROW 50707, N''PageNumber 1–100000 olmalı.'', 1;

    /* Önce sayfanın OrderId''leri (indeks: IX_Orders_ShipCity_Status_OrderDate), JOIN''ler yalnız bu satırlara.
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
');

/* 1) Dosya bütünlüğü: gömülü her tanımın özeti kayıtlı özetle aynı olmalı (satır sonu/kodlama bozulmasını yakalar). */
IF EXISTS (SELECT 1 FROM @Backup WHERE CONVERT(varchar(64), HASHBYTES('SHA2_256', Def), 2) <> Sha)
    THROW 50798, N'Yedek bozuk: gömülü tanımın SHA-256 özeti kayıtlı özetle uyuşmuyor. Hiçbir şey değiştirilmedi.', 1;

SELECT 'BEFORE' AS Tag, b.Name, CASE WHEN CONVERT(varchar(64), HASHBYTES('SHA2_256', OBJECT_DEFINITION(OBJECT_ID(N'dbo.' + b.Name))), 2) = b.Sha THEN 'SAME_AS_BACKUP' ELSE 'DIFFERS' END AS State
FROM @Backup b ORDER BY b.Name;

/* 2) Geri yükleme: yalnız yedekten farklı olanlar. CREATE → CREATE OR ALTER (izinler korunur). */
DECLARE @n sysname, @d nvarchar(max), @p int;
BEGIN TRANSACTION;
DECLARE cur CURSOR LOCAL FAST_FORWARD FOR
    SELECT Name, Def FROM @Backup
    WHERE CONVERT(varchar(64), HASHBYTES('SHA2_256', OBJECT_DEFINITION(OBJECT_ID(N'dbo.' + Name))), 2) <> Sha OR OBJECT_ID(N'dbo.' + Name) IS NULL;
OPEN cur; FETCH NEXT FROM cur INTO @n, @d;
WHILE @@FETCH_STATUS = 0
BEGIN
    SET @p = CHARINDEX(N'CREATE   PROCEDURE', @d);
    IF @p = 0 THROW 50799, N'Yedek tanımında CREATE PROCEDURE bulunamadı.', 1;
    SET @d = STUFF(@d, @p, LEN(N'CREATE   PROCEDURE'), N'CREATE OR ALTER PROCEDURE');
    EXEC sys.sp_executesql @d;
    FETCH NEXT FROM cur INTO @n, @d;
END
CLOSE cur; DEALLOCATE cur;

/* 3) Doğrulama: dört tanım yedekle birebir aynı olmalı. */
SELECT 'AFTER' AS Tag, b.Name, CASE WHEN CONVERT(varchar(64), HASHBYTES('SHA2_256', OBJECT_DEFINITION(OBJECT_ID(N'dbo.' + b.Name))), 2) = b.Sha THEN 'SAME_AS_BACKUP' ELSE 'DIFFERS' END AS State
FROM @Backup b ORDER BY b.Name;
IF EXISTS (SELECT 1 FROM @Backup WHERE CONVERT(varchar(64), HASHBYTES('SHA2_256', OBJECT_DEFINITION(OBJECT_ID(N'dbo.' + Name))), 2) <> Sha)
BEGIN
    ROLLBACK TRANSACTION;
    THROW 50800, N'Geri yükleme sonrası tanım yedekle uyuşmadı; transaction geri alındı.', 1;
END

IF N'$(Mode)' = N'VERIFY'
BEGIN
    ROLLBACK TRANSACTION;
    SELECT 'RESULT' AS Tag, N'VERIFY: geri yükleme çalışıyor; değişiklikler GERİ ALINDI (canlı tanımlar aynen duruyor).' AS Message;
END
ELSE
BEGIN
    COMMIT TRANSACTION;
    SELECT 'RESULT' AS Tag, N'RESTORE: prosedürler F6.2 öncesi tanımlarına döndü.' AS Message;
END

SELECT 'PERM' AS Tag, OBJECT_NAME(major_id) AS obj, USER_NAME(grantee_principal_id) AS grantee, permission_name, state_desc
FROM sys.database_permissions WHERE class = 1 AND OBJECT_NAME(major_id) LIKE N'usp[_]%' ORDER BY obj;