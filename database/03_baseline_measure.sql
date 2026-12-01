/* =====================================================================
   SalesPulse (ZoeNur Analytics) — 03_baseline_measure.sql
   F3 · Başlangıç (aşama A) ölçümü: yalnız PK + UNIQUE indeksleri. Protokol: docs/performance.md §4

   Repo kökünden çalıştırılır (sorgu dosyaları :r ile okunur). Zorunlu değişkenler:
     Mode         VERIFY | MEASURE | PLAN
     QueryDir     database\queries\baseline
     UpdateStats  1 = önce ZoeNurAnalyticsDb tablolarında UPDATE STATISTICS WITH FULLSCAN (yalnız ilk koşuda)
     Runs         ölçüm sayısı (ısınma hariç), protokol: 7
     CaseFilter   ALL | Q01 | Q02-P1 | Q02-P1000 | Q03 | Q04   (PLAN modunda tek tek kullanılır)

   Örnek:
     sqlcmd -S "MEHMET\SQLEXPRESS" -E -I -C -b -f 65001 -d ZoeNurAnalyticsDb -i database\03_baseline_measure.sql ^
       -v Mode=MEASURE QueryDir="database\queries\baseline" UpdateStats=0 Runs=7 CaseFilter=ALL

   Ölçüm yöntemi: her çalıştırmadan sonra sys.dm_exec_query_stats'ın last_* alanları okunur
   (sunucu tarafı süre, CPU, okuma, satır, DOP). Plan toplama (PLAN) ayrı oturumda yapılır; ölçümü etkilemez.
   Sunucu genelinde önbellek TEMİZLENMEZ (sıcak önbellek ölçümü). Veri ve şema DEĞİŞMEZ.
   ===================================================================== */

:on error exit
SET NOCOUNT ON;
GO

IF DB_NAME() <> N'ZoeNurAnalyticsDb'
    THROW 50400, N'Ölçüm yalnız ZoeNurAnalyticsDb üzerinde yapılır.', 1;
IF N'$(Mode)' NOT IN (N'VERIFY', N'MEASURE', N'PLAN')
    THROW 50401, N'Mode VERIFY, MEASURE veya PLAN olmalı.', 1;
GO

/* ---------- 0. İstatistikler (onaylı: yalnız bu veritabanı) ---------- */
IF $(UpdateStats) = 1
BEGIN
    UPDATE STATISTICS dbo.Cities       WITH FULLSCAN;
    UPDATE STATISTICS dbo.Categories   WITH FULLSCAN;
    UPDATE STATISTICS dbo.Products     WITH FULLSCAN;
    UPDATE STATISTICS dbo.Customers    WITH FULLSCAN;
    UPDATE STATISTICS dbo.Orders       WITH FULLSCAN;
    UPDATE STATISTICS dbo.OrderDetails WITH FULLSCAN;
    UPDATE STATISTICS dbo.Payments     WITH FULLSCAN;
    UPDATE STATISTICS dbo.SeedRuns     WITH FULLSCAN;
    PRINT N'İstatistikler FULLSCAN ile güncellendi (8 tablo).';
END
GO

/* ---------- 1. Sorgular ve sabit parametreler ---------- */
:r $(QueryDir)\Q01_DashboardKpis.sql
:r $(QueryDir)\Q02_OrderExplorer.sql
:r $(QueryDir)\Q03_TopCategories.sql
:r $(QueryDir)\Q04_RepeatCustomerRate.sql

SET NOCOUNT ON;
SET ANSI_WARNINGS ON;

/* Tüm sorgular uygulamadaki gibi sp_executesql ile ve aynı imzayla çağrılır. */
DECLARE @Params     nvarchar(400) = N'@StartDate date, @EndDate date, @CityId tinyint, @Status tinyint, @PageNumber int, @PageSize int';
DECLARE @StartDate  date    = '2025-01-01';
DECLARE @EndDate    date    = '2025-12-31';
DECLARE @CityId     tinyint = 34;      -- İstanbul (teslimat ili)
DECLARE @Status     tinyint = 3;       -- Teslim Edildi
DECLARE @PageSize   int     = 50;

