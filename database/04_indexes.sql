/* =====================================================================
   SalesPulse (ZoeNur Analytics) — 04_indexes.sql
   F4 · Performans indeksleri. Ayrıntı ve indeks–sorgu eşleşmesi:
   docs/performance.md §7 · docs/database-schema.md §6 · docs/decisions.md D48–D50

   Çalıştırma (repo kökünden):
     sqlcmd -S "MEHMET\SQLEXPRESS" -E -I -C -b -f 65001 -d ZoeNurAnalyticsDb -i database\04_indexes.sql -v Profile=FINAL

   Profile (yalnız EKSİK indeksleri oluşturur; fazlalığı kaldırmak 04_indexes_drop.sql'in işidir):
     FINAL         → nihai mimari: IX_Orders_ShipCity_Status_OrderDate + NCCI_Orders + NCCI_OrderDetails
     C             → aşama C1/C2 ölçüm düzeni: IX_Orders_OrderDate + IX_Orders_ShipCity_Status_OrderDate
     C_CANDIDATES  → C + F4'te denenen adaylar (IX_OrderDetails_ProductId, IX_Orders_CustomerId_OrderDate)
     E             → C + NCCI_Orders + NCCI_OrderDetails
   Bir aşamayı birebir yeniden kurmak için: 04_indexes_drop.sql Scope=ALL → 04_indexes.sql Profile=<aşama>

   Güvenli ve tekrar çalıştırılabilir: yalnız ZoeNurAnalyticsDb; PK/UNIQUE indekslerine dokunmaz; veri değiştirmez.
   ===================================================================== */

:on error exit
SET NOCOUNT ON;
GO

IF DB_NAME() <> N'ZoeNurAnalyticsDb' THROW 50600, N'İndeksler yalnız ZoeNurAnalyticsDb üzerinde oluşturulur.', 1;
IF N'$(Profile)' NOT IN (N'FINAL', N'C', N'C_CANDIDATES', N'E') THROW 50601, N'Profile FINAL, C, C_CANDIDATES veya E olmalı.', 1;
GO

/* IX_Orders_ShipCity_Status_OrderDate · NİHAİ · Q02 Order Explorer
   Eşitlik filtreleri (il, durum) önde, ardından sayfalamanın sıralaması (OrderDate DESC, OrderId DESC):
   sıralama indeksten gelir, OFFSET satırları yalnız dar anahtar düzeyinde atlanır. Tüm profillerde var. */
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.Orders') AND name = N'IX_Orders_ShipCity_Status_OrderDate')
BEGIN
    CREATE NONCLUSTERED INDEX IX_Orders_ShipCity_Status_OrderDate
        ON dbo.Orders (ShipCityId, Status, OrderDate DESC, OrderId DESC);
    PRINT N'Oluşturuldu: IX_Orders_ShipCity_Status_OrderDate';
END
GO

/* IX_Orders_OrderDate · aşama C (Q01, Q03, Q04 için tarih aralığı + KPI kolonları).
   Nihai mimaride YOK: NCCI_Orders varken hiçbir sorgu planında kullanılmadı (D49). */
IF N'$(Profile)' IN (N'C', N'C_CANDIDATES', N'E')
   AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.Orders') AND name = N'IX_Orders_OrderDate')
BEGIN
    CREATE NONCLUSTERED INDEX IX_Orders_OrderDate
        ON dbo.Orders (OrderDate)
        INCLUDE (Status, CustomerId, Subtotal);
    PRINT N'Oluşturuldu: IX_Orders_OrderDate';
END
GO

/* F4 adayları · ölçüldü, nihai mimariye ALINMADI (D49):
   IX_OrderDetails_ProductId     → Q03'ü yavaşlattı (optimizer seçti, merge join yerine hash join)
   IX_Orders_CustomerId_OrderDate → hiçbir planda kullanılmadı */
IF N'$(Profile)' = N'C_CANDIDATES'
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.OrderDetails') AND name = N'IX_OrderDetails_ProductId')
    BEGIN
        CREATE NONCLUSTERED INDEX IX_OrderDetails_ProductId ON dbo.OrderDetails (ProductId) INCLUDE (Quantity, LineTotal);
        PRINT N'Oluşturuldu (aday): IX_OrderDetails_ProductId';
    END
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.Orders') AND name = N'IX_Orders_CustomerId_OrderDate')
    BEGIN
        CREATE NONCLUSTERED INDEX IX_Orders_CustomerId_OrderDate ON dbo.Orders (CustomerId, OrderDate) INCLUDE (Status);
        PRINT N'Oluşturuldu (aday): IX_Orders_CustomerId_OrderDate';
    END
END
GO

/* NCCI_Orders · NİHAİ · Q01 KPI ve Q04 tekrar alışveriş (batch mode toplama), Q03 sipariş filtresi.
   NCCI_OrderDetails · NİHAİ · Q03 kategori cirosu.
   LineTotal hesaplanan kolon olduğundan columnstore'a alınamaz (hata 35307) → tanımındaki Quantity, UnitPrice (D47). */
IF N'$(Profile)' IN (N'FINAL', N'E')
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.Orders') AND name = N'NCCI_Orders')
    BEGIN
        CREATE NONCLUSTERED COLUMNSTORE INDEX NCCI_Orders
            ON dbo.Orders (OrderId, OrderDate, Status, CustomerId, Subtotal);
        PRINT N'Oluşturuldu: NCCI_Orders';
    END
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.OrderDetails') AND name = N'NCCI_OrderDetails')
    BEGIN
        CREATE NONCLUSTERED COLUMNSTORE INDEX NCCI_OrderDetails
            ON dbo.OrderDetails (OrderId, ProductId, Quantity, UnitPrice);
        PRINT N'Oluşturuldu: NCCI_OrderDetails';
    END
END
GO

SELECT 'IDX' AS Tag, OBJECT_NAME(i.object_id) AS TableName, i.name AS IndexName, i.type_desc,
       CAST(SUM(ps.used_page_count) * 8 / 1024.0 AS decimal(10,1)) AS UsedMB
FROM sys.indexes i
JOIN sys.tables t ON t.object_id = i.object_id
JOIN sys.dm_db_partition_stats ps ON ps.object_id = i.object_id AND ps.index_id = i.index_id
WHERE i.name LIKE N'IX[_]%' OR i.name LIKE N'NCCI[_]%'
GROUP BY i.object_id, i.name, i.type_desc
ORDER BY TableName, IndexName;
GO
