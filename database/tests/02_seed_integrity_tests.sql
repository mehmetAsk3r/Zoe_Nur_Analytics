/* =====================================================================
   SalesPulse — database/tests/02_seed_integrity_tests.sql
   F2 · Üretilen verinin DAĞILIM testleri + (isteğe bağlı) parmak izi. VERİ DEĞİŞTİRMEZ.

   Çalıştırma:
     sqlcmd -S "MEHMET\SQLEXPRESS" -E -I -C -b -f 65001 -d <DB> -v Fingerprint=0 -i database\tests\02_seed_integrity_tests.sql
   Fingerprint=1 → her iş tablosu için satır sayısı + PK sırasına göre dizilmiş TÜM satırların SHA2_256 özeti
   ve sayısal sütun toplamları yazdırılır (yalnız küçük veri setlerinde; tekrar üretilebilirlik testi için).
   SeedRuns (çalışma zamanı, kimlik) bilinçli olarak parmak izine DAHİL EDİLMEZ.

   Dağılım eşikleri sentetik modelin beklenen aralıklarıdır; gerçek pazar istatistiği değildir.
   ===================================================================== */

:on error exit
SET NOCOUNT ON;
GO

IF DB_NAME() NOT IN (N'ZoeNurAnalyticsDb', N'ZoeNurAnalyticsTestDb')
    THROW 50300, N'Testler yalnız ZoeNurAnalyticsDb veya ZoeNurAnalyticsTestDb üzerinde çalışır.', 1;
IF NOT EXISTS (SELECT 1 FROM dbo.Orders) THROW 50301, N'Veri yok.', 1;
GO

DECLARE @T TABLE (Id int IDENTITY, Test nvarchar(12), Description nvarchar(160), Value decimal(19,4), MinV decimal(19,4), MaxV decimal(19,4));

DECLARE @Days decimal(19,4) = (SELECT DATEDIFF(day, MIN(OrderDate), MAX(OrderDate)) + 1 FROM dbo.Orders);

WITH oc AS (SELECT CustomerId, COUNT(*) AS N FROM dbo.Orders GROUP BY CustomerId)
INSERT @T SELECT N'D01', N'Kurumsal müşteri oranı', 1.0 * SUM(CASE WHEN Segment = 2 THEN 1 ELSE 0 END) / COUNT(*), 0.04, 0.08 FROM dbo.Customers;

WITH oc AS (SELECT CustomerId, COUNT(*) AS N FROM dbo.Orders GROUP BY CustomerId)
INSERT @T SELECT N'D02', N'Sipariş veren müşteriler içinde tek siparişli oranı', 1.0 * SUM(CASE WHEN N = 1 THEN 1 ELSE 0 END) / COUNT(*), 0.15, 0.45 FROM oc;

WITH oc AS (SELECT CustomerId, COUNT(*) AS N FROM dbo.Orders GROUP BY CustomerId)
INSERT @T SELECT N'D03', N'Tekrar alışveriş oranı (>1 sipariş / sipariş veren)', 1.0 * SUM(CASE WHEN N > 1 THEN 1 ELSE 0 END) / COUNT(*), 0.55, 0.85 FROM oc;

INSERT @T SELECT N'D04', N'Hiç sipariş vermeyen müşteri oranı', 1.0 * SUM(CASE WHEN oc.CustomerId IS NULL THEN 1 ELSE 0 END) / COUNT(*), 0.02, 0.15
    FROM dbo.Customers c LEFT JOIN (SELECT DISTINCT CustomerId FROM dbo.Orders) oc ON oc.CustomerId = c.CustomerId;

WITH cr AS (SELECT o.CustomerId, SUM(o.Subtotal) AS R FROM dbo.Orders o WHERE o.Status NOT IN (4, 5) GROUP BY o.CustomerId),
     rk AS (SELECT R, NTILE(10) OVER (ORDER BY R DESC) AS Decile FROM cr)
