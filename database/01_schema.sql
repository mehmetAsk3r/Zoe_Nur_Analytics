/* =====================================================================
   SalesPulse (ZoeNur Analytics) — 01_schema.sql
   F1 · İlişkisel şema. Ayrıntı: docs/database-schema.md

   Çalıştırma (UTF-8 kod sayfası ZORUNLU; DatabaseName ZORUNLU):
     sqlcmd -S "MEHMET\SQLEXPRESS" -E -I -C -b -f 65001 -v DatabaseName=ZoeNurAnalyticsDb -i database\01_schema.sql
     (test veritabanı için: -v DatabaseName=ZoeNurAnalyticsTestDb)

   Güvenlik ve tekrar çalıştırma:
   - Yalnız ZoeNurAnalyticsDb veya ZoeNurAnalyticsTestDb'ye dokunur; başka ad reddedilir. Yoksa oluşturur.
   - DROP / TRUNCATE / DELETE içermez; mevcut veriyi silmez.
   - Şema yoksa  → 8 tabloyu TEK transaction içinde kurar, doğrular, sonra COMMIT.
   - Şema tam ve beklenenle aynıysa → hiçbir değişiklik yapmaz.
   - Kısmi ya da farklı bir yapı bulursa → farkları listeler ve DURUR.
   - Bu fazda yalnız PK ve UNIQUE indeksleri vardır (performans indeksleri F4).
   - F6.2 (TD16): ZoeNurAnalyticsDb için AUTO_CLOSE OFF — yalnız ON ise değiştirir; test veritabanına uygulanmaz.
   ===================================================================== */

:on error exit
SET NOCOUNT ON;
GO

/* ---------- 0. Veritabanı (yalnız izinli iki ad) ---------- */
IF N'$(DatabaseName)' NOT IN (N'ZoeNurAnalyticsDb', N'ZoeNurAnalyticsTestDb')
    THROW 50000, N'DatabaseName yalnız ZoeNurAnalyticsDb veya ZoeNurAnalyticsTestDb olabilir. Script durduruldu.', 1;
GO

IF DB_ID(N'$(DatabaseName)') IS NULL
BEGIN
    CREATE DATABASE [$(DatabaseName)] COLLATE Turkish_100_CI_AS;
    PRINT N'Veritabanı oluşturuldu: $(DatabaseName) (Turkish_100_CI_AS)';
END
ELSE
    PRINT N'Veritabanı zaten var: $(DatabaseName) — üzerine yazılmayacak.';
GO

IF (SELECT collation_name FROM sys.databases WHERE name = N'$(DatabaseName)') <> N'Turkish_100_CI_AS'
    THROW 50001, N'$(DatabaseName) beklenen harmanlamada (Turkish_100_CI_AS) değil. Script durduruldu.', 1;
GO

/* Veri sentetik ve yeniden üretilebilir → SIMPLE recovery (log büyümesini sınırlar). Yalnız gerekiyorsa değiştirilir. */
IF (SELECT recovery_model_desc FROM sys.databases WHERE name = N'$(DatabaseName)') <> N'SIMPLE'
    ALTER DATABASE [$(DatabaseName)] SET RECOVERY SIMPLE;
GO

/* F6.2 · TD16: Express'te varsayılan AUTO_CLOSE ON → son bağlantı kapanınca DB kapanır, plan önbelleği ve
   tampon havuzu boşalır (soğuk açılış ~120–170 ms + yeniden derleme). Onay yalnız uygulama veritabanı içindir;
   test veritabanının ayarı bu betikle DEĞİŞTİRİLMEZ. ROLLBACK IMMEDIATE yok (başka oturumu kesmez).
   Geri dönüş: database/rollback/F62_rollback_auto_close.sql */
IF N'$(DatabaseName)' = N'ZoeNurAnalyticsDb'
   AND (SELECT is_auto_close_on FROM sys.databases WHERE name = N'$(DatabaseName)') = 1
    ALTER DATABASE [$(DatabaseName)] SET AUTO_CLOSE OFF;
GO

USE [$(DatabaseName)];
GO

IF DB_NAME() <> N'$(DatabaseName)'
    THROW 50002, N'Yanlış veritabanı bağlamı. Script durduruldu.', 1;
GO

SET XACT_ABORT ON;
SET NOCOUNT ON;

