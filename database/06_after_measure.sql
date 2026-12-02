/* =====================================================================
   SalesPulse (ZoeNur Analytics) — 06_after_measure.sql
   F4 · Aşama B–E ölçümü ve doğrulaması. Protokol: docs/performance.md §4 (F3 ile aynı).
   F3 dosyası (03_baseline_measure.sql) ve F3 sonuçları DEĞİŞTİRİLMEZ.

   Repo kökünden çalıştırılır. Zorunlu değişkenler:
     Mode        VERIFY | MEASURE | PLAN
     Set         BASELINE (Q01..Q04 özgün) | OPTIMIZED (Q01B..Q04B) | PROC (dbo.usp_*)
     Runs        7
     CaseFilter  ALL | Q01 | Q02-P1 | Q02-P1000 | Q03 | Q04

   Aşama = Set + o anki indeks durumu:  A=BASELINE/indekssiz (F3) · B=OPTIMIZED/indekssiz ·
   C1=BASELINE/indeksli · C2=OPTIMIZED/indeksli · D=PROC/indeksli · E=… + columnstore

   VERIFY: aday sonuçlar (1) F3 referans değerleriyle (sabit) ve (2) o anda çalıştırılan özgün
           sorgunun çıktısıyla (iki yönlü EXCEPT) birebir karşılaştırılır.
   MEASURE: 1 ısınma + Runs ölçüm; her ölçümde ilgili kaydın execution_count'u TAM 1 artmalı.
   ===================================================================== */

:on error exit
SET NOCOUNT ON;
GO

IF DB_NAME() <> N'ZoeNurAnalyticsDb'      THROW 50500, N'Ölçüm yalnız ZoeNurAnalyticsDb üzerinde yapılır.', 1;
IF N'$(Mode)' NOT IN (N'VERIFY', N'MEASURE', N'PLAN') THROW 50501, N'Mode VERIFY, MEASURE veya PLAN olmalı.', 1;
IF N'$(Set)'  NOT IN (N'BASELINE', N'OPTIMIZED', N'PROC') THROW 50502, N'Set BASELINE, OPTIMIZED veya PROC olmalı.', 1;
GO

:r database\queries\baseline\Q01_DashboardKpis.sql
:r database\queries\baseline\Q02_OrderExplorer.sql
:r database\queries\baseline\Q03_TopCategories.sql
:r database\queries\baseline\Q04_RepeatCustomerRate.sql
:r database\queries\optimized\Q01_DashboardKpis.sql
:r database\queries\optimized\Q02_OrderExplorer.sql
:r database\queries\optimized\Q03_TopCategories.sql
:r database\queries\optimized\Q04_RepeatCustomerRate.sql

SET NOCOUNT ON;
SET ANSI_WARNINGS ON;

DECLARE @Params     nvarchar(400) = N'@StartDate date, @EndDate date, @CityId tinyint, @Status tinyint, @PageNumber int, @PageSize int';
DECLARE @StartDate  date    = '2025-01-01';
DECLARE @EndDate    date    = '2025-12-31';
DECLARE @CityId     tinyint = 34;
DECLARE @Status     tinyint = 3;
DECLARE @PageSize   int     = 50;

DECLARE @Cases TABLE (CaseId int PRIMARY KEY, Label varchar(12), Tag nvarchar(20), Sql nvarchar(max), PageNumber int, ProcName sysname NULL);
IF N'$(Set)' = N'BASELINE'
    INSERT @Cases VALUES (1,'Q01',N'/*SP:Q01*/',@Q01_Sql,1,NULL),(2,'Q02-P1',N'/*SP:Q02*/',@Q02_Sql,1,NULL),(3,'Q02-P1000',N'/*SP:Q02*/',@Q02_Sql,1000,NULL),
                         (4,'Q03',N'/*SP:Q03*/',@Q03_Sql,1,NULL),(5,'Q04',N'/*SP:Q04*/',@Q04_Sql,1,NULL);
IF N'$(Set)' = N'OPTIMIZED'
    INSERT @Cases VALUES (1,'Q01',N'/*SP:Q01B*/',@Q01B_Sql,1,NULL),(2,'Q02-P1',N'/*SP:Q02B*/',@Q02B_Sql,1,NULL),(3,'Q02-P1000',N'/*SP:Q02B*/',@Q02B_Sql,1000,NULL),
                         (4,'Q03',N'/*SP:Q03B*/',@Q03B_Sql,1,NULL),(5,'Q04',N'/*SP:Q04B*/',@Q04B_Sql,1,NULL);
