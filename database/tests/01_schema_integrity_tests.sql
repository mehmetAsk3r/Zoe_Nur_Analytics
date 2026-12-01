/* =====================================================================
   SalesPulse — database/tests/01_schema_integrity_tests.sql
   F1 · Kısıt ve hesaplanan kolon testleri.

   Bütün testler TEK transaction içinde çalışır ve sonunda ROLLBACK edilir:
   veritabanında kalıcı test verisi bırakmaz.

   Çalıştırma:
     sqlcmd -S "MEHMET\SQLEXPRESS" -E -I -C -b -f 65001 -d ZoeNurAnalyticsTestDb -i database\tests\01_schema_integrity_tests.sql
   (Tablolar boş olmalı. F2'den sonra ana veritabanı dolu olduğundan testler test veritabanında koşar.)
   Beklenen hata kodları: 0 = başarılı olmalı · 547 = CHECK/FK ihlali · 2627 = PK/UNIQUE ihlali
   ===================================================================== */

:on error exit
SET NOCOUNT ON;
SET XACT_ABORT OFF;   -- kısıt ihlali yalnız o ifadeyi durdursun, transaction açık kalsın
GO

IF DB_NAME() NOT IN (N'ZoeNurAnalyticsDb', N'ZoeNurAnalyticsTestDb')
    THROW 50010, N'Testler yalnız ZoeNurAnalyticsDb veya ZoeNurAnalyticsTestDb üzerinde çalışır.', 1;
IF EXISTS (SELECT 1 FROM dbo.Cities) OR EXISTS (SELECT 1 FROM dbo.Orders)
    THROW 50011, N'Tablolar boş değil; testler yalnız boş şemada çalıştırılır.', 1;
GO

DECLARE @Results TABLE (Id int IDENTITY, TestName nvarchar(120), Expected int, Actual int, Passed AS CAST(CASE WHEN Expected = Actual THEN 1 ELSE 0 END AS bit));
DECLARE @Cases TABLE (Id int IDENTITY, TestName nvarchar(120), Sql nvarchar(max), Expected int);

BEGIN TRANSACTION;

/* ---------- Geçerli temel veri ---------- */
INSERT dbo.Cities (CityId, Name, Region) VALUES (34, N'İstanbul', N'Marmara'), (6, N'Ankara', N'İç Anadolu');
INSERT dbo.Categories (CategoryId, Code, Name) VALUES (1, 'ELK', N'Elektronik');
INSERT dbo.Products (ProductId, Sku, Name, CategoryId, ListPrice) VALUES (1, 'SKU-ELK-0001', N'Kablosuz Kulaklık', 1, 100.00);
INSERT dbo.Customers (CustomerId, CustomerNo, Name, Email, Segment, CityId, AddressLine)
VALUES (1, 'CUST-000001', N'Test Müşteri', 'test.musteri@example.com', 1, 34, N'Test Cad. No:1 Kadıköy');
INSERT dbo.Orders (OrderId, OrderNo, CustomerId, OrderDate, Status, ShipCityId, ShipAddressLine, Subtotal, DiscountAmount, ShippingFee, ShippedAt, DeliveredAt)
VALUES (1, 'ZN-2025-0000001', 1, '2025-03-10T10:00:00', 3, 34, N'Test Cad. No:1 Kadıköy', 250.00, 20.00, 15.00, '2025-03-11T09:00:00', '2025-03-13T14:00:00');
INSERT dbo.OrderDetails (OrderId, LineNumber, ProductId, Quantity, UnitPrice) VALUES (1, 1, 1, 2, 100.00), (1, 2, 1, 1, 50.00);
INSERT dbo.Payments (PaymentId, OrderId, Method, Status, Amount, PaidAt, RefundedAt) VALUES (1, 1, 1, 2, 245.00, '2025-03-10T10:00:00', NULL);
INSERT dbo.SeedRuns (SeedValue, AnchorDate, MonthsCovered, ScriptVersion) VALUES (20261201, '2026-12-01', 36, 'test');
/* Ödemesi OLMAYAN sipariş: ödeme CHECK testleri UNIQUE(OrderId)'ye takılmadan kendi kuralını sınasın diye */
INSERT dbo.Orders (OrderId, OrderNo, CustomerId, OrderDate, Status, ShipCityId, ShipAddressLine, Subtotal, DiscountAmount, ShippingFee, ShippedAt)
VALUES (5, 'ZN-2025-0000005', 1, '2025-05-01T10:00:00', 2, 34, N'Test Cad. No:1 Kadıköy', 110.00, 0, 0, '2025-05-02T10:00:00');