INSERT @T SELECT N'D05', N'En yüksek %10 müşterinin ciro payı', SUM(CASE WHEN Decile = 1 THEN R ELSE 0 END) / SUM(R), 0.35, 0.80 FROM rk;

INSERT @T SELECT N'D06', N'Kasım günlük sipariş / genel günlük ortalama',
    (1.0 * SUM(CASE WHEN MONTH(OrderDate) = 11 THEN 1 ELSE 0 END) / NULLIF(COUNT(DISTINCT CASE WHEN MONTH(OrderDate) = 11 THEN CAST(OrderDate AS date) END), 0))
    / (COUNT(*) / @Days), 1.30, 3.00 FROM dbo.Orders;

INSERT @T SELECT N'D07', N'Pazar günlük ortalama / Cumartesi günlük ortalama',
    (1.0 * SUM(CASE WHEN DATEDIFF(day, '19000101', OrderDate) % 7 = 6 THEN 1 ELSE 0 END) / NULLIF(COUNT(DISTINCT CASE WHEN DATEDIFF(day, '19000101', OrderDate) % 7 = 6 THEN CAST(OrderDate AS date) END), 0))
  / (1.0 * SUM(CASE WHEN DATEDIFF(day, '19000101', OrderDate) % 7 = 5 THEN 1 ELSE 0 END) / NULLIF(COUNT(DISTINCT CASE WHEN DATEDIFF(day, '19000101', OrderDate) % 7 = 5 THEN CAST(OrderDate AS date) END), 0)),
    1.05, 1.50 FROM dbo.Orders;

DECLARE @MinD datetime2(0) = (SELECT MIN(OrderDate) FROM dbo.Orders), @MaxD datetime2(0) = (SELECT MAX(OrderDate) FROM dbo.Orders);
INSERT @T SELECT N'D08', N'Son 12 ay sipariş / ilk 12 ay sipariş (büyüme)',
    1.0 * SUM(CASE WHEN OrderDate >= DATEADD(month, -12, @MaxD) THEN 1 ELSE 0 END)
        / NULLIF(SUM(CASE WHEN OrderDate < DATEADD(month, 12, @MinD) THEN 1 ELSE 0 END), 0), 1.05, 1.50 FROM dbo.Orders;

INSERT @T SELECT N'D09', N'Sipariş başına ortalama kalem', 1.0 * (SELECT COUNT(*) FROM dbo.OrderDetails) / (SELECT COUNT(*) FROM dbo.Orders), 1.60, 2.00;
INSERT @T SELECT N'D10', N'İptal oranı', 1.0 * SUM(CASE WHEN Status = 4 THEN 1 ELSE 0 END) / COUNT(*), 0.03, 0.06 FROM dbo.Orders;
INSERT @T SELECT N'D11', N'İade oranı', 1.0 * SUM(CASE WHEN Status = 5 THEN 1 ELSE 0 END) / COUNT(*), 0.03, 0.08 FROM dbo.Orders;
INSERT @T SELECT N'D12', N'Kapıda ödeme oranı (bireysel siparişler)', 1.0 * SUM(CASE WHEN p.Method = 4 THEN 1 ELSE 0 END) / COUNT(*), 0.06, 0.14
    FROM dbo.Payments p JOIN dbo.Orders o ON o.OrderId = p.OrderId JOIN dbo.Customers c ON c.CustomerId = o.CustomerId WHERE c.Segment = 1;
INSERT @T SELECT N'D13', N'Kurumsal siparişlerde kapıda ödeme oranı (0 olmalı)', 1.0 * SUM(CASE WHEN p.Method = 4 THEN 1 ELSE 0 END) / NULLIF(COUNT(*), 0), 0, 0
    FROM dbo.Payments p JOIN dbo.Orders o ON o.OrderId = p.OrderId JOIN dbo.Customers c ON c.CustomerId = o.CustomerId WHERE c.Segment = 2;