/* ---------- 1. Beklenen şema (doğrulama için tek kaynak) ---------- */
DECLARE @ExpectedColumns TABLE
(
    TableName sysname, ColumnName sysname, TypeName sysname,
    CharLength int NULL, NumPrecision tinyint NULL, NumScale tinyint NULL,
    IsNullable bit, IsComputed bit, IsIdentity bit
);
INSERT @ExpectedColumns VALUES
 (N'Cities',N'CityId',N'tinyint',NULL,NULL,NULL,0,0,0),
 (N'Cities',N'Name',N'nvarchar',50,NULL,NULL,0,0,0),
 (N'Cities',N'Region',N'nvarchar',20,NULL,NULL,0,0,0),
 (N'Categories',N'CategoryId',N'smallint',NULL,NULL,NULL,0,0,0),
 (N'Categories',N'Code',N'char',3,NULL,NULL,0,0,0),
 (N'Categories',N'Name',N'nvarchar',60,NULL,NULL,0,0,0),
 (N'Products',N'ProductId',N'int',NULL,NULL,NULL,0,0,0),
 (N'Products',N'Sku',N'varchar',12,NULL,NULL,0,0,0),
 (N'Products',N'Name',N'nvarchar',150,NULL,NULL,0,0,0),
 (N'Products',N'CategoryId',N'smallint',NULL,NULL,NULL,0,0,0),
 (N'Products',N'ListPrice',N'decimal',NULL,18,2,0,0,0),
 (N'Customers',N'CustomerId',N'int',NULL,NULL,NULL,0,0,0),
 (N'Customers',N'CustomerNo',N'varchar',11,NULL,NULL,0,0,0),
 (N'Customers',N'Name',N'nvarchar',150,NULL,NULL,0,0,0),
 (N'Customers',N'Email',N'varchar',254,NULL,NULL,0,0,0),
 (N'Customers',N'Segment',N'tinyint',NULL,NULL,NULL,0,0,0),
 (N'Customers',N'CityId',N'tinyint',NULL,NULL,NULL,0,0,0),
 (N'Customers',N'AddressLine',N'nvarchar',200,NULL,NULL,0,0,0),
 (N'Orders',N'OrderId',N'int',NULL,NULL,NULL,0,0,0),
 (N'Orders',N'OrderNo',N'varchar',15,NULL,NULL,0,0,0),
 (N'Orders',N'CustomerId',N'int',NULL,NULL,NULL,0,0,0),
 (N'Orders',N'OrderDate',N'datetime2',NULL,NULL,0,0,0,0),
 (N'Orders',N'Status',N'tinyint',NULL,NULL,NULL,0,0,0),
 (N'Orders',N'ShipCityId',N'tinyint',NULL,NULL,NULL,0,0,0),
 (N'Orders',N'ShipAddressLine',N'nvarchar',200,NULL,NULL,0,0,0),
 (N'Orders',N'Subtotal',N'decimal',NULL,18,2,0,0,0),
 (N'Orders',N'DiscountAmount',N'decimal',NULL,18,2,0,0,0),
 (N'Orders',N'ShippingFee',N'decimal',NULL,18,2,0,0,0),
 (N'Orders',N'TotalAmount',N'decimal',NULL,18,2,1,1,0),
 (N'Orders',N'ShippedAt',N'datetime2',NULL,NULL,0,1,0,0),
 (N'Orders',N'DeliveredAt',N'datetime2',NULL,NULL,0,1,0,0),
 (N'OrderDetails',N'OrderId',N'int',NULL,NULL,NULL,0,0,0),
 (N'OrderDetails',N'LineNumber',N'tinyint',NULL,NULL,NULL,0,0,0),
 (N'OrderDetails',N'ProductId',N'int',NULL,NULL,NULL,0,0,0),
 (N'OrderDetails',N'Quantity',N'smallint',NULL,NULL,NULL,0,0,0),
 (N'OrderDetails',N'UnitPrice',N'decimal',NULL,18,2,0,0,0),
 (N'OrderDetails',N'LineTotal',N'decimal',NULL,18,2,1,1,0),
 (N'Payments',N'PaymentId',N'int',NULL,NULL,NULL,0,0,0),
 (N'Payments',N'OrderId',N'int',NULL,NULL,NULL,0,0,0),
 (N'Payments',N'Method',N'tinyint',NULL,NULL,NULL,0,0,0),
 (N'Payments',N'Status',N'tinyint',NULL,NULL,NULL,0,0,0),
 (N'Payments',N'Amount',N'decimal',NULL,18,2,0,0,0),
 (N'Payments',N'PaidAt',N'datetime2',NULL,NULL,0,1,0,0),
 (N'Payments',N'RefundedAt',N'datetime2',NULL,NULL,0,1,0,0),
 (N'SeedRuns',N'SeedRunId',N'int',NULL,NULL,NULL,0,0,1),
 (N'SeedRuns',N'SeedValue',N'int',NULL,NULL,NULL,0,0,0),
 (N'SeedRuns',N'AnchorDate',N'date',NULL,NULL,NULL,0,0,0),
 (N'SeedRuns',N'MonthsCovered',N'tinyint',NULL,NULL,NULL,0,0,0),
 (N'SeedRuns',N'ScriptVersion',N'varchar',20,NULL,NULL,0,0,0),
 (N'SeedRuns',N'Status',N'varchar',12,NULL,NULL,0,0,0),
 (N'SeedRuns',N'StartedAt',N'datetime2',NULL,NULL,0,0,0,0),
 (N'SeedRuns',N'CompletedAt',N'datetime2',NULL,NULL,0,1,0,0),
 (N'SeedRuns',N'CustomersCount',N'int',NULL,NULL,NULL,1,0,0),
 (N'SeedRuns',N'ProductsCount',N'int',NULL,NULL,NULL,1,0,0),
 (N'SeedRuns',N'OrdersCount',N'int',NULL,NULL,NULL,1,0,0),
 (N'SeedRuns',N'OrderDetailsCount',N'int',NULL,NULL,NULL,1,0,0),
 (N'SeedRuns',N'PaymentsCount',N'int',NULL,NULL,NULL,1,0,0),
 (N'SeedRuns',N'Notes',N'nvarchar',400,NULL,NULL,1,0,0);

