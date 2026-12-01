/* =====================================================================
   SalesPulse (ZoeNur Analytics) — 02_seed.sql
   F2 · Deterministik sentetik veri üretimi. Ayrıntı: docs/data-generation.md

   Zorunlu sqlcmd değişkenleri (varsayılan YOK — AnchorDate otomatik değişmez):
     DatabaseName      ZoeNurAnalyticsDb | ZoeNurAnalyticsTestDb
     AnchorDate        yyyy-mm-dd  (veri bu günden ÖNCE biter; bugünden ileri olamaz)
     SeedValue         int
     MonthsCovered     1–120
     CustomerCount     1–999.999
     ProductCount      30–30.000
     OrderCount        1–9.999.999 (test veritabanında en fazla 200.000)
     BatchSize         sipariş/parti (veriyi değiştirmez, yalnız transaction boyunu)
     StopAfterBatches  0 = hepsi; >0 = bu kadar partiden sonra dur (devam testi için)

   Örnek (ana veritabanı):
     sqlcmd -S "MEHMET\SQLEXPRESS" -E -I -C -b -f 65001 -i database\02_seed.sql ^
       -v DatabaseName=ZoeNurAnalyticsDb AnchorDate=2026-12-01 SeedValue=20261201 MonthsCovered=36 ^
          CustomerCount=100000 ProductCount=5000 OrderCount=2000000 BatchSize=250000 StopAfterBatches=0

   Güvenlik:
   - Mevcut veriyi SİLMEZ, kısıtları devre dışı BIRAKMAZ, nesne oluşturmaz.
   - Tablolar boşsa üretir; aynı parametrelerle yarım kalmışsa KALDIĞI PARTİDEN devam eder;
     aynı parametrelerle tamamlanmışsa hiçbir şey yapmaz; başka her durumda DURUR.
   - Her parti (sipariş + kalem + ödeme) tek transaction: yarım sipariş oluşmaz.
   - Rastgelelik = SHA2_256(Seed|akış|anahtar) → aynı girdiler, aynı veri.
   ===================================================================== */

:on error exit
SET NOCOUNT ON;
GO

IF N'$(DatabaseName)' NOT IN (N'ZoeNurAnalyticsDb', N'ZoeNurAnalyticsTestDb')
    THROW 50100, N'DatabaseName yalnız ZoeNurAnalyticsDb veya ZoeNurAnalyticsTestDb olabilir.', 1;
GO

USE [$(DatabaseName)];
GO

SET NOCOUNT ON;
SET XACT_ABORT ON;

/* =========================== 0. Parametreler =========================== */
DECLARE @Seed          int          = $(SeedValue);
DECLARE @AnchorDate    date         = '$(AnchorDate)';
DECLARE @Months        int          = $(MonthsCovered);
DECLARE @CustomerCount int          = $(CustomerCount);
DECLARE @ProductCount  int          = $(ProductCount);
DECLARE @OrderCount    int          = $(OrderCount);
DECLARE @BatchSize     int          = $(BatchSize);
DECLARE @StopAfter     int          = $(StopAfterBatches);
DECLARE @ScriptVersion varchar(20)  = 'seed-1.0.0';

DECLARE @P32      bigint       = 4294967296;          -- 2^32: hash dilimi 0..2^32-1
DECLARE @AnchorTs datetime2(0) = CAST(@AnchorDate AS datetime2(0));
DECLARE @StartTs  datetime2(0) = DATEADD(month, -@Months, @AnchorTs);
DECLARE @LastTs   datetime2(0) = DATEADD(second, -1, @AnchorTs);
DECLARE @Days     int          = DATEDIFF(day, @StartTs, @AnchorTs);
DECLARE @Params   nvarchar(200) = CONCAT(N'params: customers=', @CustomerCount, N'; products=', @ProductCount, N'; orders=', @OrderCount);
DECLARE @T0       datetime2(3) = SYSDATETIME();
DECLARE @Msg      nvarchar(400);

IF DB_NAME() NOT IN (N'ZoeNurAnalyticsDb', N'ZoeNurAnalyticsTestDb') THROW 50101, N'Yanlış veritabanı bağlamı.', 1;
IF @AnchorDate > CAST(SYSDATETIME() AS date)                     THROW 50102, N'AnchorDate gelecekte olamaz.', 1;
IF @Months NOT BETWEEN 1 AND 120                                 THROW 50103, N'MonthsCovered 1–120 olmalı.', 1;
IF @CustomerCount NOT BETWEEN 1 AND 999999                       THROW 50104, N'CustomerCount 1–999999 olmalı (CUST-NNNNNN).', 1;
IF @ProductCount NOT BETWEEN 30 AND 30000                        THROW 50105, N'ProductCount 30–30000 olmalı.', 1;
IF @OrderCount NOT BETWEEN 1 AND 9999999                         THROW 50106, N'OrderCount 1–9999999 olmalı (ZN-YYYY-NNNNNNN).', 1;
IF @BatchSize NOT BETWEEN 1000 AND 1000000                       THROW 50107, N'BatchSize 1000–1000000 olmalı.', 1;
IF @StopAfter < 0                                                THROW 50108, N'StopAfterBatches >= 0 olmalı.', 1;
IF DB_NAME() = N'ZoeNurAnalyticsTestDb' AND @OrderCount > 200000 THROW 50109, N'Test veritabanında en fazla 200.000 sipariş üretilir.', 1;
IF YEAR(@StartTs) < 2020                                         THROW 50110, N'Veri 2020 öncesine taşamaz (CK_Orders_OrderDate_Lower).', 1;

/* =========================== 1. Durum tespiti =========================== */
DECLARE @nCity int = (SELECT COUNT(*) FROM dbo.Cities),     @nCat  int = (SELECT COUNT(*) FROM dbo.Categories),
        @nProd int = (SELECT COUNT(*) FROM dbo.Products),   @nCust int = (SELECT COUNT(*) FROM dbo.Customers),
        @nOrd  int = (SELECT COUNT(*) FROM dbo.Orders),     @nDet  int = (SELECT COUNT(*) FROM dbo.OrderDetails),
        @nPay  int = (SELECT COUNT(*) FROM dbo.Payments),   @MaxOrd int = ISNULL((SELECT MAX(OrderId) FROM dbo.Orders), 0);
DECLARE @SameRun bit = CASE WHEN EXISTS (SELECT 1 FROM dbo.SeedRuns
                              WHERE SeedValue = @Seed AND AnchorDate = @AnchorDate AND MonthsCovered = @Months
                                AND ScriptVersion = @ScriptVersion AND Notes LIKE @Params + N'%') THEN 1 ELSE 0 END;
DECLARE @Mode varchar(10);

IF @nCity + @nCat + @nProd + @nCust + @nOrd + @nDet + @nPay = 0
    SET @Mode = 'FRESH';
ELSE IF @SameRun = 1 AND @nCity = 81 AND @nCat = 30 AND @nProd = @ProductCount AND @nCust = @CustomerCount
        AND @nOrd = @MaxOrd AND @nPay = @nOrd
    SET @Mode = CASE WHEN @nOrd = @OrderCount THEN 'DONE' ELSE 'RESUME' END;
ELSE
BEGIN
    SET @Msg = CONCAT(N'Beklenmeyen veri durumu (Cities=', @nCity, N', Products=', @nProd, N', Customers=', @nCust, N', Orders=', @nOrd,
                      N', aynı parametreli SeedRuns=', @SameRun, N'). Hiçbir değişiklik yapılmadı; veri otomatik silinmez.');
    THROW 50111, @Msg, 1;
END

IF @Mode = 'DONE'
BEGIN
    PRINT N'Aynı parametrelerle üretim zaten tamamlanmış — değişiklik yapılmadı.';
    RETURN;