INSERT @T SELECT N'D14', N'İndirimli sipariş oranı', 1.0 * SUM(CASE WHEN DiscountAmount > 0 THEN 1 ELSE 0 END) / COUNT(*), 0.10, 0.35 FROM dbo.Orders;
INSERT @T SELECT N'D15', N'Kasım indirim oranı / Ekim indirim oranı',
    (1.0 * SUM(CASE WHEN MONTH(OrderDate) = 11 AND DiscountAmount > 0 THEN 1 ELSE 0 END) / NULLIF(SUM(CASE WHEN MONTH(OrderDate) = 11 THEN 1 ELSE 0 END), 0))
  / NULLIF(1.0 * SUM(CASE WHEN MONTH(OrderDate) = 10 AND DiscountAmount > 0 THEN 1 ELSE 0 END) / NULLIF(SUM(CASE WHEN MONTH(OrderDate) = 10 THEN 1 ELSE 0 END), 0), 0),
    1.50, 5.00 FROM dbo.Orders;
INSERT @T SELECT N'D16', N'Ücretsiz kargo oranı', 1.0 * SUM(CASE WHEN ShippingFee = 0 THEN 1 ELSE 0 END) / COUNT(*), 0.20, 0.95 FROM dbo.Orders;
INSERT @T SELECT N'D17', N'İstanbul sipariş payı (teslimat ili)', 1.0 * SUM(CASE WHEN ShipCityId = 34 THEN 1 ELSE 0 END) / COUNT(*), 0.15, 0.30 FROM dbo.Orders;
WITH pq AS (SELECT ProductId, SUM(Quantity) AS Q FROM dbo.OrderDetails GROUP BY ProductId),
     tq AS (SELECT TOP (10) Q FROM pq ORDER BY Q DESC)
INSERT @T SELECT N'D18', N'En çok satan 10 ürünün adet payı / eşit dağılımdaki payı', (1.0 * (SELECT SUM(Q) FROM tq) / (SELECT SUM(Q) FROM pq)) / (10.0 / (SELECT COUNT(*) FROM dbo.Products)), 3.00, 100.00;
INSERT @T SELECT N'D19', N'Satış fiyatı ≠ güncel liste fiyatı olan kalem oranı', 1.0 * SUM(CASE WHEN d.UnitPrice <> p.ListPrice THEN 1 ELSE 0 END) / COUNT(*), 0.90, 1.00
    FROM dbo.OrderDetails d JOIN dbo.Products p ON p.ProductId = d.ProductId;
INSERT @T SELECT N'D20', N'Geçmiş adres: güncel ilden farklı ile giden sipariş oranı', 1.0 * SUM(CASE WHEN o.ShipCityId <> c.CityId THEN 1 ELSE 0 END) / COUNT(*), 0.02, 0.20
    FROM dbo.Orders o JOIN dbo.Customers c ON c.CustomerId = o.CustomerId;
INSERT @T SELECT N'D21', N'Ortalama teslim süresi (gün, sipariş → teslim)', AVG(DATEDIFF(minute, OrderDate, DeliveredAt) / 1440.0), 1.50, 6.00 FROM dbo.Orders WHERE DeliveredAt IS NOT NULL;
INSERT @T SELECT N'D22', N'E-posta yalnız ayrılmış alan adlarında (ihlal sayısı)', COUNT(*), 0, 0
    FROM dbo.Customers WHERE NOT (Email LIKE '%@example.com' OR Email LIKE '%@example.org' OR Email LIKE '%.test');

SELECT Test, CASE WHEN Value BETWEEN MinV AND MaxV THEN 'PASS' ELSE 'FAIL' END AS Result, CAST(Value AS decimal(19,4)) AS Value, MinV, MaxV, Description FROM @T ORDER BY Id;
DECLARE @F int = (SELECT COUNT(*) FROM @T WHERE Value IS NULL OR Value NOT BETWEEN MinV AND MaxV), @N int = (SELECT COUNT(*) FROM @T);
PRINT CONCAT(N'Dağılım testleri: ', @N, N' · Başarılı: ', @N - @F, N' · Başarısız: ', @F);
IF @F > 0 THROW 50302, N'Dağılım testleri BAŞARISIZ.', 1;
GO