DECLARE @ExpectedConstraints TABLE (TableName sysname, ConstraintName sysname, ConstraintType char(2));
INSERT @ExpectedConstraints VALUES
 (N'Cities',N'PK_Cities','PK'),(N'Cities',N'UQ_Cities_Name','UQ'),
 (N'Cities',N'CK_Cities_CityId_Range','C'),(N'Cities',N'CK_Cities_Region','C'),
 (N'Categories',N'PK_Categories','PK'),(N'Categories',N'UQ_Categories_Code','UQ'),(N'Categories',N'UQ_Categories_Name','UQ'),
 (N'Categories',N'CK_Categories_CategoryId_Positive','C'),(N'Categories',N'CK_Categories_Code_Format','C'),
 (N'Products',N'PK_Products','PK'),(N'Products',N'UQ_Products_Sku','UQ'),(N'Products',N'FK_Products_Categories','F'),
 (N'Products',N'CK_Products_ProductId_Positive','C'),(N'Products',N'CK_Products_Sku_Format','C'),(N'Products',N'CK_Products_ListPrice_Positive','C'),
 (N'Customers',N'PK_Customers','PK'),(N'Customers',N'UQ_Customers_CustomerNo','UQ'),(N'Customers',N'UQ_Customers_Email','UQ'),
 (N'Customers',N'FK_Customers_Cities','F'),(N'Customers',N'CK_Customers_CustomerId_Positive','C'),(N'Customers',N'CK_Customers_Segment','C'),
 (N'Customers',N'CK_Customers_CustomerNo_Format','C'),(N'Customers',N'CK_Customers_Email_Synthetic','C'),
 (N'Orders',N'PK_Orders','PK'),(N'Orders',N'UQ_Orders_OrderNo','UQ'),
 (N'Orders',N'FK_Orders_Customers','F'),(N'Orders',N'FK_Orders_Cities_ShipCity','F'),
 (N'Orders',N'CK_Orders_OrderId_Positive','C'),(N'Orders',N'CK_Orders_Status','C'),(N'Orders',N'CK_Orders_Subtotal_Positive','C'),
 (N'Orders',N'CK_Orders_Amounts_NonNegative','C'),(N'Orders',N'CK_Orders_Discount_NotAboveSubtotal','C'),
 (N'Orders',N'CK_Orders_StatusDates','C'),(N'Orders',N'CK_Orders_DateSequence','C'),(N'Orders',N'CK_Orders_OrderDate_Lower','C'),
 (N'Orders',N'CK_Orders_OrderNo_Format','C'),(N'Orders',N'CK_Orders_OrderNo_Year','C'),
 (N'OrderDetails',N'PK_OrderDetails','PK'),(N'OrderDetails',N'FK_OrderDetails_Orders','F'),(N'OrderDetails',N'FK_OrderDetails_Products','F'),
 (N'OrderDetails',N'CK_OrderDetails_LineNumber','C'),(N'OrderDetails',N'CK_OrderDetails_Quantity','C'),(N'OrderDetails',N'CK_OrderDetails_UnitPrice_Positive','C'),
 (N'Payments',N'PK_Payments','PK'),(N'Payments',N'UQ_Payments_OrderId','UQ'),(N'Payments',N'FK_Payments_Orders','F'),
 (N'Payments',N'CK_Payments_PaymentId_Positive','C'),(N'Payments',N'CK_Payments_Method','C'),(N'Payments',N'CK_Payments_Status','C'),
 (N'Payments',N'CK_Payments_Amount_NonNegative','C'),(N'Payments',N'CK_Payments_Pending_CashOnDelivery','C'),(N'Payments',N'CK_Payments_StatusDates','C'),
 (N'SeedRuns',N'PK_SeedRuns','PK'),(N'SeedRuns',N'DF_SeedRuns_Status','D'),(N'SeedRuns',N'DF_SeedRuns_StartedAt','D'),
 (N'SeedRuns',N'CK_SeedRuns_Status','C'),(N'SeedRuns',N'CK_SeedRuns_MonthsCovered','C'),(N'SeedRuns',N'CK_SeedRuns_Completion','C');