DECLARE @Cases TABLE (CaseId int PRIMARY KEY, Label varchar(12), Tag nvarchar(20), Sql nvarchar(max), PageNumber int);
INSERT @Cases VALUES
 (1, 'Q01',       N'/*SP:Q01*/', @Q01_Sql, 1),
 (2, 'Q02-P1',    N'/*SP:Q02*/', @Q02_Sql, 1),
 (3, 'Q02-P1000', N'/*SP:Q02*/', @Q02_Sql, 1000),
 (4, 'Q03',       N'/*SP:Q03*/', @Q03_Sql, 1),
 (5, 'Q04',       N'/*SP:Q04*/', @Q04_Sql, 1);
IF N'$(CaseFilter)' <> N'ALL' DELETE FROM @Cases WHERE Label <> N'$(CaseFilter)';
IF NOT EXISTS (SELECT 1 FROM @Cases) THROW 50402, N'CaseFilter hiçbir vakayla eşleşmedi.', 1;

DECLARE @i int, @Label varchar(12), @Tag nvarchar(20), @Sql nvarchar(max), @Page int, @r int, @Before datetime;

/* =====================================================================
   MODE = VERIFY · sonuçları bağımsız sorgularla karşılaştır, referans değerleri yaz
   ===================================================================== */
IF N'$(Mode)' = N'VERIFY'
BEGIN
    DECLARE @V TABLE (Item nvarchar(80), Baseline nvarchar(200), Independent nvarchar(200), Ok bit);
    DECLARE @End datetime2(0) = DATEADD(day, 1, CAST(@EndDate AS datetime2(0)));

    /* Q01 */
    CREATE TABLE #Q01 (TotalOrders int, Revenue decimal(38,2), CustomerCount int, RevenueOrders int, AverageBasket decimal(18,2));
    INSERT #Q01 EXEC sys.sp_executesql @Q01_Sql, @Params, @StartDate, @EndDate, @CityId, @Status, 1, @PageSize;

    DECLARE @iTotal int, @iRev decimal(38,2), @iCust int, @iRevOrd int, @iAov decimal(18,2);
    SELECT @iTotal = COUNT(*) FROM dbo.Orders WHERE OrderDate >= @StartDate AND OrderDate < @End;
    SELECT @iRev = SUM(Subtotal), @iRevOrd = COUNT(*) FROM dbo.Orders WHERE OrderDate >= @StartDate AND OrderDate < @End AND Status NOT IN (4, 5);   -- Subtotal = Σ LineTotal (07: C07)
    SELECT @iCust = COUNT(*) FROM (SELECT CustomerId FROM dbo.Orders WHERE OrderDate >= @StartDate AND OrderDate < @End GROUP BY CustomerId) x;
    SET @iAov = CAST(@iRev / NULLIF(@iRevOrd, 0) AS decimal(18,2));
    INSERT @V SELECT N'Q01 TotalOrders',   CONCAT(TotalOrders, ''),   CONCAT(@iTotal, ''),  CASE WHEN TotalOrders = @iTotal THEN 1 ELSE 0 END FROM #Q01;
    INSERT @V SELECT N'Q01 Revenue',       CONCAT(Revenue, ''),       CONCAT(@iRev, ''),    CASE WHEN Revenue = @iRev THEN 1 ELSE 0 END FROM #Q01;
    INSERT @V SELECT N'Q01 CustomerCount', CONCAT(CustomerCount, ''), CONCAT(@iCust, ''),   CASE WHEN CustomerCount = @iCust THEN 1 ELSE 0 END FROM #Q01;
    INSERT @V SELECT N'Q01 RevenueOrders', CONCAT(RevenueOrders, ''), CONCAT(@iRevOrd, ''), CASE WHEN RevenueOrders = @iRevOrd THEN 1 ELSE 0 END FROM #Q01;
    INSERT @V SELECT N'Q01 AverageBasket', CONCAT(AverageBasket, ''), CONCAT(@iAov, ''),    CASE WHEN AverageBasket = @iAov THEN 1 ELSE 0 END FROM #Q01;

    /* Q02: sayfa 1 ve 1000 — bağımsız ROW_NUMBER ile; ad/şehir/ödeme ayrı alt sorgularla */
    /* tempdb Latin1 harmanlamalı; karşılaştırma için metin sütunları veritabanı harmanlamasında (D29) */
    CREATE TABLE #Q02 (PageNumber int, OrderId int, OrderNo varchar(15) COLLATE DATABASE_DEFAULT, CustomerName nvarchar(150) COLLATE DATABASE_DEFAULT,
                       CityName nvarchar(50) COLLATE DATABASE_DEFAULT, OrderDate datetime2(0), TotalAmount decimal(18,2), PaymentMethod tinyint, Status tinyint);
    CREATE TABLE #Q02tmp (OrderId int, OrderNo varchar(15) COLLATE DATABASE_DEFAULT, CustomerName nvarchar(150) COLLATE DATABASE_DEFAULT,
                          CityName nvarchar(50) COLLATE DATABASE_DEFAULT, OrderDate datetime2(0), TotalAmount decimal(18,2), PaymentMethod tinyint, Status tinyint);
    INSERT #Q02tmp EXEC sys.sp_executesql @Q02_Sql, @Params, @StartDate, @EndDate, @CityId, @Status, 1, @PageSize;
    INSERT #Q02 SELECT 1, * FROM #Q02tmp; TRUNCATE TABLE #Q02tmp;
    INSERT #Q02tmp EXEC sys.sp_executesql @Q02_Sql, @Params, @StartDate, @EndDate, @CityId, @Status, 1000, @PageSize;
    INSERT #Q02 SELECT 1000, * FROM #Q02tmp;

    DECLARE @Filtered int = (SELECT COUNT(*) FROM dbo.Orders WHERE OrderDate >= @StartDate AND OrderDate < @End AND ShipCityId = @CityId AND Status = @Status);
    WITH f AS (SELECT o.OrderId, o.OrderNo, o.OrderDate, o.TotalAmount, o.Status, o.CustomerId, o.ShipCityId,
                      ROW_NUMBER() OVER (ORDER BY o.OrderDate DESC, o.OrderId DESC) AS rn
               FROM dbo.Orders o WHERE o.OrderDate >= @StartDate AND o.OrderDate < @End AND o.ShipCityId = @CityId AND o.Status = @Status),
         ref AS (SELECT CASE WHEN rn <= @PageSize THEN 1 ELSE 1000 END AS PageNumber, OrderId, OrderNo,
                        (SELECT Name FROM dbo.Customers c WHERE c.CustomerId = f.CustomerId) AS CustomerName,
                        (SELECT Name FROM dbo.Cities ci WHERE ci.CityId = f.ShipCityId) AS CityName,
                        OrderDate, TotalAmount,
                        (SELECT Method FROM dbo.Payments p WHERE p.OrderId = f.OrderId) AS PaymentMethod, Status
                 FROM f WHERE rn <= @PageSize OR rn BETWEEN 999 * @PageSize + 1 AND 1000 * @PageSize)
    SELECT * INTO #Q02ref FROM ref;
    INSERT @V SELECT N'Q02 filtrelenmiş toplam (sayfa 1000 için ≥ 50.000 gerekli)', CONCAT(@Filtered, ''), CONCAT(1000 * @PageSize, N' gerekli'), CASE WHEN @Filtered >= 1000 * @PageSize THEN 1 ELSE 0 END;
    INSERT @V SELECT N'Q02 sayfa 1 satır', CONCAT(COUNT(*), ''), CONCAT(@PageSize, ''), CASE WHEN COUNT(*) = @PageSize THEN 1 ELSE 0 END FROM #Q02 WHERE PageNumber = 1;
    INSERT @V SELECT N'Q02 sayfa 1000 satır', CONCAT(COUNT(*), ''), CONCAT(@PageSize, ''), CASE WHEN COUNT(*) = @PageSize THEN 1 ELSE 0 END FROM #Q02 WHERE PageNumber = 1000;
    INSERT @V SELECT N'Q02 baseline − bağımsız (satır farkı)', CONCAT((SELECT COUNT(*) FROM (SELECT * FROM #Q02 EXCEPT SELECT * FROM #Q02ref) x), ''), N'0',
                     CASE WHEN NOT EXISTS (SELECT * FROM #Q02 EXCEPT SELECT * FROM #Q02ref) AND NOT EXISTS (SELECT * FROM #Q02ref EXCEPT SELECT * FROM #Q02) THEN 1 ELSE 0 END;
    INSERT @V SELECT N'Q02 sayfa 1 ilk/son OrderId', CONCAT(MAX(CASE WHEN PageNumber = 1 THEN OrderId END), N' / ', MIN(CASE WHEN PageNumber = 1 THEN OrderId END)), N'—', 1 FROM #Q02;
    INSERT @V SELECT N'Q02 sayfa 1000 ilk/son OrderId', CONCAT(MAX(CASE WHEN PageNumber = 1000 THEN OrderId END), N' / ', MIN(CASE WHEN PageNumber = 1000 THEN OrderId END)), N'—', 1 FROM #Q02;

    /* Q03: bağımsız yol — siparişler IN alt sorgusuyla, kategori ürün üzerinden */
    CREATE TABLE #Q03 (CategoryId smallint, CategoryName nvarchar(60) COLLATE DATABASE_DEFAULT, Revenue decimal(38,2), UnitsSold int, OrderCount int);
    INSERT #Q03 EXEC sys.sp_executesql @Q03_Sql, @Params, @StartDate, @EndDate, @CityId, @Status, 1, @PageSize;
    SELECT TOP (10) p.CategoryId, (SELECT Name FROM dbo.Categories k WHERE k.CategoryId = p.CategoryId) AS CategoryName,
           SUM(d.LineTotal) AS Revenue, SUM(CAST(d.Quantity AS int)) AS UnitsSold, COUNT(DISTINCT d.OrderId) AS OrderCount
    INTO #Q03ref
    FROM dbo.OrderDetails d JOIN dbo.Products p ON p.ProductId = d.ProductId
    WHERE d.OrderId IN (SELECT OrderId FROM dbo.Orders WHERE OrderDate >= @StartDate AND OrderDate < @End AND Status NOT IN (4, 5))
    GROUP BY p.CategoryId ORDER BY SUM(d.LineTotal) DESC, p.CategoryId;
    INSERT @V SELECT N'Q03 satır sayısı', CONCAT(COUNT(*), ''), N'10', CASE WHEN COUNT(*) = 10 THEN 1 ELSE 0 END FROM #Q03;
    INSERT @V SELECT N'Q03 baseline − bağımsız (satır farkı)', CONCAT((SELECT COUNT(*) FROM (SELECT * FROM #Q03 EXCEPT SELECT * FROM #Q03ref) x), ''), N'0',
                     CASE WHEN NOT EXISTS (SELECT * FROM #Q03 EXCEPT SELECT * FROM #Q03ref) AND NOT EXISTS (SELECT * FROM #Q03ref EXCEPT SELECT * FROM #Q03) THEN 1 ELSE 0 END;
    /* Çapraz KPI: 30 kategorinin toplam cirosu = Q01 Revenue (X-KPI1) */
    DECLARE @AllCatRev decimal(38,2) = (SELECT SUM(d.LineTotal) FROM dbo.OrderDetails d WHERE d.OrderId IN (SELECT OrderId FROM dbo.Orders WHERE OrderDate >= @StartDate AND OrderDate < @End AND Status NOT IN (4, 5)));
    INSERT @V SELECT N'Çapraz: Σ tüm kategoriler = Q01 Revenue', CONCAT(@AllCatRev, ''), CONCAT(Revenue, ''), CASE WHEN @AllCatRev = Revenue THEN 1 ELSE 0 END FROM #Q01;

    /* Q04: bağımsız yol — pencere fonksiyonu */
    CREATE TABLE #Q04 (PurchasingCustomers int, RepeatCustomers int, RepeatRatePct decimal(5,2));
    INSERT #Q04 EXEC sys.sp_executesql @Q04_Sql, @Params, @StartDate, @EndDate, @CityId, @Status, 1, @PageSize;
    DECLARE @iPC int, @iRC int;
    WITH w AS (SELECT CustomerId, COUNT(*) OVER (PARTITION BY CustomerId) AS n
               FROM dbo.Orders WHERE OrderDate >= @StartDate AND OrderDate < @End AND Status NOT IN (4, 5))
    SELECT @iPC = COUNT(DISTINCT CustomerId), @iRC = COUNT(DISTINCT CASE WHEN n >= 2 THEN CustomerId END) FROM w;
    INSERT @V SELECT N'Q04 PurchasingCustomers', CONCAT(PurchasingCustomers, ''), CONCAT(@iPC, ''), CASE WHEN PurchasingCustomers = @iPC THEN 1 ELSE 0 END FROM #Q04;
    INSERT @V SELECT N'Q04 RepeatCustomers', CONCAT(RepeatCustomers, ''), CONCAT(@iRC, ''), CASE WHEN RepeatCustomers = @iRC THEN 1 ELSE 0 END FROM #Q04;
    INSERT @V SELECT N'Q04 RepeatRatePct', CONCAT(RepeatRatePct, ''), CONCAT(CAST(100.0 * @iRC / NULLIF(@iPC, 0) AS decimal(5,2)), ''),
                     CASE WHEN RepeatRatePct = CAST(100.0 * @iRC / NULLIF(@iPC, 0) AS decimal(5,2)) THEN 1 ELSE 0 END FROM #Q04;

    /* Referans değerler (F4 sonuçları bunlarla birebir aynı olmalı) */
    SELECT 'REF' AS Tag, 'Q01' AS Query, CONCAT_WS(' | ', TotalOrders, Revenue, CustomerCount, RevenueOrders, AverageBasket) AS Value FROM #Q01
    UNION ALL SELECT 'REF', 'Q02-P1',    CONVERT(varchar(64), HASHBYTES('SHA2_256', STRING_AGG(CONVERT(nvarchar(max), CONCAT_WS('|', OrderId, OrderNo, CustomerName, CityName, CONVERT(varchar(19), OrderDate, 126), TotalAmount, PaymentMethod, Status)), N'¶') WITHIN GROUP (ORDER BY OrderDate DESC, OrderId DESC)), 2) FROM #Q02 WHERE PageNumber = 1
    UNION ALL SELECT 'REF', 'Q02-P1000', CONVERT(varchar(64), HASHBYTES('SHA2_256', STRING_AGG(CONVERT(nvarchar(max), CONCAT_WS('|', OrderId, OrderNo, CustomerName, CityName, CONVERT(varchar(19), OrderDate, 126), TotalAmount, PaymentMethod, Status)), N'¶') WITHIN GROUP (ORDER BY OrderDate DESC, OrderId DESC)), 2) FROM #Q02 WHERE PageNumber = 1000
    UNION ALL SELECT 'REF', 'Q03',       CONVERT(varchar(64), HASHBYTES('SHA2_256', STRING_AGG(CONVERT(nvarchar(max), CONCAT_WS('|', CategoryId, CategoryName, Revenue, UnitsSold, OrderCount)), N'¶') WITHIN GROUP (ORDER BY Revenue DESC, CategoryId)), 2) FROM #Q03
    UNION ALL SELECT 'REF', 'Q04',       CONCAT_WS(' | ', PurchasingCustomers, RepeatCustomers, RepeatRatePct) FROM #Q04;

    SELECT 'Q03ROW' AS Tag, CategoryId, CategoryName, Revenue, UnitsSold, OrderCount FROM #Q03 ORDER BY Revenue DESC, CategoryId;

    SELECT 'VERIFY' AS Tag, CASE WHEN Ok = 1 THEN 'PASS' ELSE 'FAIL' END AS Result, Item, Baseline, Independent FROM @V;
    IF EXISTS (SELECT 1 FROM @V WHERE Ok = 0) THROW 50403, N'Sonuç doğrulaması BAŞARISIZ.', 1;
    DECLARE @VCount int = (SELECT COUNT(*) FROM @V);
    PRINT CONCAT(N'Doğrulama: ', @VCount, N' kontrol, hepsi başarılı.');
END

/* =====================================================================
   MODE = MEASURE · 1 ısınma + Runs ölçüm; değerler sys.dm_exec_query_stats.last_* alanlarından
   ===================================================================== */
IF N'$(Mode)' = N'MEASURE'
BEGIN
    DECLARE @Runs TABLE (Label varchar(12), Run int, ElapsedUs bigint, CpuUs bigint, LogicalReads bigint, PhysicalReads bigint, RowsReturned bigint, Dop bigint, ExecutedAt datetime);
    DECLARE @n int = $(Runs);

    SET @i = (SELECT MIN(CaseId) FROM @Cases);
    WHILE @i IS NOT NULL
    BEGIN
        SELECT @Label = Label, @Tag = Tag, @Sql = Sql, @Page = PageNumber FROM @Cases WHERE CaseId = @i;
        SET @r = 0;                                   -- 0 = ısınma (kaydedilmez)
        WHILE @r <= @n
        BEGIN
            SET @Before = GETDATE();
            EXEC sys.sp_executesql @Sql, @Params, @StartDate, @EndDate, @CityId, @Status, @Page, @PageSize;
            IF @r > 0
            BEGIN
                INSERT @Runs
                SELECT TOP (1) @Label, @r, qs.last_elapsed_time, qs.last_worker_time, qs.last_logical_reads, qs.last_physical_reads, qs.last_rows, qs.last_dop, qs.last_execution_time
                FROM sys.dm_exec_query_stats qs
                CROSS APPLY sys.dm_exec_sql_text(qs.sql_handle) t
                WHERE t.text LIKE N'(@StartDate date%' AND t.text LIKE N'%' + @Tag + N'%'
                ORDER BY qs.last_execution_time DESC;
                IF NOT EXISTS (SELECT 1 FROM @Runs WHERE Label = @Label AND Run = @r AND ExecutedAt >= DATEADD(second, -1, @Before))
                    THROW 50404, N'Ölçüm kaydı bulunamadı veya eski (dm_exec_query_stats).', 1;
            END
            SET @r += 1;
        END
        SET @i = (SELECT MIN(CaseId) FROM @Cases WHERE CaseId > @i);
    END

    SELECT 'RAW' AS Tag, Label, Run, ElapsedUs, CpuUs, LogicalReads, PhysicalReads, RowsReturned, Dop, CONVERT(varchar(23), ExecutedAt, 121) AS ExecutedAt
    FROM @Runs ORDER BY Label, Run;

    SELECT 'SUM' AS Tag, s.Label, COUNT(*) AS Runs,
           CAST(MIN(s.ElapsedUs) / 1000.0 AS decimal(10,1)) AS MinMs,
           CAST(MAX(m.MedElapsed) / 1000.0 AS decimal(10,1)) AS MedianMs,
           CAST(MAX(s.ElapsedUs) / 1000.0 AS decimal(10,1)) AS MaxMs,
           CAST(MAX(m.MedCpu) / 1000.0 AS decimal(10,1)) AS MedianCpuMs,
           MIN(s.LogicalReads) AS LogicalReadsMin, MAX(s.LogicalReads) AS LogicalReadsMax,
           MAX(s.PhysicalReads) AS PhysicalReadsMax, MIN(s.RowsReturned) AS RowsMin, MAX(s.RowsReturned) AS RowsMax,
           MIN(s.Dop) AS DopMin, MAX(s.Dop) AS DopMax
    FROM @Runs s
    JOIN (SELECT DISTINCT Label,
                 PERCENTILE_CONT(0.5) WITHIN GROUP (ORDER BY ElapsedUs) OVER (PARTITION BY Label) AS MedElapsed,
                 PERCENTILE_CONT(0.5) WITHIN GROUP (ORDER BY CpuUs)     OVER (PARTITION BY Label) AS MedCpu
          FROM @Runs) m ON m.Label = s.Label
    GROUP BY s.Label ORDER BY s.Label;
END

/* =====================================================================
   MODE = PLAN · gerçek execution plan + tablo bazında okuma (zamanlamadan AYRI oturum)
   ===================================================================== */
IF N'$(Mode)' = N'PLAN'
BEGIN
    SET @i = (SELECT MIN(CaseId) FROM @Cases);
    WHILE @i IS NOT NULL
    BEGIN
        SELECT @Label = Label, @Sql = Sql, @Page = PageNumber FROM @Cases WHERE CaseId = @i;
        PRINT CONCAT(N'### PLAN ', @Label);
        SET STATISTICS IO ON;
        SET STATISTICS XML ON;
        EXEC sys.sp_executesql @Sql, @Params, @StartDate, @EndDate, @CityId, @Status, @Page, @PageSize;
        SET STATISTICS XML OFF;
        SET STATISTICS IO OFF;
        SET @i = (SELECT MIN(CaseId) FROM @Cases WHERE CaseId > @i);
    END
END
GO