/* ---------- Hesaplanan kolonlar ---------- */
INSERT @Results (TestName, Expected, Actual)
SELECT N'LineTotal = Quantity × UnitPrice (2×100 ve 1×50)', 1,
       CASE WHEN (SELECT SUM(CASE WHEN LineTotal = Quantity * UnitPrice THEN 1 ELSE 0 END) FROM dbo.OrderDetails WHERE OrderId = 1) = 2
             AND (SELECT SUM(LineTotal) FROM dbo.OrderDetails WHERE OrderId = 1) = 250.00 THEN 1 ELSE 0 END;
INSERT @Results (TestName, Expected, Actual)
SELECT N'TotalAmount = Subtotal − DiscountAmount + ShippingFee (250 − 20 + 15 = 245)', 1,
       CASE WHEN (SELECT TotalAmount FROM dbo.Orders WHERE OrderId = 1) = 245.00 THEN 1 ELSE 0 END;
INSERT @Results (TestName, Expected, Actual)
SELECT N'SeedRuns varsayılanları (Status=Running, StartedAt dolu)', 1,
       CASE WHEN EXISTS (SELECT 1 FROM dbo.SeedRuns WHERE Status = 'Running' AND StartedAt IS NOT NULL AND CompletedAt IS NULL) THEN 1 ELSE 0 END;