/* ---------- 2. Mevcut durumun tespiti ---------- */
DECLARE @UserTables int = (SELECT COUNT(*) FROM sys.tables WHERE is_ms_shipped = 0);
DECLARE @OurTables  int = (SELECT COUNT(*) FROM sys.tables t WHERE t.is_ms_shipped = 0
                             AND t.name IN (SELECT DISTINCT TableName FROM @ExpectedColumns) AND SCHEMA_NAME(t.schema_id) = N'dbo');
DECLARE @Mode varchar(10);
DECLARE @OwnTransaction bit = 0;   -- yalnız bu script'in açtığı transaction kapatılır

IF @UserTables = 0
    SET @Mode = 'CREATE';
ELSE IF @OurTables = 8 AND @UserTables = 8
    SET @Mode = 'VERIFY';
ELSE
BEGIN
    SELECT SCHEMA_NAME(schema_id) AS SchemaName, name AS TableName FROM sys.tables WHERE is_ms_shipped = 0 ORDER BY name;
    DECLARE @msg nvarchar(400) = CONCAT(N'Kısmi veya beklenmeyen şema: ', @UserTables, N' kullanıcı tablosu var, beklenen 8 tablodan ',
                                        @OurTables, N' tanesi mevcut. Hiçbir değişiklik yapılmadı.');
    THROW 50003, @msg, 1;
END

PRINT CONCAT(N'Mod: ', @Mode);