/* ---------- Parmak izi (yalnız Fingerprint=1) ---------- */
IF $(Fingerprint) = 1
BEGIN
    SELECT N'FP' AS Tag, N'Cities' AS TableName, COUNT(*) AS Rows,
           CONVERT(varchar(64), HASHBYTES('SHA2_256', STRING_AGG(CONVERT(nvarchar(max), CONCAT_WS(N'|', CityId, Name, Region)), N'¶') WITHIN GROUP (ORDER BY CityId)), 2) AS Sha256,
           CAST(SUM(CityId) AS decimal(19,2)) AS NumericSum
    FROM dbo.Cities
    UNION ALL
    SELECT N'FP', N'Categories', COUNT(*),
           CONVERT(varchar(64), HASHBYTES('SHA2_256', STRING_AGG(CONVERT(nvarchar(max), CONCAT_WS(N'|', CategoryId, Code, Name)), N'¶') WITHIN GROUP (ORDER BY CategoryId)), 2),
           CAST(SUM(CategoryId) AS decimal(19,2))
    FROM dbo.Categories
    UNION ALL
    SELECT N'FP', N'Products', COUNT(*),
           CONVERT(varchar(64), HASHBYTES('SHA2_256', STRING_AGG(CONVERT(nvarchar(max), CONCAT_WS(N'|', ProductId, Sku, Name, CategoryId, ListPrice)), N'¶') WITHIN GROUP (ORDER BY ProductId)), 2),
           SUM(ListPrice)
    FROM dbo.Products
    UNION ALL
    SELECT N'FP', N'Customers', COUNT(*),
           CONVERT(varchar(64), HASHBYTES('SHA2_256', STRING_AGG(CONVERT(nvarchar(max), CONCAT_WS(N'|', CustomerId, CustomerNo, Name, Email, Segment, CityId, AddressLine)), N'¶') WITHIN GROUP (ORDER BY CustomerId)), 2),
           CAST(SUM(CAST(CityId AS bigint) + Segment) AS decimal(19,2))
    FROM dbo.Customers
    UNION ALL
    SELECT N'FP', N'Orders', COUNT(*),
           CONVERT(varchar(64), HASHBYTES('SHA2_256', STRING_AGG(CONVERT(nvarchar(max), CONCAT_WS(N'|', OrderId, OrderNo, CustomerId, CONVERT(varchar(19), OrderDate, 126), Status, ShipCityId, ShipAddressLine,
                 Subtotal, DiscountAmount, ShippingFee, TotalAmount, ISNULL(CONVERT(varchar(19), ShippedAt, 126), '-'), ISNULL(CONVERT(varchar(19), DeliveredAt, 126), '-'))), N'¶') WITHIN GROUP (ORDER BY OrderId)), 2),
           SUM(TotalAmount)
    FROM dbo.Orders
    UNION ALL
    SELECT N'FP', N'OrderDetails', COUNT(*),
           CONVERT(varchar(64), HASHBYTES('SHA2_256', STRING_AGG(CONVERT(nvarchar(max), CONCAT_WS(N'|', OrderId, LineNumber, ProductId, Quantity, UnitPrice, LineTotal)), N'¶') WITHIN GROUP (ORDER BY OrderId, LineNumber)), 2),
           SUM(LineTotal)
    FROM dbo.OrderDetails
    UNION ALL
    SELECT N'FP', N'Payments', COUNT(*),
           CONVERT(varchar(64), HASHBYTES('SHA2_256', STRING_AGG(CONVERT(nvarchar(max), CONCAT_WS(N'|', PaymentId, OrderId, Method, Status, Amount,
                 ISNULL(CONVERT(varchar(19), PaidAt, 126), '-'), ISNULL(CONVERT(varchar(19), RefundedAt, 126), '-'))), N'¶') WITHIN GROUP (ORDER BY PaymentId)), 2),
           SUM(Amount)
    FROM dbo.Payments;
END
GO
