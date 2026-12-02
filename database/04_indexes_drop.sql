/* =====================================================================
   SalesPulse (ZoeNur Analytics) — 04_indexes_drop.sql
   F4 · 04_indexes.sql ile oluşturulan indeksleri kaldırır.

   Çalıştırma:
     sqlcmd -S "MEHMET\SQLEXPRESS" -E -I -C -b -f 65001 -d ZoeNurAnalyticsDb -i database\04_indexes_drop.sql -v Scope=NONFINAL

   Scope=NONFINAL → nihai mimaride OLMAYAN F4 indeksleri (aşama C ve aday indeksler); nihai indeksler kalır
   Scope=ALL      → 04_indexes.sql'in bütün indeksleri (ör. indekssiz A/B ölçümünü tekrarlamak için)

   Güvenlik: yalnız aşağıda ADIYLA listelenen indeksler kaldırılır. PK ve UNIQUE kısıt indeksleri
   hiçbir koşulda kaldırılmaz (ad listesi + is_primary_key/is_unique_constraint denetimi). Veri değişmez.
   ===================================================================== */

:on error exit
SET NOCOUNT ON;
GO

IF DB_NAME() <> N'ZoeNurAnalyticsDb' THROW 50610, N'Yalnız ZoeNurAnalyticsDb.', 1;
IF N'$(Scope)' NOT IN (N'NONFINAL', N'ALL') THROW 50611, N'Scope NONFINAL veya ALL olmalı.', 1;
GO

DECLARE @Targets TABLE (TableName sysname, IndexName sysname, IsFinal bit);
INSERT @Targets VALUES
 (N'OrderDetails', N'IX_OrderDetails_ProductId', 0),
 (N'Orders',       N'IX_Orders_CustomerId_OrderDate', 0),
 (N'Orders',       N'IX_Orders_OrderDate', 0),
 (N'Orders',       N'NCCI_Orders', 1),
 (N'OrderDetails', N'NCCI_OrderDetails', 1),
 (N'Orders',       N'IX_Orders_ShipCity_Status_OrderDate', 1);

DECLARE @t sysname, @ix sysname, @sql nvarchar(400);
DECLARE c CURSOR LOCAL FAST_FORWARD FOR
    SELECT x.TableName, x.IndexName
    FROM @Targets x
    JOIN sys.indexes i ON i.object_id = OBJECT_ID(N'dbo.' + x.TableName) AND i.name = x.IndexName
    WHERE i.is_primary_key = 0 AND i.is_unique_constraint = 0
      AND (N'$(Scope)' = N'ALL' OR x.IsFinal = 0);
OPEN c; FETCH NEXT FROM c INTO @t, @ix;
WHILE @@FETCH_STATUS = 0
BEGIN
    SET @sql = N'DROP INDEX ' + QUOTENAME(@ix) + N' ON dbo.' + QUOTENAME(@t) + N';';
    EXEC (@sql);
    PRINT CONCAT(N'Kaldırıldı: ', @t, N'.', @ix);
    FETCH NEXT FROM c INTO @t, @ix;
END
CLOSE c; DEALLOCATE c;
GO