END

DECLARE @NextId int = @MaxOrd + 1;
DECLARE @RunId int;
INSERT dbo.SeedRuns (SeedValue, AnchorDate, MonthsCovered, ScriptVersion, Notes)
VALUES (@Seed, @AnchorDate, @Months, @ScriptVersion,
        CONCAT(@Params, N'; batch=', @BatchSize, CASE WHEN @Mode = 'RESUME' THEN CONCAT(N' | devam: OrderId ', @NextId) ELSE N'' END));
SET @RunId = SCOPE_IDENTITY();
SET @Msg = CONCAT(N'Mod: ', @Mode, N' · SeedRunId=', @RunId, N' · ', @Params, N' · aralık ', CONVERT(varchar(10), @StartTs, 23), N' – ', CONVERT(varchar(10), @LastTs, 23));
RAISERROR(@Msg, 0, 1) WITH NOWAIT;

BEGIN TRY
    /* Aynı oturumda yeniden çalıştırma için yalnız BU script'in geçici tabloları temizlenir (veritabanı tablolarına dokunulmaz). */
    DROP TABLE IF EXISTS #City, #Category, #Adj, #First, #Last, #CoWord, #CoSector, #Mah, #Street, #StreetType,
                         #CityCdf, #CatCdf, #ProductCdf, #CustRaw, #CustAlloc, #CustExtra, #Day, #DayCdf, #HourCdf, #Slots, #Plan, #BO, #BL, #BS;

    /* =========================== 2. Sabit listeler (sentetik model varsayımları) =========================== */
    CREATE TABLE #City (CityId tinyint PRIMARY KEY, Name nvarchar(50) COLLATE DATABASE_DEFAULT, Region nvarchar(20) COLLATE DATABASE_DEFAULT, PopK int);
    INSERT #City VALUES
     (1,N'Adana',N'Akdeniz',2270),(2,N'Adıyaman',N'Güneydoğu Anadolu',630),(3,N'Afyonkarahisar',N'Ege',750),(4,N'Ağrı',N'Doğu Anadolu',510),
     (5,N'Amasya',N'Karadeniz',340),(6,N'Ankara',N'İç Anadolu',5800),(7,N'Antalya',N'Akdeniz',2700),(8,N'Artvin',N'Karadeniz',170),
     (9,N'Aydın',N'Ege',1160),(10,N'Balıkesir',N'Marmara',1260),(11,N'Bilecik',N'Marmara',230),(12,N'Bingöl',N'Doğu Anadolu',280),
     (13,N'Bitlis',N'Doğu Anadolu',360),(14,N'Bolu',N'Karadeniz',320),(15,N'Burdur',N'Akdeniz',270),(16,N'Bursa',N'Marmara',3200),
     (17,N'Çanakkale',N'Marmara',560),(18,N'Çankırı',N'İç Anadolu',200),(19,N'Çorum',N'Karadeniz',520),(20,N'Denizli',N'Ege',1060),
     (21,N'Diyarbakır',N'Güneydoğu Anadolu',1800),(22,N'Edirne',N'Marmara',410),(23,N'Elazığ',N'Doğu Anadolu',590),(24,N'Erzincan',N'Doğu Anadolu',240),
     (25,N'Erzurum',N'Doğu Anadolu',750),(26,N'Eskişehir',N'İç Anadolu',910),(27,N'Gaziantep',N'Güneydoğu Anadolu',2150),(28,N'Giresun',N'Karadeniz',450),
     (29,N'Gümüşhane',N'Karadeniz',145),(30,N'Hakkari',N'Doğu Anadolu',280),(31,N'Hatay',N'Akdeniz',1550),(32,N'Isparta',N'Akdeniz',450),
     (33,N'Mersin',N'Akdeniz',1900),(34,N'İstanbul',N'Marmara',15650),(35,N'İzmir',N'Ege',4480),(36,N'Kars',N'Doğu Anadolu',270),
     (37,N'Kastamonu',N'Karadeniz',380),(38,N'Kayseri',N'İç Anadolu',1450),(39,N'Kırklareli',N'Marmara',370),(40,N'Kırşehir',N'İç Anadolu',245),
     (41,N'Kocaeli',N'Marmara',2100),(42,N'Konya',N'İç Anadolu',2300),(43,N'Kütahya',N'Ege',580),(44,N'Malatya',N'Doğu Anadolu',740),
     (45,N'Manisa',N'Ege',1470),(46,N'Kahramanmaraş',N'Akdeniz',1150),(47,N'Mardin',N'Güneydoğu Anadolu',880),(48,N'Muğla',N'Ege',1050),
     (49,N'Muş',N'Doğu Anadolu',400),(50,N'Nevşehir',N'İç Anadolu',310),(51,N'Niğde',N'İç Anadolu',370),(52,N'Ordu',N'Karadeniz',770),
     (53,N'Rize',N'Karadeniz',345),(54,N'Sakarya',N'Marmara',1100),(55,N'Samsun',N'Karadeniz',1380),(56,N'Siirt',N'Güneydoğu Anadolu',330),
     (57,N'Sinop',N'Karadeniz',220),(58,N'Sivas',N'İç Anadolu',640),(59,N'Tekirdağ',N'Marmara',1170),(60,N'Tokat',N'Karadeniz',600),
     (61,N'Trabzon',N'Karadeniz',820),(62,N'Tunceli',N'Doğu Anadolu',85),(63,N'Şanlıurfa',N'Güneydoğu Anadolu',2200),(64,N'Uşak',N'Ege',375),
     (65,N'Van',N'Doğu Anadolu',1130),(66,N'Yozgat',N'İç Anadolu',420),(67,N'Zonguldak',N'Karadeniz',590),(68,N'Aksaray',N'İç Anadolu',430),
     (69,N'Bayburt',N'Karadeniz',85),(70,N'Karaman',N'İç Anadolu',260),(71,N'Kırıkkale',N'İç Anadolu',280),(72,N'Batman',N'Güneydoğu Anadolu',640),
     (73,N'Şırnak',N'Güneydoğu Anadolu',560),(74,N'Bartın',N'Karadeniz',205),(75,N'Ardahan',N'Doğu Anadolu',95),(76,N'Iğdır',N'Doğu Anadolu',205),
     (77,N'Yalova',N'Marmara',300),(78,N'Karabük',N'Karadeniz',250),(79,N'Kilis',N'Güneydoğu Anadolu',150),(80,N'Osmaniye',N'Akdeniz',560),
     (81,N'Düzce',N'Karadeniz',410);

    CREATE TABLE #Category (CategoryId smallint PRIMARY KEY, Code char(3) COLLATE DATABASE_DEFAULT, Name nvarchar(60) COLLATE DATABASE_DEFAULT,
                            MinPrice float, MaxPrice float, Popularity int, ProductShare int,
                            Noun1 nvarchar(40) COLLATE DATABASE_DEFAULT, Noun2 nvarchar(40) COLLATE DATABASE_DEFAULT);
    INSERT #Category VALUES
     (1,'ELK',N'Elektronik',150,15000,10,10,N'Bluetooth Hoparlör',N'Kablosuz Kulaklık'),
     (2,'BLG',N'Bilgisayar & Tablet',2500,60000,5,6,N'Dizüstü Bilgisayar',N'Tablet'),
     (3,'TEL',N'Telefon & Aksesuar',100,45000,9,8,N'Akıllı Telefon',N'Telefon Kılıfı'),
     (4,'BEY',N'Beyaz Eşya',9000,45000,2,3,N'Buzdolabı',N'Çamaşır Makinesi'),
     (5,'KEA',N'Küçük Ev Aletleri',400,9000,6,6,N'Airfryer',N'Kahve Makinesi'),
     (6,'KAD',N'Kadın Giyim',150,3000,10,12,N'Elbise',N'Triko Kazak'),
     (7,'ERK',N'Erkek Giyim',150,3000,7,9,N'Gömlek',N'Mont'),
     (8,'COC',N'Çocuk Giyim',80,1500,5,6,N'Çocuk Tişört',N'Eşofman Takımı'),
     (9,'AYK',N'Ayakkabı & Çanta',300,6000,7,8,N'Spor Ayakkabı',N'Sırt Çantası'),
     (10,'SAA',N'Saat & Aksesuar',150,12000,3,3,N'Kol Saati',N'Güneş Gözlüğü'),
     (11,'KOZ',N'Kozmetik',60,2000,9,8,N'Nemlendirici Krem',N'Parfüm'),
     (12,'KSB',N'Kişisel Bakım',40,1500,7,5,N'Şampuan',N'Tıraş Makinesi'),
     (13,'EVY',N'Ev & Yaşam',80,8000,7,7,N'Dekoratif Lamba',N'Saklama Kutusu'),
     (14,'MOB',N'Mobilya',1500,40000,2,3,N'Çalışma Masası',N'Koltuk'),
     (15,'MUT',N'Mutfak Gereçleri',60,5000,6,5,N'Tencere Seti',N'Bıçak Seti'),
     (16,'EVT',N'Ev Tekstili',100,4000,5,4,N'Nevresim Takımı',N'Havlu Seti'),
     (17,'ANB',N'Anne & Bebek',60,8000,6,5,N'Bebek Bezi',N'Bebek Arabası'),
     (18,'OYN',N'Oyuncak',80,4000,5,4,N'Yapı Oyuncağı',N'Peluş Oyuncak'),
     (19,'SPO',N'Spor & Outdoor',100,15000,6,5,N'Yoga Matı',N'Kamp Çadırı'),
     (20,'KIT',N'Kitap',40,600,6,6,N'Roman',N'Çocuk Kitabı'),
     (21,'HOB',N'Müzik & Hobi',60,6000,2,2,N'Akustik Gitar',N'Boyama Seti'),
     (22,'KRT',N'Kırtasiye & Ofis',20,2500,4,4,N'Defter Seti',N'Ofis Sandalyesi'),
     (23,'SUP',N'Süpermarket',20,1500,9,6,N'Filtre Kahve',N'Çamaşır Deterjanı'),
     (24,'PET',N'Pet Shop',40,3000,4,3,N'Kedi Maması',N'Köpek Tasması'),
     (25,'OTO',N'Otomotiv',100,12000,3,3,N'Oto Lastik',N'Araç Kamerası'),
     (26,'YAP',N'Yapı Market & Bahçe',50,15000,4,4,N'Akülü Matkap',N'Bahçe Hortumu'),
     (27,'SAG',N'Sağlık & Medikal',50,6000,3,2,N'Tansiyon Aleti',N'Vitamin Takviyesi'),
     (28,'OYK',N'Oyun & Konsol',400,30000,3,2,N'Oyun Konsolu',N'Oyun Kolu'),
     (29,'TKI',N'Takı & Mücevher',200,40000,2,2,N'Gümüş Kolye',N'Altın Bileklik'),
     (30,'FOT',N'Foto & Kamera',800,60000,2,2,N'Fotoğraf Makinesi',N'Objektif');

    CREATE TABLE #Adj (Id int PRIMARY KEY, Word nvarchar(20) COLLATE DATABASE_DEFAULT);
    INSERT #Adj VALUES (1,N'Premium'),(2,N'Klasik'),(3,N'Pro'),(4,N'Eko'),(5,N'Mini'),(6,N'Plus'),(7,N'Ultra'),(8,N'Smart'),(9,N'Comfort'),(10,N'Lux'),(11,N'Basic'),(12,N'Max');

    CREATE TABLE #First (Id int PRIMARY KEY, Name nvarchar(20) COLLATE DATABASE_DEFAULT, Ascii varchar(20) COLLATE DATABASE_DEFAULT);
    INSERT #First VALUES
     (1,N'Ahmet','ahmet'),(2,N'Mehmet','mehmet'),(3,N'Mustafa','mustafa'),(4,N'Ali','ali'),(5,N'Hüseyin','huseyin'),(6,N'Hasan','hasan'),
     (7,N'İbrahim','ibrahim'),(8,N'Murat','murat'),(9,N'Emre','emre'),(10,N'Burak','burak'),(11,N'Can','can'),(12,N'Kerem','kerem'),
     (13,N'Mert','mert'),(14,N'Oğuz','oguz'),(15,N'Serkan','serkan'),(16,N'Volkan','volkan'),(17,N'Onur','onur'),(18,N'Yusuf','yusuf'),
     (19,N'Ömer','omer'),(20,N'Eren','eren'),(21,N'Ayşe','ayse'),(22,N'Fatma','fatma'),(23,N'Emine','emine'),(24,N'Zeynep','zeynep'),
     (25,N'Elif','elif'),(26,N'Merve','merve'),(27,N'Esra','esra'),(28,N'Büşra','busra'),(29,N'Selin','selin'),(30,N'Derya','derya'),
     (31,N'Gizem','gizem'),(32,N'Ece','ece'),(33,N'Deniz','deniz'),(34,N'Seda','seda'),(35,N'Tuğba','tugba'),(36,N'Özge','ozge'),
     (37,N'Pınar','pinar'),(38,N'Burcu','burcu'),(39,N'Ceren','ceren'),(40,N'İrem','irem');

    CREATE TABLE #Last (Id int PRIMARY KEY, Name nvarchar(20) COLLATE DATABASE_DEFAULT, Ascii varchar(20) COLLATE DATABASE_DEFAULT);
    INSERT #Last VALUES
     (1,N'Yılmaz','yilmaz'),(2,N'Kaya','kaya'),(3,N'Demir','demir'),(4,N'Şahin','sahin'),(5,N'Çelik','celik'),(6,N'Yıldız','yildiz'),
     (7,N'Yıldırım','yildirim'),(8,N'Öztürk','ozturk'),(9,N'Aydın','aydin'),(10,N'Özdemir','ozdemir'),(11,N'Arslan','arslan'),(12,N'Doğan','dogan'),
     (13,N'Kılıç','kilic'),(14,N'Aslan','aslan'),(15,N'Çetin','cetin'),(16,N'Kara','kara'),(17,N'Koç','koc'),(18,N'Kurt','kurt'),
     (19,N'Özkan','ozkan'),(20,N'Şimşek','simsek'),(21,N'Polat','polat'),(22,N'Korkmaz','korkmaz'),(23,N'Karaca','karaca'),(24,N'Tekin','tekin'),
     (25,N'Güneş','gunes'),(26,N'Acar','acar'),(27,N'Bulut','bulut'),(28,N'Ünal','unal'),(29,N'Aksoy','aksoy'),(30,N'Kaplan','kaplan'),
     (31,N'Bozkurt','bozkurt'),(32,N'Özer','ozer'),(33,N'Avcı','avci'),(34,N'Uçar','ucar'),(35,N'Sezer','sezer'),(36,N'Taş','tas'),
     (37,N'Ateş','ates'),(38,N'Duman','duman'),(39,N'Erdem','erdem'),(40,N'Toprak','toprak');

    CREATE TABLE #CoWord (Id int PRIMARY KEY, Word nvarchar(20) COLLATE DATABASE_DEFAULT);
    INSERT #CoWord VALUES (1,N'Anadolu'),(2,N'Ege'),(3,N'Marmara'),(4,N'Akdeniz'),(5,N'Karadeniz'),(6,N'Yıldız'),(7,N'Doğa'),(8,N'Atlas'),
     (9,N'Kuzey'),(10,N'Güney'),(11,N'Başkent'),(12,N'Boğaziçi'),(13,N'Toros'),(14,N'Fırat'),(15,N'Dicle'),(16,N'Kapadokya'),
     (17,N'Pamukkale'),(18,N'Ilgaz'),(19,N'Uludağ'),(20,N'Erciyes');
    CREATE TABLE #CoSector (Id int PRIMARY KEY, Word nvarchar(20) COLLATE DATABASE_DEFAULT);
    INSERT #CoSector VALUES (1,N'Lojistik'),(2,N'Teknoloji'),(3,N'Gıda'),(4,N'Tekstil'),(5,N'Yapı'),(6,N'Ticaret'),(7,N'Otomotiv'),(8,N'Medikal'),
     (9,N'Enerji'),(10,N'Mimarlık'),(11,N'Turizm'),(12,N'Tarım'),(13,N'Ambalaj'),(14,N'Elektrik'),(15,N'Danışmanlık');

    CREATE TABLE #Mah (Id int PRIMARY KEY, Name nvarchar(20) COLLATE DATABASE_DEFAULT);
    INSERT #Mah VALUES (1,N'Merkez'),(2,N'Yeni'),(3,N'Cumhuriyet'),(4,N'Fatih'),(5,N'Bahçelievler'),(6,N'Yenişehir'),(7,N'Kültür'),(8,N'Esentepe'),(9,N'Güzelyalı'),(10,N'Atakent');
    CREATE TABLE #Street (Id int PRIMARY KEY, Name nvarchar(20) COLLATE DATABASE_DEFAULT);
    INSERT #Street VALUES (1,N'Atatürk'),(2,N'İstiklal'),(3,N'Gazi'),(4,N'İnönü'),(5,N'Mimar Sinan'),(6,N'Barbaros'),(7,N'Hürriyet'),(8,N'Mevlana'),
     (9,N'Yunus Emre'),(10,N'Lale'),(11,N'Gül'),(12,N'Menekşe'),(13,N'Çınar'),(14,N'Akasya'),(15,N'Papatya'),(16,N'Zambak'),
     (17,N'Orkide'),(18,N'Defne'),(19,N'Ihlamur'),(20,N'Söğüt');
    CREATE TABLE #StreetType (Id int PRIMARY KEY, Name nvarchar(10) COLLATE DATABASE_DEFAULT);
    INSERT #StreetType VALUES (1,N'Cad.'),(2,N'Sok.'),(3,N'Bulvarı');

    DECLARE @nAdj int = 12, @nFirst int = 40, @nLast int = 40, @nCoW int = 20, @nCoS int = 15, @nMah int = 10, @nStreet int = 20, @nStType int = 3;

    /* Şehir ağırlığı = yaklaşık nüfus (bin) × e-ticaret yoğunluğu varsayımı (büyükşehir çarpanı) */
    CREATE TABLE #CityCdf (CumHigh bigint PRIMARY KEY, CityId tinyint);
    INSERT #CityCdf (CumHigh, CityId)
    SELECT SUM(w) OVER (ORDER BY CityId ROWS UNBOUNDED PRECEDING), CityId
    FROM (SELECT CityId, CAST(PopK * CASE CityId WHEN 34 THEN 1.30 WHEN 6 THEN 1.15 WHEN 35 THEN 1.15
                                                 WHEN 16 THEN 1.05 WHEN 41 THEN 1.05 WHEN 7 THEN 1.05 ELSE 1.00 END AS bigint) AS w FROM #City) c;
    DECLARE @CityTotal bigint = (SELECT MAX(CumHigh) FROM #CityCdf);

    CREATE TABLE #CatCdf (CumHigh bigint PRIMARY KEY, CategoryId smallint);
    INSERT #CatCdf SELECT SUM(CAST(ProductShare AS bigint)) OVER (ORDER BY CategoryId ROWS UNBOUNDED PRECEDING), CategoryId FROM #Category;
    DECLARE @CatTotal bigint = (SELECT MAX(CumHigh) FROM #CatCdf);

    /* =========================== 3. Referans veri (yalnız FRESH) =========================== */
    IF @Mode = 'FRESH'
    BEGIN
        BEGIN TRANSACTION;

        INSERT dbo.Cities (CityId, Name, Region) SELECT CityId, Name, Region FROM #City;
        INSERT dbo.Categories (CategoryId, Code, Name) SELECT CategoryId, Code, Name FROM #Category;

        WITH g AS
        (
            SELECT gs.value AS ProductId, cp.CategoryId, u.u1, u.u2, u.u3
            FROM GENERATE_SERIES(1, @ProductCount) gs
            CROSS APPLY (SELECT HASHBYTES('SHA2_256', CONCAT(@Seed, N'|prod|', gs.value)) AS h) hx
            CROSS APPLY (SELECT CAST(SUBSTRING(hx.h, 1, 4) AS bigint) AS u0, CAST(SUBSTRING(hx.h, 5, 4) AS bigint) AS u1,
                                CAST(SUBSTRING(hx.h, 9, 4) AS bigint) AS u2, CAST(SUBSTRING(hx.h, 13, 4) AS bigint) AS u3) u
            CROSS APPLY (SELECT TOP (1) k.CategoryId FROM #CatCdf k WHERE k.CumHigh > (u.u0 * @CatTotal) / @P32 ORDER BY k.CumHigh) cp
        ), s AS
        (
            SELECT g.*, ROW_NUMBER() OVER (PARTITION BY g.CategoryId ORDER BY g.ProductId) AS Seq FROM g
        )
        INSERT dbo.Products (ProductId, Sku, Name, CategoryId, ListPrice)
        SELECT s.ProductId,
               CONCAT('SKU-', c.Code, '-', RIGHT(CONCAT('0000', s.Seq), 4)),
               CONCAT(a.Word, N' ', CASE WHEN s.u2 % 2 = 0 THEN c.Noun1 ELSE c.Noun2 END, N' ', RIGHT(CONCAT('0000', s.Seq), 4)),
               s.CategoryId,
               CAST(GREATEST(1.0, ROUND(c.MinPrice * POWER(c.MaxPrice / c.MinPrice, s.u1 / 4294967296.0), 0) - 0.10) AS decimal(18,2))
        FROM s
        JOIN #Category c ON c.CategoryId = s.CategoryId
        JOIN #Adj a ON a.Id = s.u3 % @nAdj + 1
        ORDER BY s.ProductId;

        IF EXISTS (SELECT 1 FROM dbo.Products GROUP BY CategoryId HAVING COUNT(*) > 9999)
            THROW 50112, N'Bir kategoride 9999''dan fazla ürün oluştu (SKU biçimi).', 1;

        INSERT dbo.Customers (CustomerId, CustomerNo, Name, Email, Segment, CityId, AddressLine)
        SELECT gs.value,
               CONCAT('CUST-', RIGHT(CONCAT('000000', gs.value), 6)),
               CASE WHEN seg.Segment = 1 THEN CONCAT(f.Name, N' ', l.Name)
                    ELSE CONCAT(cw.Word, N' ', cs.Word, N' ', CASE WHEN u.u7 % 2 = 0 THEN N'A.Ş.' ELSE N'Ltd. Şti.' END) END,
               CASE WHEN seg.Segment = 1 THEN CONCAT(f.Ascii, '.', l.Ascii, '.', gs.value, '@example.com')
                    ELSE CONCAT('kurumsal.', gs.value, '@example.org') END,
               seg.Segment,
               cp.CityId,
               CONCAT(m.Name, N' Mah. ', st.Name, N' ', stt.Name, N' No:', 1 + u.u5 % 180, N' D:', 1 + u.u6 % 40)
        FROM GENERATE_SERIES(1, @CustomerCount) gs
        CROSS APPLY (SELECT HASHBYTES('SHA2_256', CONCAT(@Seed, N'|cust|', gs.value)) AS h) hx
        CROSS APPLY (SELECT CAST(SUBSTRING(hx.h, 1, 4) AS bigint) AS u0, CAST(SUBSTRING(hx.h, 5, 4) AS bigint) AS u1,
                            CAST(SUBSTRING(hx.h, 9, 4) AS bigint) AS u2, CAST(SUBSTRING(hx.h, 13, 4) AS bigint) AS u3,
                            CAST(SUBSTRING(hx.h, 17, 4) AS bigint) AS u4, CAST(SUBSTRING(hx.h, 21, 4) AS bigint) AS u5,
                            CAST(SUBSTRING(hx.h, 25, 4) AS bigint) AS u6, CAST(SUBSTRING(hx.h, 29, 4) AS bigint) AS u7) u
        CROSS APPLY (SELECT CAST(CASE WHEN u.u0 < 0.06 * @P32 THEN 2 ELSE 1 END AS tinyint) AS Segment) seg
        CROSS APPLY (SELECT TOP (1) k.CityId FROM #CityCdf k WHERE k.CumHigh > (u.u1 * @CityTotal) / @P32 ORDER BY k.CumHigh) cp
        JOIN #First f      ON f.Id   = u.u2 % @nFirst + 1
        JOIN #Last l       ON l.Id   = u.u3 % @nLast + 1
        JOIN #CoWord cw    ON cw.Id  = u.u2 % @nCoW + 1
        JOIN #CoSector cs  ON cs.Id  = u.u3 % @nCoS + 1
        JOIN #Mah m        ON m.Id   = u.u4 % @nMah + 1
        JOIN #Street st    ON st.Id  = (u.u4 / 16) % @nStreet + 1
        JOIN #StreetType stt ON stt.Id = (u.u5 / 256) % @nStType + 1
        ORDER BY gs.value;

        COMMIT TRANSACTION;
        SET @Msg = CONCAT(N'Referans veri yazıldı: 81 il, 30 kategori, ', @ProductCount, N' ürün, ', @CustomerCount, N' müşteri · ', DATEDIFF(second, @T0, SYSDATETIME()), N' sn');
        RAISERROR(@Msg, 0, 1) WITH NOWAIT;
    END

    /* =========================== 4. Dağılım tabloları (deterministik, her çalıştırmada yeniden kurulur) =========================== */
    /* 4.1 Ürün popülerliği: kategori popülerliği × kategori içi Zipf (sıra^-0.9) */
    CREATE TABLE #ProductCdf (CumHigh bigint PRIMARY KEY, ProductId int);
    INSERT #ProductCdf (CumHigh, ProductId)
    SELECT SUM(w) OVER (ORDER BY ProductId ROWS UNBOUNDED PRECEDING), ProductId
    FROM (
        SELECT p.ProductId,
               CAST(c.Popularity * 10000.0 / POWER(CAST(ROW_NUMBER() OVER (PARTITION BY p.CategoryId ORDER BY CAST(SUBSTRING(HASHBYTES('SHA2_256', CONCAT(@Seed, N'|pw|', p.ProductId)), 1, 4) AS bigint), p.ProductId) AS float), 0.9) AS bigint) + 1 AS w
        FROM dbo.Products p JOIN #Category c ON c.CategoryId = p.CategoryId
    ) x;
    DECLARE @ProdTotal bigint = (SELECT MAX(CumHigh) FROM #ProductCdf);

    /* 4.2 Müşteri tipi → sipariş adedi (ham), sonra tam OrderCount'a ölçeklenir */
    CREATE TABLE #CustRaw (CustomerId int PRIMARY KEY, Raw int);
    INSERT #CustRaw (CustomerId, Raw)
    SELECT c.CustomerId,
           CASE WHEN c.Segment = 2 THEN 20 + u.u1 % 61                                  -- kurumsal: 20–80
                WHEN u.u0 < 0.06 * @P32 THEN 0                                          -- hiç sipariş vermeyen
                WHEN u.u0 < 0.36 * @P32 THEN 1                                          -- tek seferlik
                WHEN u.u0 < 0.70 * @P32 THEN 2 + u.u1 % 5                               -- ara sıra: 2–6
                WHEN u.u0 < 0.92 * @P32 THEN 7 + u.u1 % 44                              -- düzenli: 7–50
                ELSE 41 + u.u1 % 120 END                                                -- yüksek harcayan: 41–160
    FROM dbo.Customers c
    CROSS APPLY (SELECT HASHBYTES('SHA2_256', CONCAT(@Seed, N'|alloc|', c.CustomerId)) AS h) hx
    CROSS APPLY (SELECT CAST(SUBSTRING(hx.h, 1, 4) AS bigint) AS u0, CAST(SUBSTRING(hx.h, 5, 4) AS bigint) AS u1) u;
    DECLARE @TotalRaw bigint = (SELECT SUM(CAST(Raw AS bigint)) FROM #CustRaw);
    IF @TotalRaw = 0 THROW 50113, N'Hiçbir müşteriye sipariş düşmedi.', 1;

    CREATE TABLE #CustAlloc (CumHigh bigint PRIMARY KEY, CustomerId int);
    INSERT #CustAlloc (CumHigh, CustomerId)
    SELECT CumHigh, CustomerId
    FROM (
        SELECT CustomerId, CumHigh, CumHigh - LAG(CumHigh, 1, 0) OVER (ORDER BY CustomerId) AS Len
        FROM (SELECT CustomerId, SUM(CAST(Raw AS bigint)) OVER (ORDER BY CustomerId ROWS UNBOUNDED PRECEDING) * @OrderCount / @TotalRaw AS CumHigh FROM #CustRaw) a
    ) b
    WHERE Len > 0;

    /* 4.3 Taşınan müşteriler: pivot öncesi siparişler eski adrese gider (geçmiş adres korunur) */
    CREATE TABLE #CustExtra (CustomerId int PRIMARY KEY, Moved bit, PivotTs datetime2(0), OldCityId tinyint, OldAddress nvarchar(200) COLLATE DATABASE_DEFAULT);
    INSERT #CustExtra
    SELECT c.CustomerId,
           CASE WHEN u.u0 < 0.08 * @P32 THEN 1 ELSE 0 END,
           DATEADD(day, CASE WHEN @Days > 120 THEN 60 + u.u1 % (@Days - 120) ELSE @Days / 2 END, @StartTs),
           cp.CityId,
           CONCAT(m.Name, N' Mah. ', st.Name, N' ', stt.Name, N' No:', 1 + u.u4 % 180, N' D:', 1 + u.u5 % 40)
    FROM dbo.Customers c
    CROSS APPLY (SELECT HASHBYTES('SHA2_256', CONCAT(@Seed, N'|move|', c.CustomerId)) AS h) hx
    CROSS APPLY (SELECT CAST(SUBSTRING(hx.h, 1, 4) AS bigint) AS u0, CAST(SUBSTRING(hx.h, 5, 4) AS bigint) AS u1,
                        CAST(SUBSTRING(hx.h, 9, 4) AS bigint) AS u2, CAST(SUBSTRING(hx.h, 13, 4) AS bigint) AS u3,
                        CAST(SUBSTRING(hx.h, 17, 4) AS bigint) AS u4, CAST(SUBSTRING(hx.h, 21, 4) AS bigint) AS u5) u
    CROSS APPLY (SELECT TOP (1) k.CityId FROM #CityCdf k WHERE k.CumHigh > (u.u2 * @CityTotal) / @P32 ORDER BY k.CumHigh) cp
    JOIN #Mah m ON m.Id = u.u3 % @nMah + 1
    JOIN #Street st ON st.Id = (u.u3 / 16) % @nStreet + 1
    JOIN #StreetType stt ON stt.Id = (u.u4 / 256) % @nStType + 1;

    /* 4.4 Gün ağırlıkları: büyüme trendi × ay × haftanın günü × özel gün */
    CREATE TABLE #Day (DayDate date PRIMARY KEY, IsCampaign bit, W bigint);
    INSERT #Day (DayDate, IsCampaign, W)
    SELECT d.DayDate, f.IsCampaign,
           CAST(1000.0 * (1.0 + 0.20 * d.Idx / @Days) * f.MonthF * f.DowF * f.SpecialF AS bigint)
    FROM (SELECT gs.value AS Idx, DATEADD(day, gs.value, CAST(@StartTs AS date)) AS DayDate FROM GENERATE_SERIES(0, @Days - 1) gs) d
    CROSS APPLY (SELECT MONTH(d.DayDate) AS M, DAY(d.DayDate) AS Dm, DATEDIFF(day, '19000101', d.DayDate) % 7 AS Dow,  -- 0 = Pazartesi
                        DATEADD(day, -3, d.DayDate) AS Dm3) k
    CROSS APPLY (SELECT CASE WHEN k.M = 11 AND k.Dow = 4 AND k.Dm >= 24 THEN 1 ELSE 0 END AS IsBF,
                        CASE WHEN MONTH(k.Dm3) = 11 AND DATEDIFF(day, '19000101', k.Dm3) % 7 = 4 AND DAY(k.Dm3) >= 24 THEN 1 ELSE 0 END AS IsCM,
                        CASE WHEN k.Dow IN (5, 6) AND MONTH(DATEADD(day, -(k.Dow - 4), d.DayDate)) = 11 AND DAY(DATEADD(day, -(k.Dow - 4), d.DayDate)) >= 24 THEN 1 ELSE 0 END AS IsBFWeekend) s
    CROSS APPLY (SELECT
        CASE k.M WHEN 1 THEN 0.90 WHEN 2 THEN 0.85 WHEN 3 THEN 0.95 WHEN 4 THEN 0.95 WHEN 5 THEN 1.05 WHEN 6 THEN 0.95
                 WHEN 7 THEN 0.90 WHEN 8 THEN 0.90 WHEN 9 THEN 1.00 WHEN 10 THEN 1.05 WHEN 11 THEN 1.60 ELSE 1.35 END AS MonthF,
        CASE k.Dow WHEN 0 THEN 1.05 WHEN 4 THEN 0.95 WHEN 5 THEN 0.90 WHEN 6 THEN 1.10 ELSE 1.00 END AS DowF,
        CASE WHEN s.IsBF = 1 THEN 3.00 WHEN s.IsCM = 1 THEN 2.00 WHEN s.IsBFWeekend = 1 THEN 1.80
             WHEN k.M = 11 AND k.Dm = 11 THEN 2.50 WHEN k.M = 12 AND k.Dm >= 20 THEN 1.20
             WHEN k.M = 2 AND k.Dm BETWEEN 7 AND 14 THEN 1.15 WHEN k.M = 5 AND k.Dm <= 12 THEN 1.20 ELSE 1.00 END AS SpecialF,
        CAST(CASE WHEN k.M = 11 OR s.IsCM = 1 OR (k.M = 12 AND k.Dm >= 20) OR (k.M = 2 AND k.Dm BETWEEN 7 AND 14) OR (k.M = 5 AND k.Dm <= 12)
                  THEN 1 ELSE 0 END AS bit) AS IsCampaign) f;

    CREATE TABLE #DayCdf (CumHigh bigint PRIMARY KEY, DayDate date);
    INSERT #DayCdf SELECT SUM(W) OVER (ORDER BY DayDate ROWS UNBOUNDED PRECEDING), DayDate FROM #Day;
    DECLARE @DayTotal bigint = (SELECT MAX(CumHigh) FROM #DayCdf);

    /* 4.5 Saat ağırlıkları (öğle ve akşam yoğunluğu) */
    CREATE TABLE #HourCdf (CumHigh bigint PRIMARY KEY, Hr int);
    INSERT #HourCdf SELECT SUM(w) OVER (ORDER BY h ROWS UNBOUNDED PRECEDING), h
    FROM (VALUES (0,30),(1,18),(2,10),(3,6),(4,5),(5,6),(6,12),(7,25),(8,40),(9,55),(10,70),(11,75),
                 (12,80),(13,78),(14,72),(15,70),(16,68),(17,66),(18,70),(19,82),(20,95),(21,100),(22,85),(23,55)) v(h, w);
    DECLARE @HourTotal bigint = (SELECT MAX(CumHigh) FROM #HourCdf);

    /* Taşma koruması: (u < 2^32) × Total < 2^63  ⇔  Total < 2^31 */
    IF @CityTotal >= 2147483648 OR @CatTotal >= 2147483648 OR @ProdTotal >= 2147483648 OR @DayTotal >= 2147483648 OR @HourTotal >= 2147483648
        THROW 50114, N'Ağırlık toplamı 2^31 sınırını aşıyor (bigint taşma riski).', 1;

    /* =========================== 5. Sipariş planı: slot → müşteri + zaman; OrderId kronolojik =========================== */
    CREATE TABLE #Slots (Slot int PRIMARY KEY, CustomerId int NOT NULL, OrderTs datetime2(0) NOT NULL);
    INSERT #Slots (Slot, CustomerId, OrderTs)
    SELECT gs.value, ca.CustomerId,
           DATEADD(second, u.u3 % 60, DATEADD(minute, u.u2 % 60, DATEADD(hour, hh.Hr, CAST(dd.DayDate AS datetime2(0)))))
    FROM GENERATE_SERIES(1, @OrderCount) gs
    CROSS APPLY (SELECT HASHBYTES('SHA2_256', CONCAT(@Seed, N'|slot|', gs.value)) AS h) hx
    CROSS APPLY (SELECT CAST(SUBSTRING(hx.h, 1, 4) AS bigint) AS u0, CAST(SUBSTRING(hx.h, 5, 4) AS bigint) AS u1,
                        CAST(SUBSTRING(hx.h, 9, 4) AS bigint) AS u2, CAST(SUBSTRING(hx.h, 13, 4) AS bigint) AS u3) u
    CROSS APPLY (SELECT TOP (1) a.CustomerId FROM #CustAlloc a WHERE a.CumHigh > gs.value - 1 ORDER BY a.CumHigh) ca
    CROSS APPLY (SELECT TOP (1) d.DayDate FROM #DayCdf d WHERE d.CumHigh > (u.u0 * @DayTotal) / @P32 ORDER BY d.CumHigh) dd
    CROSS APPLY (SELECT TOP (1) r.Hr FROM #HourCdf r WHERE r.CumHigh > (u.u1 * @HourTotal) / @P32 ORDER BY r.CumHigh) hh;

    CREATE TABLE #Plan (OrderId int PRIMARY KEY, CustomerId int NOT NULL, OrderTs datetime2(0) NOT NULL);
    INSERT #Plan (OrderId, CustomerId, OrderTs)
    SELECT CAST(ROW_NUMBER() OVER (ORDER BY OrderTs, Slot) AS int), CustomerId, OrderTs FROM #Slots;
    DROP TABLE #Slots;

    SET @Msg = CONCAT(N'Plan hazır: ', @OrderCount, N' sipariş, başlangıç OrderId ', @NextId, N' · ', DATEDIFF(second, @T0, SYSDATETIME()), N' sn');
    RAISERROR(@Msg, 0, 1) WITH NOWAIT;

    /* =========================== 6. Partiler: sipariş + kalem + ödeme tek transaction =========================== */
    DECLARE @EndId int, @BatchNo int = 0;

    WHILE @NextId <= @OrderCount AND (@StopAfter = 0 OR @BatchNo < @StopAfter)
    BEGIN
        SET @EndId = CASE WHEN @NextId + @BatchSize - 1 > @OrderCount THEN @OrderCount ELSE @NextId + @BatchSize - 1 END;

        DROP TABLE IF EXISTS #BO, #BL, #BS;

        /* 6.1 Sipariş başlıkları */
        SELECT p.OrderId,
               CAST(CONCAT('ZN-', YEAR(p.OrderTs), '-', RIGHT(CONCAT('0000000', p.OrderId), 7)) AS varchar(15)) AS OrderNo,
               p.CustomerId, c.Segment, p.OrderTs,
               CAST(CASE WHEN x.Moved = 1 AND p.OrderTs < x.PivotTs THEN x.OldCityId
                         WHEN u.u7 < 0.05 * @P32 THEN gc.CityId ELSE c.CityId END AS tinyint) AS ShipCityId,
               CAST(CASE WHEN x.Moved = 1 AND p.OrderTs < x.PivotTs THEN x.OldAddress
                         WHEN u.u7 < 0.05 * @P32 THEN CONCAT(m.Name, N' Mah. ', st.Name, N' ', stt.Name, N' No:', 1 + v.v2 % 180, N' D:', 1 + v.v3 % 40)
                         ELSE c.AddressLine END AS nvarchar(200)) AS ShipAddressLine,
               CASE WHEN c.Segment = 1 THEN
                        CASE WHEN u.u0 < 0.58 * @P32 THEN 1 WHEN u.u0 < 0.83 * @P32 THEN 2 WHEN u.u0 < 0.93 * @P32 THEN 3
                             WHEN u.u0 < 0.97 * @P32 THEN 4 WHEN u.u0 < 0.99 * @P32 THEN 5 ELSE 6 END
                    ELSE
                        CASE WHEN u.u0 < 0.35 * @P32 THEN 1 WHEN u.u0 < 0.65 * @P32 THEN 2 WHEN u.u0 < 0.80 * @P32 THEN 3
                             WHEN u.u0 < 0.90 * @P32 THEN 4 WHEN u.u0 < 0.96 * @P32 THEN 5 ELSE 6 END END AS LineCount,
               CAST(CASE WHEN c.Segment = 1 AND u.u1 < CASE WHEN d.IsCampaign = 1 THEN 0.40 ELSE 0.12 END * @P32 THEN 1
                         WHEN c.Segment = 2 AND u.u1 < 0.05 * @P32 THEN 1 ELSE 0 END AS bit) AS HasDiscount,
               5 + CAST(u.u2 % 21 AS int) AS DiscountPct,
               CAST(CASE WHEN c.Segment = 1 THEN
                             CASE WHEN u.u3 < 0.60 * @P32 THEN 1 WHEN u.u3 < 0.74 * @P32 THEN 2 WHEN u.u3 < 0.79 * @P32 THEN 3
                                  WHEN u.u3 < 0.89 * @P32 THEN 4 ELSE 5 END
                         ELSE CASE WHEN u.u3 < 0.55 * @P32 THEN 1 WHEN u.u3 < 0.65 * @P32 THEN 2 ELSE 3 END END AS tinyint) AS Method,
               DATEADD(minute, 120 + CAST(u.u4 % 3480 AS int), p.OrderTs) AS ShipTs,
               CAST(NULL AS datetime2(0)) AS DelivTs,
               CAST(NULL AS datetime2(0)) AS RetRefundTs,
               LEAST(DATEADD(minute, 30 + CAST(v.v5 % 1410 AS int), p.OrderTs), @LastTs) AS CancelRefundTs,
               CAST(u.u5 % 3 AS int) AS TransitExtra,
               CAST(v.v4 % 600 AS int) AS TransitMinutes,
               CAST(v.v5 % 12 AS int) AS ReturnDelay,
               CAST(v.v6 % 360 AS int) AS PaidOffsetMin,
               u.u6 AS Fate,
               POWER(CAST(1.025 AS float), -DATEDIFF(month, p.OrderTs, @AnchorTs)) AS Deflator
        INTO #BO
        FROM #Plan p
        JOIN dbo.Customers c ON c.CustomerId = p.CustomerId
        JOIN #CustExtra x    ON x.CustomerId = p.CustomerId
        JOIN #Day d          ON d.DayDate = CAST(p.OrderTs AS date)
        CROSS APPLY (SELECT HASHBYTES('SHA2_256', CONCAT(@Seed, N'|ord|', p.OrderId)) AS h, HASHBYTES('SHA2_256', CONCAT(@Seed, N'|ord2|', p.OrderId)) AS h2) hx
        CROSS APPLY (SELECT CAST(SUBSTRING(hx.h, 1, 4) AS bigint) AS u0, CAST(SUBSTRING(hx.h, 5, 4) AS bigint) AS u1,
                            CAST(SUBSTRING(hx.h, 9, 4) AS bigint) AS u2, CAST(SUBSTRING(hx.h, 13, 4) AS bigint) AS u3,
                            CAST(SUBSTRING(hx.h, 17, 4) AS bigint) AS u4, CAST(SUBSTRING(hx.h, 21, 4) AS bigint) AS u5,
                            CAST(SUBSTRING(hx.h, 25, 4) AS bigint) AS u6, CAST(SUBSTRING(hx.h, 29, 4) AS bigint) AS u7) u
        CROSS APPLY (SELECT CAST(SUBSTRING(hx.h2, 1, 4) AS bigint) AS v0, CAST(SUBSTRING(hx.h2, 5, 4) AS bigint) AS v1,
                            CAST(SUBSTRING(hx.h2, 9, 4) AS bigint) AS v2, CAST(SUBSTRING(hx.h2, 13, 4) AS bigint) AS v3,
                            CAST(SUBSTRING(hx.h2, 17, 4) AS bigint) AS v4, CAST(SUBSTRING(hx.h2, 21, 4) AS bigint) AS v5,
                            CAST(SUBSTRING(hx.h2, 25, 4) AS bigint) AS v6) v
        CROSS APPLY (SELECT TOP (1) k.CityId FROM #CityCdf k WHERE k.CumHigh > (v.v0 * @CityTotal) / @P32 ORDER BY k.CumHigh) gc
        JOIN #Mah m ON m.Id = v.v1 % @nMah + 1
        JOIN #Street st ON st.Id = (v.v1 / 16) % @nStreet + 1
        JOIN #StreetType stt ON stt.Id = (v.v2 / 256) % @nStType + 1
        WHERE p.OrderId BETWEEN @NextId AND @EndId;

        /* Teslimat süresi teslimat iline bağlı (Doğu/Güneydoğu +1 gün); iade = teslimden 3–14 gün sonra */
        UPDATE b
        SET DelivTs = DATEADD(minute, b.TransitMinutes, DATEADD(day, 1 + b.TransitExtra + CASE WHEN ci.Region IN (N'Doğu Anadolu', N'Güneydoğu Anadolu') THEN 1 ELSE 0 END, b.ShipTs))
        FROM #BO b JOIN #City ci ON ci.CityId = b.ShipCityId;
        UPDATE #BO SET RetRefundTs = DATEADD(day, 3 + ReturnDelay, DelivTs);

        /* 6.2 Kalemler: popülerliğe göre ürün; satış fiyatı = liste fiyatı × enflasyon geri iskontosu × ±%5 */
        SELECT b.OrderId,
               CAST(ln.value AS tinyint) AS LineNumber,
               pp.ProductId,
               CAST(CASE WHEN b.Segment = 1 THEN
                             CASE WHEN w.w1 < 0.82 * @P32 THEN 1 WHEN w.w1 < 0.94 * @P32 THEN 2 WHEN w.w1 < 0.98 * @P32 THEN 3 ELSE 4 + w.w3 % 3 END
                         ELSE 1 + w.w1 % 20 END AS smallint) AS Quantity,
               CAST(ROUND(pr.ListPrice * b.Deflator * (0.95 + (w.w2 % 1001) / 10000.0), 2) AS decimal(18,2)) AS UnitPrice
        INTO #BL
        FROM #BO b
        CROSS APPLY GENERATE_SERIES(1, b.LineCount) ln
        CROSS APPLY (SELECT HASHBYTES('SHA2_256', CONCAT(@Seed, N'|line|', b.OrderId, N'|', ln.value)) AS h) hx
        CROSS APPLY (SELECT CAST(SUBSTRING(hx.h, 1, 4) AS bigint) AS w0, CAST(SUBSTRING(hx.h, 5, 4) AS bigint) AS w1,
                            CAST(SUBSTRING(hx.h, 9, 4) AS bigint) AS w2, CAST(SUBSTRING(hx.h, 13, 4) AS bigint) AS w3) w
        CROSS APPLY (SELECT TOP (1) k.ProductId FROM #ProductCdf k WHERE k.CumHigh > (w.w0 * @ProdTotal) / @P32 ORDER BY k.CumHigh) pp
        JOIN dbo.Products pr ON pr.ProductId = pp.ProductId;

        SELECT OrderId, SUM(CAST(Quantity * UnitPrice AS decimal(18,2))) AS Subtotal INTO #BS FROM #BL GROUP BY OrderId;

        BEGIN TRANSACTION;

        INSERT dbo.Orders (OrderId, OrderNo, CustomerId, OrderDate, Status, ShipCityId, ShipAddressLine,
                           Subtotal, DiscountAmount, ShippingFee, ShippedAt, DeliveredAt)
        SELECT b.OrderId, b.OrderNo, b.CustomerId, b.OrderTs, st.Status, b.ShipCityId, b.ShipAddressLine,
               t.Subtotal, dc.Discount, sf.Shipping,
               CASE WHEN st.Status IN (2, 3, 5) THEN b.ShipTs END,
               CASE WHEN st.Status IN (3, 5) THEN b.DelivTs END
        FROM #BO b
        JOIN #BS t ON t.OrderId = b.OrderId
        CROSS APPLY (SELECT CAST(CASE WHEN b.HasDiscount = 1 THEN ROUND(t.Subtotal * b.DiscountPct / 100.0, 2) ELSE 0 END AS decimal(18,2)) AS Discount) dc
        CROSS APPLY (SELECT CAST(CASE WHEN b.Segment = 2 THEN 0
                                      WHEN t.Subtotal - dc.Discount >= ROUND(500 * b.Deflator, 0) THEN 0
                                      ELSE ROUND(50 * b.Deflator, 0) - 0.01 END AS decimal(18,2)) AS Shipping) sf
        CROSS APPLY (SELECT CAST(CASE WHEN b.Fate < 0.045 * @P32 THEN 4                      -- iptal (kargodan önce)
                                      WHEN b.ShipTs >= @AnchorTs THEN 1                       -- henüz kargolanmadı
                                      WHEN b.DelivTs >= @AnchorTs THEN 2                      -- yolda
                                      WHEN b.Fate < 0.11 * @P32 AND b.RetRefundTs < @AnchorTs THEN 5   -- iade
                                      ELSE 3 END AS tinyint) AS Status) st
        ORDER BY b.OrderId;

        INSERT dbo.OrderDetails (OrderId, LineNumber, ProductId, Quantity, UnitPrice)
        SELECT OrderId, LineNumber, ProductId, Quantity, UnitPrice FROM #BL ORDER BY OrderId, LineNumber;

        INSERT dbo.Payments (PaymentId, OrderId, Method, Status, Amount, PaidAt, RefundedAt)
        SELECT o.OrderId, o.OrderId, b.Method, ps.PStatus, o.TotalAmount,
               CASE WHEN ps.PStatus IN (2, 3) THEN CASE WHEN b.Method = 4 THEN o.DeliveredAt
                                                        WHEN b.Method = 3 THEN LEAST(DATEADD(minute, b.PaidOffsetMin, b.OrderTs), @LastTs)
                                                        ELSE b.OrderTs END END,
               CASE WHEN ps.PStatus = 3 THEN CASE WHEN o.Status = 5 THEN b.RetRefundTs ELSE b.CancelRefundTs END END
        FROM dbo.Orders o
        JOIN #BO b ON b.OrderId = o.OrderId
        CROSS APPLY (SELECT CAST(CASE o.Status
                                      WHEN 1 THEN CASE WHEN b.Method = 4 THEN 1 ELSE 2 END
                                      WHEN 2 THEN CASE WHEN b.Method = 4 THEN 1 ELSE 2 END
                                      WHEN 3 THEN 2
                                      WHEN 5 THEN 3
                                      WHEN 4 THEN CASE WHEN b.Method IN (3, 4) THEN 4 ELSE 3 END END AS tinyint) AS PStatus) ps
        WHERE o.OrderId BETWEEN @NextId AND @EndId
        ORDER BY o.OrderId;

        COMMIT TRANSACTION;

        SET @BatchNo += 1;
        SET @Msg = CONCAT(N'Parti ', @BatchNo, N': OrderId ', @NextId, N'–', @EndId, N' yazıldı · ', DATEDIFF(second, @T0, SYSDATETIME()), N' sn');
        RAISERROR(@Msg, 0, 1) WITH NOWAIT;
        SET @NextId = @EndId + 1;
    END

    /* =========================== 7. Kayıt =========================== */
    UPDATE dbo.SeedRuns
    SET Status            = CASE WHEN @NextId > @OrderCount THEN 'Completed' ELSE 'Failed' END,
        CompletedAt       = SYSUTCDATETIME(),
        CustomersCount    = (SELECT COUNT(*) FROM dbo.Customers),
        ProductsCount     = (SELECT COUNT(*) FROM dbo.Products),
        OrdersCount       = (SELECT COUNT(*) FROM dbo.Orders),
        OrderDetailsCount = (SELECT COUNT(*) FROM dbo.OrderDetails),
        PaymentsCount     = (SELECT COUNT(*) FROM dbo.Payments),
        Notes             = CONCAT(Notes, CASE WHEN @NextId > @OrderCount THEN N'' ELSE CONCAT(N' | durduruldu (StopAfterBatches=', @StopAfter, N'), sonraki OrderId ', @NextId) END,
                                   N' | süre ', DATEDIFF(second, @T0, SYSDATETIME()), N' sn')
    WHERE SeedRunId = @RunId;

    SET @Msg = CONCAT(N'Bitti: ', CASE WHEN @NextId > @OrderCount THEN N'Completed' ELSE N'Durduruldu' END, N' · toplam ', DATEDIFF(second, @T0, SYSDATETIME()), N' sn');
    RAISERROR(@Msg, 0, 1) WITH NOWAIT;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    IF @RunId IS NOT NULL AND EXISTS (SELECT 1 FROM dbo.SeedRuns WHERE SeedRunId = @RunId)
        UPDATE dbo.SeedRuns
        SET Status = 'Failed', CompletedAt = SYSUTCDATETIME(),
            Notes = LEFT(CONCAT(Notes, N' | HATA ', ERROR_NUMBER(), N': ', ERROR_MESSAGE()), 400)
        WHERE SeedRunId = @RunId;
    THROW;
END CATCH
GO