/* ---------- Test vakaları ---------- */
INSERT @Cases (TestName, Sql, Expected) VALUES
-- Geçerli senaryolar (0 = hata beklenmez)
(N'Geçerli: iptal sipariş + iptal ödeme (tahsil edilmedi)',
 N'INSERT dbo.Orders (OrderId,OrderNo,CustomerId,OrderDate,Status,ShipCityId,ShipAddressLine,Subtotal,DiscountAmount,ShippingFee) VALUES (2,''ZN-2025-0000002'',1,''2025-04-01'',4,6,N''A'',100,0,0);
   INSERT dbo.OrderDetails (OrderId,LineNumber,ProductId,Quantity,UnitPrice) VALUES (2,1,1,1,100);
   INSERT dbo.Payments (PaymentId,OrderId,Method,Status,Amount) VALUES (2,2,1,4,100);', 0),
(N'Geçerli: kargodaki sipariş + kapıda ödeme beklemede',
 N'INSERT dbo.Orders (OrderId,OrderNo,CustomerId,OrderDate,Status,ShipCityId,ShipAddressLine,Subtotal,DiscountAmount,ShippingFee,ShippedAt) VALUES (3,''ZN-2025-0000003'',1,''2025-05-01'',2,34,N''A'',100,0,10,''2025-05-02'');
   INSERT dbo.Payments (PaymentId,OrderId,Method,Status,Amount) VALUES (3,3,4,1,110);', 0),
(N'Geçerli: iade sipariş + iade edilmiş ödeme',
 N'INSERT dbo.Orders (OrderId,OrderNo,CustomerId,OrderDate,Status,ShipCityId,ShipAddressLine,Subtotal,DiscountAmount,ShippingFee,ShippedAt,DeliveredAt) VALUES (4,''ZN-2026-0000004'',1,''2026-01-05'',5,34,N''A'',100,10,0,''2026-01-06'',''2026-01-08'');
   INSERT dbo.Payments (PaymentId,OrderId,Method,Status,Amount,PaidAt,RefundedAt) VALUES (4,4,2,3,90,''2026-01-05'',''2026-01-20'');', 0),
-- Cities
(N'Cities: CityId 0', N'INSERT dbo.Cities VALUES (0,N''X'',N''Ege'')', 547),
(N'Cities: CityId 82', N'INSERT dbo.Cities VALUES (82,N''X'',N''Ege'')', 547),
(N'Cities: geçersiz bölge', N'INSERT dbo.Cities VALUES (35,N''İzmir'',N''Trakya'')', 547),
(N'Cities: aynı ad (Türkçe harmanlama: "istanbul" = "İstanbul")', N'INSERT dbo.Cities VALUES (35,N''istanbul'',N''Ege'')', 2627),
-- Categories
(N'Categories: CategoryId 0', N'INSERT dbo.Categories VALUES (0,''MOD'',N''Moda'')', 547),
(N'Categories: küçük harf kod', N'INSERT dbo.Categories VALUES (2,''mod'',N''Moda'')', 547),
(N'Categories: tekrar eden kod', N'INSERT dbo.Categories VALUES (2,''ELK'',N''Moda'')', 2627),
-- Products
(N'Products: fiyat 0', N'INSERT dbo.Products VALUES (2,''SKU-ELK-0002'',N''X'',1,0)', 547),
(N'Products: SKU biçimi', N'INSERT dbo.Products VALUES (2,''ELK-0002'',N''X'',1,10)', 547),
(N'Products: olmayan kategori (FK)', N'INSERT dbo.Products VALUES (2,''SKU-ELK-0002'',N''X'',99,10)', 547),
(N'Products: tekrar eden SKU', N'INSERT dbo.Products VALUES (2,''SKU-ELK-0001'',N''X'',1,10)', 2627),
-- Customers
(N'Customers: segment 3', N'INSERT dbo.Customers VALUES (2,''CUST-000002'',N''X'',''x2@example.com'',3,34,N''A'')', 547),
(N'Customers: gerçek alan adlı e-posta', N'INSERT dbo.Customers VALUES (2,''CUST-000002'',N''X'',''x2@gmail.com'',1,34,N''A'')', 547),
(N'Customers: müşteri no biçimi', N'INSERT dbo.Customers VALUES (2,''C-2'',N''X'',''x2@example.com'',1,34,N''A'')', 547),
(N'Customers: olmayan şehir (FK)', N'INSERT dbo.Customers VALUES (2,''CUST-000002'',N''X'',''x2@example.com'',1,7,N''A'')', 547),
(N'Customers: tekrar eden e-posta', N'INSERT dbo.Customers VALUES (2,''CUST-000002'',N''X'',''test.musteri@example.com'',1,34,N''A'')', 2627),
-- Orders
(N'Orders: Subtotal 0', N'INSERT dbo.Orders (OrderId,OrderNo,CustomerId,OrderDate,Status,ShipCityId,ShipAddressLine,Subtotal,DiscountAmount,ShippingFee) VALUES (100,''ZN-2025-0000100'',1,''2025-06-01'',1,34,N''A'',0,0,0)', 547),
(N'Orders: negatif kargo ücreti', N'INSERT dbo.Orders (OrderId,OrderNo,CustomerId,OrderDate,Status,ShipCityId,ShipAddressLine,Subtotal,DiscountAmount,ShippingFee) VALUES (100,''ZN-2025-0000100'',1,''2025-06-01'',1,34,N''A'',100,0,-1)', 547),
(N'Orders: indirim > ara toplam', N'INSERT dbo.Orders (OrderId,OrderNo,CustomerId,OrderDate,Status,ShipCityId,ShipAddressLine,Subtotal,DiscountAmount,ShippingFee) VALUES (100,''ZN-2025-0000100'',1,''2025-06-01'',1,34,N''A'',100,101,0)', 547),
(N'Orders: durum 6', N'INSERT dbo.Orders (OrderId,OrderNo,CustomerId,OrderDate,Status,ShipCityId,ShipAddressLine,Subtotal,DiscountAmount,ShippingFee) VALUES (100,''ZN-2025-0000100'',1,''2025-06-01'',6,34,N''A'',100,0,0)', 547),
(N'Orders: teslim edildi ama ShippedAt yok', N'INSERT dbo.Orders (OrderId,OrderNo,CustomerId,OrderDate,Status,ShipCityId,ShipAddressLine,Subtotal,DiscountAmount,ShippingFee,DeliveredAt) VALUES (100,''ZN-2025-0000100'',1,''2025-06-01'',3,34,N''A'',100,0,0,''2025-06-03'')', 547),
(N'Orders: iptal ama kargolanmış', N'INSERT dbo.Orders (OrderId,OrderNo,CustomerId,OrderDate,Status,ShipCityId,ShipAddressLine,Subtotal,DiscountAmount,ShippingFee,ShippedAt) VALUES (100,''ZN-2025-0000100'',1,''2025-06-01'',4,34,N''A'',100,0,0,''2025-06-02'')', 547),
(N'Orders: ShippedAt < OrderDate', N'INSERT dbo.Orders (OrderId,OrderNo,CustomerId,OrderDate,Status,ShipCityId,ShipAddressLine,Subtotal,DiscountAmount,ShippingFee,ShippedAt) VALUES (100,''ZN-2025-0000100'',1,''2025-06-01'',2,34,N''A'',100,0,0,''2025-05-30'')', 547),
(N'Orders: DeliveredAt < ShippedAt', N'INSERT dbo.Orders (OrderId,OrderNo,CustomerId,OrderDate,Status,ShipCityId,ShipAddressLine,Subtotal,DiscountAmount,ShippingFee,ShippedAt,DeliveredAt) VALUES (100,''ZN-2025-0000100'',1,''2025-06-01'',3,34,N''A'',100,0,0,''2025-06-05'',''2025-06-04'')', 547),
(N'Orders: sipariş no biçimi', N'INSERT dbo.Orders (OrderId,OrderNo,CustomerId,OrderDate,Status,ShipCityId,ShipAddressLine,Subtotal,DiscountAmount,ShippingFee) VALUES (100,''ZN-25-100'',1,''2025-06-01'',1,34,N''A'',100,0,0)', 547),
(N'Orders: sipariş no yılı ≠ sipariş tarihi yılı', N'INSERT dbo.Orders (OrderId,OrderNo,CustomerId,OrderDate,Status,ShipCityId,ShipAddressLine,Subtotal,DiscountAmount,ShippingFee) VALUES (100,''ZN-2024-0000100'',1,''2025-06-01'',1,34,N''A'',100,0,0)', 547),
(N'Orders: 2020 öncesi tarih', N'INSERT dbo.Orders (OrderId,OrderNo,CustomerId,OrderDate,Status,ShipCityId,ShipAddressLine,Subtotal,DiscountAmount,ShippingFee) VALUES (100,''ZN-2019-0000100'',1,''2019-06-01'',1,34,N''A'',100,0,0)', 547),
(N'Orders: olmayan müşteri (FK)', N'INSERT dbo.Orders (OrderId,OrderNo,CustomerId,OrderDate,Status,ShipCityId,ShipAddressLine,Subtotal,DiscountAmount,ShippingFee) VALUES (100,''ZN-2025-0000100'',999,''2025-06-01'',1,34,N''A'',100,0,0)', 547),
(N'Orders: olmayan teslimat şehri (FK)', N'INSERT dbo.Orders (OrderId,OrderNo,CustomerId,OrderDate,Status,ShipCityId,ShipAddressLine,Subtotal,DiscountAmount,ShippingFee) VALUES (100,''ZN-2025-0000100'',1,''2025-06-01'',1,7,N''A'',100,0,0)', 547),
(N'Orders: tekrar eden sipariş no', N'INSERT dbo.Orders (OrderId,OrderNo,CustomerId,OrderDate,Status,ShipCityId,ShipAddressLine,Subtotal,DiscountAmount,ShippingFee) VALUES (100,''ZN-2025-0000001'',1,''2025-06-01'',1,34,N''A'',100,0,0)', 2627),
-- OrderDetails
(N'OrderDetails: miktar 0', N'INSERT dbo.OrderDetails (OrderId,LineNumber,ProductId,Quantity,UnitPrice) VALUES (1,3,1,0,10)', 547),
(N'OrderDetails: miktar 1000', N'INSERT dbo.OrderDetails (OrderId,LineNumber,ProductId,Quantity,UnitPrice) VALUES (1,3,1,1000,10)', 547),
(N'OrderDetails: negatif birim fiyat', N'INSERT dbo.OrderDetails (OrderId,LineNumber,ProductId,Quantity,UnitPrice) VALUES (1,3,1,1,-5)', 547),
(N'OrderDetails: satır no 0', N'INSERT dbo.OrderDetails (OrderId,LineNumber,ProductId,Quantity,UnitPrice) VALUES (1,0,1,1,10)', 547),
(N'OrderDetails: olmayan ürün (FK)', N'INSERT dbo.OrderDetails (OrderId,LineNumber,ProductId,Quantity,UnitPrice) VALUES (1,3,999,1,10)', 547),
(N'OrderDetails: olmayan sipariş (FK)', N'INSERT dbo.OrderDetails (OrderId,LineNumber,ProductId,Quantity,UnitPrice) VALUES (999,1,1,1,10)', 547),
(N'OrderDetails: tekrar eden (OrderId, LineNumber)', N'INSERT dbo.OrderDetails (OrderId,LineNumber,ProductId,Quantity,UnitPrice) VALUES (1,1,1,1,10)', 2627),
-- Payments
(N'Payments: kartla ödeme beklemede olamaz', N'INSERT dbo.Payments (PaymentId,OrderId,Method,Status,Amount) VALUES (10,5,1,1,110)', 547),
(N'Payments: tahsil edildi ama PaidAt yok', N'INSERT dbo.Payments (PaymentId,OrderId,Method,Status,Amount) VALUES (10,5,1,2,110)', 547),
(N'Payments: RefundedAt < PaidAt', N'INSERT dbo.Payments (PaymentId,OrderId,Method,Status,Amount,PaidAt,RefundedAt) VALUES (10,5,1,3,110,''2025-05-05'',''2025-05-01'')', 547),
(N'Payments: iptal edilmiş ödemede PaidAt', N'INSERT dbo.Payments (PaymentId,OrderId,Method,Status,Amount,PaidAt) VALUES (10,5,1,4,110,''2025-05-01'')', 547),
(N'Payments: negatif tutar', N'INSERT dbo.Payments (PaymentId,OrderId,Method,Status,Amount,PaidAt) VALUES (10,5,1,2,-1,''2025-05-01'')', 547),
(N'Payments: durum 5', N'INSERT dbo.Payments (PaymentId,OrderId,Method,Status,Amount,PaidAt) VALUES (10,5,1,5,110,''2025-05-01'')', 547),
(N'Payments: yöntem 6', N'INSERT dbo.Payments (PaymentId,OrderId,Method,Status,Amount,PaidAt) VALUES (10,5,6,2,110,''2025-05-01'')', 547),
(N'Payments: aynı siparişe ikinci ödeme', N'INSERT dbo.Payments (PaymentId,OrderId,Method,Status,Amount,PaidAt) VALUES (10,1,1,2,245,''2025-03-10'')', 2627),
(N'Payments: olmayan sipariş (FK)', N'INSERT dbo.Payments (PaymentId,OrderId,Method,Status,Amount,PaidAt) VALUES (10,999,1,2,10,''2025-03-10'')', 547),
-- Silme koruması (FK, NO ACTION)
(N'Silme: kalemi olan sipariş silinemez', N'DELETE dbo.Orders WHERE OrderId = 1', 547),
(N'Silme: kullanılan şehir silinemez', N'DELETE dbo.Cities WHERE CityId = 34', 547),
-- SeedRuns
(N'SeedRuns: geçersiz durum', N'INSERT dbo.SeedRuns (SeedValue,AnchorDate,MonthsCovered,ScriptVersion,Status) VALUES (1,''2026-12-01'',36,''t'',''Done'')', 547),
(N'SeedRuns: tamamlandı ama CompletedAt yok', N'INSERT dbo.SeedRuns (SeedValue,AnchorDate,MonthsCovered,ScriptVersion,Status) VALUES (1,''2026-12-01'',36,''t'',''Completed'')', 547),
(N'SeedRuns: MonthsCovered 0', N'INSERT dbo.SeedRuns (SeedValue,AnchorDate,MonthsCovered,ScriptVersion) VALUES (1,''2026-12-01'',0,''t'')', 547);

/* ---------- Vakaları çalıştır ---------- */
DECLARE @i int = 1, @n int = (SELECT COUNT(*) FROM @Cases), @sql nvarchar(max), @name nvarchar(120), @exp int, @act int;
WHILE @i <= @n
BEGIN
    SELECT @sql = Sql, @name = TestName, @exp = Expected FROM @Cases WHERE Id = @i;
    SET @act = 0;
    BEGIN TRY
        EXEC sys.sp_executesql @sql;
    END TRY
    BEGIN CATCH
        SET @act = ERROR_NUMBER();
    END CATCH
    INSERT @Results (TestName, Expected, Actual) VALUES (@name, @exp, @act);
    SET @i += 1;
END

/* ---------- Geri al ---------- */
IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;

/* IDENTITY sayacı ROLLBACK ile geri dönmez: tablo boşsa sayaç sıfırlanır, ilk gerçek kayıt yine 1 olur. */
IF NOT EXISTS (SELECT 1 FROM dbo.SeedRuns)
    DBCC CHECKIDENT (N'dbo.SeedRuns', RESEED, 0) WITH NO_INFOMSGS;

/* ---------- Rapor ---------- */
SELECT Id, CASE WHEN Passed = 1 THEN 'PASS' ELSE 'FAIL' END AS Result, Expected, Actual, TestName FROM @Results ORDER BY Id;

DECLARE @Total int = (SELECT COUNT(*) FROM @Results), @Failed int = (SELECT COUNT(*) FROM @Results WHERE Passed = 0);
DECLARE @Leftover int =
      (SELECT COUNT(*) FROM dbo.Cities) + (SELECT COUNT(*) FROM dbo.Categories) + (SELECT COUNT(*) FROM dbo.Products)
    + (SELECT COUNT(*) FROM dbo.Customers) + (SELECT COUNT(*) FROM dbo.Orders) + (SELECT COUNT(*) FROM dbo.OrderDetails)
    + (SELECT COUNT(*) FROM dbo.Payments) + (SELECT COUNT(*) FROM dbo.SeedRuns);

PRINT CONCAT(N'Toplam: ', @Total, N' · Başarılı: ', @Total - @Failed, N' · Başarısız: ', @Failed, N' · Geri alma sonrası kalan satır: ', @Leftover);

IF @Failed > 0 OR @Leftover > 0
    THROW 50012, N'Şema bütünlük testleri BAŞARISIZ.', 1;
GO