IF N'$(Set)' = N'PROC'
    INSERT @Cases VALUES
     (1,'Q01',      N'/*SP:Q01D*/', N'EXEC dbo.usp_GetDashboardKpis @StartDate = @StartDate, @EndDate = @EndDate;', 1, N'dbo.usp_GetDashboardKpis'),
     (2,'Q02-P1',   N'/*SP:Q02D*/', N'EXEC dbo.usp_SearchOrders @StartDate = @StartDate, @EndDate = @EndDate, @CityId = @CityId, @Status = @Status, @PageNumber = @PageNumber, @PageSize = @PageSize;', 1, N'dbo.usp_SearchOrders'),
     (3,'Q02-P1000',N'/*SP:Q02D*/', N'EXEC dbo.usp_SearchOrders @StartDate = @StartDate, @EndDate = @EndDate, @CityId = @CityId, @Status = @Status, @PageNumber = @PageNumber, @PageSize = @PageSize;', 1000, N'dbo.usp_SearchOrders'),
     (4,'Q03',      N'/*SP:Q03D*/', N'EXEC dbo.usp_GetTopCategories @StartDate = @StartDate, @EndDate = @EndDate;', 1, N'dbo.usp_GetTopCategories'),
     (5,'Q04',      N'/*SP:Q04D*/', N'EXEC dbo.usp_GetRepeatCustomerRate @StartDate = @StartDate, @EndDate = @EndDate;', 1, N'dbo.usp_GetRepeatCustomerRate');
IF N'$(CaseFilter)' <> N'ALL' DELETE FROM @Cases WHERE Label <> N'$(CaseFilter)';
IF NOT EXISTS (SELECT 1 FROM @Cases) THROW 50503, N'CaseFilter hiçbir vakayla eşleşmedi.', 1;

DECLARE @i int, @Label varchar(12), @Tag nvarchar(20), @Sql nvarchar(max), @Page int, @Proc sysname, @r int, @Before datetime, @EcBefore bigint, @EcAfter bigint;

/* =====================================================================
   VERIFY
   ===================================================================== */