/* ---------- 3. Oluşturma (yalnız boş veritabanında) ---------- */
IF @Mode = 'CREATE'
BEGIN
    BEGIN TRANSACTION;
    SET @OwnTransaction = 1;

    /* 3.1 Cities — CityId = plaka kodu (1–81) */
    CREATE TABLE dbo.Cities
    (
        CityId  tinyint       NOT NULL,
        Name    nvarchar(50)  NOT NULL,
        Region  nvarchar(20)  NOT NULL,
        CONSTRAINT PK_Cities PRIMARY KEY CLUSTERED (CityId),
        CONSTRAINT UQ_Cities_Name UNIQUE (Name),
        CONSTRAINT CK_Cities_CityId_Range CHECK (CityId BETWEEN 1 AND 81),
        CONSTRAINT CK_Cities_Region CHECK (Region IN (N'Marmara', N'Ege', N'Akdeniz', N'İç Anadolu', N'Karadeniz', N'Doğu Anadolu', N'Güneydoğu Anadolu'))
    );

    /* 3.2 Categories — Code = SKU öneki (3 büyük harf) */
    CREATE TABLE dbo.Categories
    (
        CategoryId smallint     NOT NULL,
        Code       char(3)      NOT NULL,
        Name       nvarchar(60) NOT NULL,
        CONSTRAINT PK_Categories PRIMARY KEY CLUSTERED (CategoryId),
        CONSTRAINT UQ_Categories_Code UNIQUE (Code),
        CONSTRAINT UQ_Categories_Name UNIQUE (Name),
        CONSTRAINT CK_Categories_CategoryId_Positive CHECK (CategoryId > 0),
        CONSTRAINT CK_Categories_Code_Format CHECK (Code COLLATE Latin1_General_BIN LIKE '[A-Z][A-Z][A-Z]')
    );

    /* 3.3 Products — stok yönetimi MVP dışı */
    CREATE TABLE dbo.Products
    (
        ProductId  int           NOT NULL,
        Sku        varchar(12)   NOT NULL,
        Name       nvarchar(150) NOT NULL,
        CategoryId smallint      NOT NULL,
        ListPrice  decimal(18,2) NOT NULL,
        CONSTRAINT PK_Products PRIMARY KEY CLUSTERED (ProductId),
        CONSTRAINT UQ_Products_Sku UNIQUE (Sku),
        CONSTRAINT FK_Products_Categories FOREIGN KEY (CategoryId) REFERENCES dbo.Categories (CategoryId),
        CONSTRAINT CK_Products_ProductId_Positive CHECK (ProductId > 0),
        CONSTRAINT CK_Products_Sku_Format CHECK (Sku COLLATE Latin1_General_BIN LIKE 'SKU-[A-Z][A-Z][A-Z]-[0-9][0-9][0-9][0-9]'),
        CONSTRAINT CK_Products_ListPrice_Positive CHECK (ListPrice > 0)
    );

    /* 3.4 Customers — güncel adres; telefon yok; e-posta yalnız ayrılmış alan adları */
    CREATE TABLE dbo.Customers
    (
        CustomerId  int           NOT NULL,
        CustomerNo  varchar(11)   NOT NULL,
        Name        nvarchar(150) NOT NULL,
        Email       varchar(254)  NOT NULL,
        Segment     tinyint       NOT NULL,   -- 1 Bireysel · 2 Kurumsal
        CityId      tinyint       NOT NULL,
        AddressLine nvarchar(200) NOT NULL,
        CONSTRAINT PK_Customers PRIMARY KEY CLUSTERED (CustomerId),
        CONSTRAINT UQ_Customers_CustomerNo UNIQUE (CustomerNo),
        CONSTRAINT UQ_Customers_Email UNIQUE (Email),
        CONSTRAINT FK_Customers_Cities FOREIGN KEY (CityId) REFERENCES dbo.Cities (CityId),
        CONSTRAINT CK_Customers_CustomerId_Positive CHECK (CustomerId > 0),
        CONSTRAINT CK_Customers_Segment CHECK (Segment IN (1, 2)),
        CONSTRAINT CK_Customers_CustomerNo_Format CHECK (CustomerNo COLLATE Latin1_General_BIN LIKE 'CUST-[0-9][0-9][0-9][0-9][0-9][0-9]'),
        CONSTRAINT CK_Customers_Email_Synthetic CHECK (
            Email LIKE '_%@_%._%'
            AND (Email LIKE '%@example.com' OR Email LIKE '%@example.org' OR Email LIKE '%.test'))
    );

    /* 3.5 Orders — sipariş anındaki teslimat adresi ve şehri (müşteri adresi değişse de korunur) */
    CREATE TABLE dbo.Orders
    (
        OrderId         int           NOT NULL,
        OrderNo         varchar(15)   NOT NULL,   -- ZN-YYYY-NNNNNNN
        CustomerId      int           NOT NULL,
        OrderDate       datetime2(0)  NOT NULL,   -- CreatedAt yerine
        Status          tinyint       NOT NULL,   -- 1 Hazırlanıyor · 2 Kargoda · 3 Teslim Edildi · 4 İptal · 5 İade
        ShipCityId      tinyint       NOT NULL,
        ShipAddressLine nvarchar(200) NOT NULL,
        Subtotal        decimal(18,2) NOT NULL,   -- = Σ OrderDetails.LineTotal (tablolar arası; 07_consistency_checks)
        DiscountAmount  decimal(18,2) NOT NULL,
        ShippingFee     decimal(18,2) NOT NULL,
        TotalAmount     AS CAST(Subtotal - DiscountAmount + ShippingFee AS decimal(18,2)) PERSISTED,
        ShippedAt       datetime2(0)  NULL,
        DeliveredAt     datetime2(0)  NULL,
        CONSTRAINT PK_Orders PRIMARY KEY CLUSTERED (OrderId),
        CONSTRAINT UQ_Orders_OrderNo UNIQUE (OrderNo),
        CONSTRAINT FK_Orders_Customers FOREIGN KEY (CustomerId) REFERENCES dbo.Customers (CustomerId),
        CONSTRAINT FK_Orders_Cities_ShipCity FOREIGN KEY (ShipCityId) REFERENCES dbo.Cities (CityId),
        CONSTRAINT CK_Orders_OrderId_Positive CHECK (OrderId > 0),
        CONSTRAINT CK_Orders_Status CHECK (Status BETWEEN 1 AND 5),
        CONSTRAINT CK_Orders_Subtotal_Positive CHECK (Subtotal > 0),
        CONSTRAINT CK_Orders_Amounts_NonNegative CHECK (DiscountAmount >= 0 AND ShippingFee >= 0),
        CONSTRAINT CK_Orders_Discount_NotAboveSubtotal CHECK (DiscountAmount <= Subtotal),
        CONSTRAINT CK_Orders_StatusDates CHECK (
               (Status IN (1, 4) AND ShippedAt IS NULL     AND DeliveredAt IS NULL)
            OR (Status = 2       AND ShippedAt IS NOT NULL AND DeliveredAt IS NULL)
            OR (Status IN (3, 5) AND ShippedAt IS NOT NULL AND DeliveredAt IS NOT NULL)),
        CONSTRAINT CK_Orders_DateSequence CHECK (
                (ShippedAt   IS NULL OR ShippedAt   >= OrderDate)
            AND (DeliveredAt IS NULL OR DeliveredAt >= ShippedAt)),
        CONSTRAINT CK_Orders_OrderDate_Lower CHECK (OrderDate >= '2020-01-01'),
        CONSTRAINT CK_Orders_OrderNo_Format CHECK (OrderNo COLLATE Latin1_General_BIN LIKE 'ZN-[0-9][0-9][0-9][0-9]-[0-9][0-9][0-9][0-9][0-9][0-9][0-9]'),
        CONSTRAINT CK_Orders_OrderNo_Year CHECK (SUBSTRING(OrderNo, 4, 4) = CONVERT(char(4), YEAR(OrderDate)))
    );

    /* 3.6 OrderDetails — bileşik anahtar: kalemler siparişe göre fiziksel olarak bir arada */
    CREATE TABLE dbo.OrderDetails
    (
        OrderId    int           NOT NULL,
        LineNumber tinyint       NOT NULL,
        ProductId  int           NOT NULL,
        Quantity   smallint      NOT NULL,
        UnitPrice  decimal(18,2) NOT NULL,   -- satış anındaki fiyat (ListPrice'tan bağımsız)
        LineTotal  AS CAST(Quantity * UnitPrice AS decimal(18,2)) PERSISTED,
        CONSTRAINT PK_OrderDetails PRIMARY KEY CLUSTERED (OrderId, LineNumber),
        CONSTRAINT FK_OrderDetails_Orders FOREIGN KEY (OrderId) REFERENCES dbo.Orders (OrderId),
        CONSTRAINT FK_OrderDetails_Products FOREIGN KEY (ProductId) REFERENCES dbo.Products (ProductId),
        CONSTRAINT CK_OrderDetails_LineNumber CHECK (LineNumber >= 1),
        CONSTRAINT CK_OrderDetails_Quantity CHECK (Quantity BETWEEN 1 AND 999),
        CONSTRAINT CK_OrderDetails_UnitPrice_Positive CHECK (UnitPrice > 0)
    );

    /* 3.7 Payments — ödeme durumu sipariş durumundan bağımsız; sipariş başına tek ödeme
       Method: 1 Kredi Kartı · 2 Banka Kartı · 3 Havale/EFT · 4 Kapıda Ödeme · 5 Dijital Cüzdan
       Status: 1 Beklemede · 2 Tahsil Edildi · 3 İade Edildi · 4 İptal (tahsil edilmedi) */
    CREATE TABLE dbo.Payments
    (
        PaymentId  int           NOT NULL,
        OrderId    int           NOT NULL,
        Method     tinyint       NOT NULL,
        Status     tinyint       NOT NULL,
        Amount     decimal(18,2) NOT NULL,   -- = Orders.TotalAmount (tablolar arası; 07_consistency_checks)
        PaidAt     datetime2(0)  NULL,
        RefundedAt datetime2(0)  NULL,
        CONSTRAINT PK_Payments PRIMARY KEY CLUSTERED (PaymentId),
        CONSTRAINT UQ_Payments_OrderId UNIQUE (OrderId),
        CONSTRAINT FK_Payments_Orders FOREIGN KEY (OrderId) REFERENCES dbo.Orders (OrderId),
        CONSTRAINT CK_Payments_PaymentId_Positive CHECK (PaymentId > 0),
        CONSTRAINT CK_Payments_Method CHECK (Method BETWEEN 1 AND 5),
        CONSTRAINT CK_Payments_Status CHECK (Status BETWEEN 1 AND 4),
        CONSTRAINT CK_Payments_Amount_NonNegative CHECK (Amount >= 0),
        CONSTRAINT CK_Payments_Pending_CashOnDelivery CHECK (Status <> 1 OR Method = 4),
        CONSTRAINT CK_Payments_StatusDates CHECK (
               (Status IN (1, 4) AND PaidAt IS NULL     AND RefundedAt IS NULL)
            OR (Status = 2       AND PaidAt IS NOT NULL AND RefundedAt IS NULL)
            OR (Status = 3       AND PaidAt IS NOT NULL AND RefundedAt IS NOT NULL AND RefundedAt >= PaidAt))
    );

    /* 3.8 SeedRuns — veri üretiminin tekrar üretilebilirlik kaydı (F2) */
    CREATE TABLE dbo.SeedRuns
    (
        SeedRunId         int IDENTITY(1,1) NOT NULL,
        SeedValue         int           NOT NULL,
        AnchorDate        date          NOT NULL,
        MonthsCovered     tinyint       NOT NULL,
        ScriptVersion     varchar(20)   NOT NULL,
        Status            varchar(12)   NOT NULL CONSTRAINT DF_SeedRuns_Status DEFAULT ('Running'),
        StartedAt         datetime2(0)  NOT NULL CONSTRAINT DF_SeedRuns_StartedAt DEFAULT (SYSUTCDATETIME()),
        CompletedAt       datetime2(0)  NULL,
        CustomersCount    int           NULL,
        ProductsCount     int           NULL,
        OrdersCount       int           NULL,
        OrderDetailsCount int           NULL,
        PaymentsCount     int           NULL,
        Notes             nvarchar(400) NULL,
        CONSTRAINT PK_SeedRuns PRIMARY KEY CLUSTERED (SeedRunId),
        CONSTRAINT CK_SeedRuns_Status CHECK (Status IN ('Running', 'Completed', 'Failed')),
        CONSTRAINT CK_SeedRuns_MonthsCovered CHECK (MonthsCovered BETWEEN 1 AND 120),
        CONSTRAINT CK_SeedRuns_Completion CHECK (
               (Status = 'Running' AND CompletedAt IS NULL)
            OR (Status IN ('Completed', 'Failed') AND CompletedAt IS NOT NULL AND CompletedAt >= StartedAt))
    );

    PRINT N'8 tablo oluşturuldu (transaction açık, doğrulama bekleniyor).';
END

/* ---------- 4. Doğrulama (her iki modda) ---------- */
DECLARE @ActualColumns TABLE
(
    TableName sysname, ColumnName sysname, TypeName sysname,
    CharLength int NULL, NumPrecision tinyint NULL, NumScale tinyint NULL,
    IsNullable bit, IsComputed bit, IsIdentity bit
);
INSERT @ActualColumns
SELECT t.name, c.name, ty.name,
       CASE WHEN ty.name IN (N'nvarchar', N'nchar') THEN c.max_length / 2
            WHEN ty.name IN (N'varchar', N'char')   THEN c.max_length END,
       CASE WHEN ty.name = N'decimal' THEN c.precision END,
       CASE WHEN ty.name IN (N'decimal', N'datetime2') THEN c.scale END,
       c.is_nullable, c.is_computed, c.is_identity
FROM sys.tables t
JOIN sys.columns c ON c.object_id = t.object_id
JOIN sys.types ty  ON ty.user_type_id = c.user_type_id
WHERE t.is_ms_shipped = 0;

DECLARE @ActualConstraints TABLE (TableName sysname, ConstraintName sysname, ConstraintType char(2));
INSERT @ActualConstraints
SELECT OBJECT_NAME(o.parent_object_id), o.name, RTRIM(o.type)
FROM sys.objects o
WHERE o.type IN ('PK', 'UQ', 'F', 'C', 'D') AND OBJECTPROPERTY(o.parent_object_id, 'IsMSShipped') = 0;

DECLARE @Diff TABLE (Kind nvarchar(30), Detail nvarchar(400));

INSERT @Diff
SELECT N'Eksik/farklı kolon', CONCAT(TableName, '.', ColumnName, ' ', TypeName, ' len=', CharLength, ' p=', NumPrecision, ' s=', NumScale, ' null=', IsNullable, ' comp=', IsComputed, ' id=', IsIdentity)
FROM (SELECT * FROM @ExpectedColumns EXCEPT SELECT * FROM @ActualColumns) x
UNION ALL
SELECT N'Beklenmeyen kolon', CONCAT(TableName, '.', ColumnName, ' ', TypeName, ' len=', CharLength, ' p=', NumPrecision, ' s=', NumScale, ' null=', IsNullable, ' comp=', IsComputed, ' id=', IsIdentity)
FROM (SELECT * FROM @ActualColumns EXCEPT SELECT * FROM @ExpectedColumns) x
UNION ALL
SELECT N'Eksik kısıt', CONCAT(TableName, '.', ConstraintName, ' (', ConstraintType, ')')
FROM (SELECT * FROM @ExpectedConstraints EXCEPT SELECT * FROM @ActualConstraints) x
UNION ALL
SELECT N'Beklenmeyen kısıt', CONCAT(TableName, '.', ConstraintName, ' (', ConstraintType, ')')
FROM (SELECT * FROM @ActualConstraints EXCEPT SELECT * FROM @ExpectedConstraints) x
UNION ALL
SELECT N'Güvenilmeyen kısıt', CONCAT(OBJECT_NAME(parent_object_id), '.', name)
FROM sys.check_constraints WHERE is_not_trusted = 1 OR is_disabled = 1
UNION ALL
SELECT N'Güvenilmeyen FK', CONCAT(OBJECT_NAME(parent_object_id), '.', name)
FROM sys.foreign_keys WHERE is_not_trusted = 1 OR is_disabled = 1
UNION ALL
SELECT N'Beklenmeyen indeks', CONCAT(OBJECT_NAME(i.object_id), '.', i.name)
FROM sys.indexes i
JOIN sys.tables t ON t.object_id = i.object_id AND t.is_ms_shipped = 0
WHERE i.type > 0 AND i.is_primary_key = 0 AND i.is_unique_constraint = 0
  AND i.name NOT LIKE N'IX[_]%' AND i.name NOT LIKE N'NCCI[_]%';   -- performans indeksleri 04_indexes.sql'in sorumluluğunda (F4)

IF EXISTS (SELECT 1 FROM @Diff)
BEGIN
    SELECT Kind, Detail FROM @Diff ORDER BY Kind, Detail;
    IF @OwnTransaction = 1 ROLLBACK TRANSACTION;
    THROW 50004, N'Şema beklenen tanımla uyuşmuyor (farklar yukarıda). Oluşturma modundaysa her şey geri alındı.', 1;
END

IF @OwnTransaction = 1
BEGIN
    COMMIT TRANSACTION;
    PRINT N'Şema doğrulandı ve kaydedildi (COMMIT).';
END
ELSE
    PRINT N'Şema zaten beklenen tanımla birebir aynı — değişiklik yapılmadı.';

SELECT N'Tablo' AS Item, COUNT(DISTINCT TableName) AS Count FROM @ActualColumns
UNION ALL SELECT N'Kolon', COUNT(*) FROM @ActualColumns
UNION ALL SELECT N'Kısıt', COUNT(*) FROM @ActualConstraints;
GO