IF N'$(Mode)' = N'VERIFY'
BEGIN
    DECLARE @V TABLE (Item nvarchar(90), Candidate nvarchar(200), Expected nvarchar(200), Ok bit);
    DECLARE @SqlQ01 nvarchar(max) = (SELECT Sql FROM @Cases WHERE CaseId = 1), @SqlQ02 nvarchar(max) = (SELECT Sql FROM @Cases WHERE CaseId = 2),
            @SqlQ03 nvarchar(max) = (SELECT Sql FROM @Cases WHERE CaseId = 4), @SqlQ04 nvarchar(max) = (SELECT Sql FROM @Cases WHERE CaseId = 5);
    IF (SELECT COUNT(*) FROM @Cases) <> 5 THROW 50504, N'VERIFY tüm vakalarla (CaseFilter=ALL) çalışır.', 1;

    /* Q01 */
    CREATE TABLE #C01 (TotalOrders int, Revenue decimal(38,2), CustomerCount int, RevenueOrders int, AverageBasket decimal(18,2));
    CREATE TABLE #B01 (TotalOrders int, Revenue decimal(38,2), CustomerCount int, RevenueOrders int, AverageBasket decimal(18,2));
    INSERT #C01 EXEC sys.sp_executesql @SqlQ01,  @Params, @StartDate, @EndDate, @CityId, @Status, 1, @PageSize;
    INSERT #B01 EXEC sys.sp_executesql @Q01_Sql, @Params, @StartDate, @EndDate, @CityId, @Status, 1, @PageSize;
    INSERT @V SELECT N'Q01 = F3 referansı (671898 | 7515908889.11 | 69837 | 597667 | 12575.41)', CONCAT_WS(' | ', TotalOrders, Revenue, CustomerCount, RevenueOrders, AverageBasket),
                     N'671898 | 7515908889.11 | 69837 | 597667 | 12575.41',
                     CASE WHEN CONCAT_WS(' | ', TotalOrders, Revenue, CustomerCount, RevenueOrders, AverageBasket) = N'671898 | 7515908889.11 | 69837 | 597667 | 12575.41' THEN 1 ELSE 0 END FROM #C01;
    INSERT @V SELECT N'Q01 = özgün sorgu (iki yönlü EXCEPT)', CONCAT((SELECT COUNT(*) FROM (SELECT * FROM #C01 EXCEPT SELECT * FROM #B01) x), N' fark'), N'0 fark',
                     CASE WHEN NOT EXISTS (SELECT * FROM #C01 EXCEPT SELECT * FROM #B01) AND NOT EXISTS (SELECT * FROM #B01 EXCEPT SELECT * FROM #C01) THEN 1 ELSE 0 END;

    /* Q02 — sayfa 1 ve 1000; satırlar + SIRA */
    CREATE TABLE #C02 (Seq int IDENTITY, PageNumber int NULL, OrderId int, OrderNo varchar(15) COLLATE DATABASE_DEFAULT, CustomerName nvarchar(150) COLLATE DATABASE_DEFAULT,
                       CityName nvarchar(50) COLLATE DATABASE_DEFAULT, OrderDate datetime2(0), TotalAmount decimal(18,2), PaymentMethod tinyint, Status tinyint);
    CREATE TABLE #B02 (Seq int IDENTITY, PageNumber int NULL, OrderId int, OrderNo varchar(15) COLLATE DATABASE_DEFAULT, CustomerName nvarchar(150) COLLATE DATABASE_DEFAULT,
                       CityName nvarchar(50) COLLATE DATABASE_DEFAULT, OrderDate datetime2(0), TotalAmount decimal(18,2), PaymentMethod tinyint, Status tinyint);
    INSERT #C02 (OrderId, OrderNo, CustomerName, CityName, OrderDate, TotalAmount, PaymentMethod, Status) EXEC sys.sp_executesql @SqlQ02,  @Params, @StartDate, @EndDate, @CityId, @Status, 1, @PageSize;
    UPDATE #C02 SET PageNumber = 1 WHERE PageNumber IS NULL;
    INSERT #C02 (OrderId, OrderNo, CustomerName, CityName, OrderDate, TotalAmount, PaymentMethod, Status) EXEC sys.sp_executesql @SqlQ02,  @Params, @StartDate, @EndDate, @CityId, @Status, 1000, @PageSize;
    UPDATE #C02 SET PageNumber = 1000 WHERE PageNumber IS NULL;
    INSERT #B02 (OrderId, OrderNo, CustomerName, CityName, OrderDate, TotalAmount, PaymentMethod, Status) EXEC sys.sp_executesql @Q02_Sql, @Params, @StartDate, @EndDate, @CityId, @Status, 1, @PageSize;
    UPDATE #B02 SET PageNumber = 1 WHERE PageNumber IS NULL;
    INSERT #B02 (OrderId, OrderNo, CustomerName, CityName, OrderDate, TotalAmount, PaymentMethod, Status) EXEC sys.sp_executesql @Q02_Sql, @Params, @StartDate, @EndDate, @CityId, @Status, 1000, @PageSize;
    UPDATE #B02 SET PageNumber = 1000 WHERE PageNumber IS NULL;
    /* Seq = sonuç kümesinin geliş sırası → satır SIRASI da karşılaştırılır */
    INSERT @V SELECT N'Q02 = özgün sorgu (satır + sıra, iki yönlü EXCEPT)', CONCAT((SELECT COUNT(*) FROM (SELECT * FROM #C02 EXCEPT SELECT * FROM #B02) x), N' fark'), N'0 fark',
                     CASE WHEN NOT EXISTS (SELECT * FROM #C02 EXCEPT SELECT * FROM #B02) AND NOT EXISTS (SELECT * FROM #B02 EXCEPT SELECT * FROM #C02) THEN 1 ELSE 0 END;
    INSERT @V SELECT CONCAT(N'Q02 sayfa ', PageNumber, N' = F3 SHA-256'),
                     h, CASE PageNumber WHEN 1 THEN '4607C3DA81C2186C07673B1130B0A10AEBC34C1C4A901C25E9D7FF80C00D643A' ELSE '3F69CC33E4D4E9950E92353DADEBB11A6BB6B6389A7C09DA4727FAD29CD86638' END,
                     CASE WHEN h = CASE PageNumber WHEN 1 THEN '4607C3DA81C2186C07673B1130B0A10AEBC34C1C4A901C25E9D7FF80C00D643A' ELSE '3F69CC33E4D4E9950E92353DADEBB11A6BB6B6389A7C09DA4727FAD29CD86638' END AND n = 50 THEN 1 ELSE 0 END
    FROM (SELECT PageNumber, COUNT(*) AS n,
                 CONVERT(varchar(64), HASHBYTES('SHA2_256', STRING_AGG(CONVERT(nvarchar(max), CONCAT_WS('|', OrderId, OrderNo, CustomerName, CityName, CONVERT(varchar(19), OrderDate, 126), TotalAmount, PaymentMethod, Status)), N'¶') WITHIN GROUP (ORDER BY Seq)), 2) AS h
          FROM #C02 GROUP BY PageNumber) x;

    /* Q03 */
    CREATE TABLE #C03 (Seq int IDENTITY, CategoryId smallint, CategoryName nvarchar(60) COLLATE DATABASE_DEFAULT, Revenue decimal(38,2), UnitsSold int, OrderCount int);
    CREATE TABLE #B03 (Seq int IDENTITY, CategoryId smallint, CategoryName nvarchar(60) COLLATE DATABASE_DEFAULT, Revenue decimal(38,2), UnitsSold int, OrderCount int);
    INSERT #C03 (CategoryId, CategoryName, Revenue, UnitsSold, OrderCount) EXEC sys.sp_executesql @SqlQ03,  @Params, @StartDate, @EndDate, @CityId, @Status, 1, @PageSize;
    INSERT #B03 (CategoryId, CategoryName, Revenue, UnitsSold, OrderCount) EXEC sys.sp_executesql @Q03_Sql, @Params, @StartDate, @EndDate, @CityId, @Status, 1, @PageSize;
    INSERT @V SELECT N'Q03 = özgün sorgu (satır + sıra, iki yönlü EXCEPT)', CONCAT((SELECT COUNT(*) FROM (SELECT * FROM #C03 EXCEPT SELECT * FROM #B03) x), N' fark'), N'0 fark',
                     CASE WHEN NOT EXISTS (SELECT * FROM #C03 EXCEPT SELECT * FROM #B03) AND NOT EXISTS (SELECT * FROM #B03 EXCEPT SELECT * FROM #C03) THEN 1 ELSE 0 END;
    INSERT @V SELECT N'Q03 = F3 SHA-256',
                     h, '31EF1ED56DD2EAAA72A03B6B439C5FE522193C0AFFBF5D06A72087D27F023B2D', CASE WHEN h = '31EF1ED56DD2EAAA72A03B6B439C5FE522193C0AFFBF5D06A72087D27F023B2D' THEN 1 ELSE 0 END
    FROM (SELECT CONVERT(varchar(64), HASHBYTES('SHA2_256', STRING_AGG(CONVERT(nvarchar(max), CONCAT_WS('|', CategoryId, CategoryName, Revenue, UnitsSold, OrderCount)), N'¶') WITHIN GROUP (ORDER BY Seq)), 2) AS h FROM #C03) x;

    /* Q04 */
    CREATE TABLE #C04 (PurchasingCustomers int, RepeatCustomers int, RepeatRatePct decimal(5,2));
    CREATE TABLE #B04 (PurchasingCustomers int, RepeatCustomers int, RepeatRatePct decimal(5,2));
    INSERT #C04 EXEC sys.sp_executesql @SqlQ04,  @Params, @StartDate, @EndDate, @CityId, @Status, 1, @PageSize;
    INSERT #B04 EXEC sys.sp_executesql @Q04_Sql, @Params, @StartDate, @EndDate, @CityId, @Status, 1, @PageSize;
    INSERT @V SELECT N'Q04 = F3 referansı (67406 | 46269 | 68.64)', CONCAT_WS(' | ', PurchasingCustomers, RepeatCustomers, RepeatRatePct), N'67406 | 46269 | 68.64',
                     CASE WHEN CONCAT_WS(' | ', PurchasingCustomers, RepeatCustomers, RepeatRatePct) = N'67406 | 46269 | 68.64' THEN 1 ELSE 0 END FROM #C04;
    INSERT @V SELECT N'Q04 = özgün sorgu (iki yönlü EXCEPT)', CONCAT((SELECT COUNT(*) FROM (SELECT * FROM #C04 EXCEPT SELECT * FROM #B04) x), N' fark'), N'0 fark',
                     CASE WHEN NOT EXISTS (SELECT * FROM #C04 EXCEPT SELECT * FROM #B04) AND NOT EXISTS (SELECT * FROM #B04 EXCEPT SELECT * FROM #C04) THEN 1 ELSE 0 END;

    SELECT 'VERIFY' AS Tag, N'$(Set)' AS SetName, CASE WHEN Ok = 1 THEN 'PASS' ELSE 'FAIL' END AS Result, Item, Candidate, Expected FROM @V;
    DECLARE @VFail int = (SELECT COUNT(*) FROM @V WHERE Ok = 0), @VCount int = (SELECT COUNT(*) FROM @V);
    IF @VFail > 0 THROW 50505, N'Sonuç doğrulaması BAŞARISIZ.', 1;
    PRINT CONCAT(N'Doğrulama ($(Set)): ', @VCount, N' kontrol, hepsi başarılı.');
END

/* =====================================================================
   MEASURE — 1 ısınma + Runs; execution_count tam 1 artmalı
   ===================================================================== */
IF N'$(Mode)' = N'MEASURE'
BEGIN
    DECLARE @Runs TABLE (Label varchar(12), Run int, ElapsedUs bigint, CpuUs bigint, LogicalReads bigint, PhysicalReads bigint, RowsReturned bigint, Dop bigint, ExecutedAt datetime);
    DECLARE @n int = $(Runs);

    SET @i = (SELECT MIN(CaseId) FROM @Cases);
    WHILE @i IS NOT NULL
    BEGIN
        SELECT @Label = Label, @Tag = Tag, @Sql = Sql, @Page = PageNumber, @Proc = ProcName FROM @Cases WHERE CaseId = @i;
        SET @r = 0;
        WHILE @r <= @n
        BEGIN
            SELECT @EcBefore = ISNULL(SUM(qs.execution_count), 0)
            FROM sys.dm_exec_query_stats qs CROSS APPLY sys.dm_exec_sql_text(qs.sql_handle) t
            WHERE (   (@Proc IS NULL AND t.text LIKE N'(@StartDate date%' AND t.text LIKE N'%' + @Tag + N'%')
                   OR (@Proc IS NOT NULL AND t.objectid = OBJECT_ID(@Proc) AND t.dbid = DB_ID()
                       AND SUBSTRING(t.text, qs.statement_start_offset / 2 + 1, (CASE WHEN qs.statement_end_offset = -1 THEN DATALENGTH(t.text) ELSE qs.statement_end_offset END - qs.statement_start_offset) / 2 + 1) LIKE N'%' + @Tag + N'%'));
            SET @Before = GETDATE();
            EXEC sys.sp_executesql @Sql, @Params, @StartDate, @EndDate, @CityId, @Status, @Page, @PageSize;
            IF @r > 0
            BEGIN
                SELECT @EcAfter = ISNULL(SUM(qs.execution_count), 0)
                FROM sys.dm_exec_query_stats qs CROSS APPLY sys.dm_exec_sql_text(qs.sql_handle) t
                WHERE (   (@Proc IS NULL AND t.text LIKE N'(@StartDate date%' AND t.text LIKE N'%' + @Tag + N'%')
                       OR (@Proc IS NOT NULL AND t.objectid = OBJECT_ID(@Proc) AND t.dbid = DB_ID()
                           AND SUBSTRING(t.text, qs.statement_start_offset / 2 + 1, (CASE WHEN qs.statement_end_offset = -1 THEN DATALENGTH(t.text) ELSE qs.statement_end_offset END - qs.statement_start_offset) / 2 + 1) LIKE N'%' + @Tag + N'%'));
                IF @EcAfter <> @EcBefore + 1 THROW 50506, N'Ölçüm kaydı çalıştırmayla eşleşmedi (execution_count tam 1 artmadı).', 1;

                INSERT @Runs
                SELECT TOP (1) @Label, @r, qs.last_elapsed_time, qs.last_worker_time, qs.last_logical_reads, qs.last_physical_reads, qs.last_rows, qs.last_dop, qs.last_execution_time
                FROM sys.dm_exec_query_stats qs CROSS APPLY sys.dm_exec_sql_text(qs.sql_handle) t
                WHERE (   (@Proc IS NULL AND t.text LIKE N'(@StartDate date%' AND t.text LIKE N'%' + @Tag + N'%')
                       OR (@Proc IS NOT NULL AND t.objectid = OBJECT_ID(@Proc) AND t.dbid = DB_ID()
                           AND SUBSTRING(t.text, qs.statement_start_offset / 2 + 1, (CASE WHEN qs.statement_end_offset = -1 THEN DATALENGTH(t.text) ELSE qs.statement_end_offset END - qs.statement_start_offset) / 2 + 1) LIKE N'%' + @Tag + N'%'))
                ORDER BY qs.last_execution_time DESC;
                IF NOT EXISTS (SELECT 1 FROM @Runs WHERE Label = @Label AND Run = @r AND ExecutedAt >= DATEADD(second, -1, @Before))
                    THROW 50507, N'Ölçüm kaydı eski.', 1;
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
   PLAN — gerçek plan + tablo bazında okuma (zamanlamadan ayrı oturum)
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
