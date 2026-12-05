/* =====================================================================
   Zonurix Analytics (teknik ad: ZoeNur Analytics) — 10_order_explorer_procedures.sql
   F8 · Order Explorer (sürüm 1 · 04.12.2026). Mevcut prosedürlere (usp_SearchOrders dahil) DOKUNMAZ.

   Çalıştırma (05, 08 ve 09'dan SONRA; rol 08'de oluşur):
     sqlcmd -S "MEHMET\SQLEXPRESS" -E -I -C -b -f 65001 -d ZoeNurAnalyticsDb -v SelfTest=0 -i database\10_order_explorer_procedures.sql
     SelfTest=1 → geçici WITHOUT LOGIN kullanıcıyla yetki öz-testi (login OLUŞTURULMAZ; kullanıcı sonunda silinir).

   Nesneler (kararlar docs/decisions.md D105–D116):
     ufn_FilterOrders           satır içi tablo fonksiyonu: Order Explorer filtresinin TEK tanımı (sayfa, özet, CSV aynı filtreyi kullanır)
     usp_ExploreOrders          filtre + beyaz listeli sıralama + OFFSET/FETCH sayfası (isteğe bağlı bütün filtreler)
     usp_ExploreOrdersSummary   aynı filtrenin toplamları: kayıt sayısı, tutar toplamı, durum adetleri (sayfa sayısı ve R11 için)
     usp_ExportOrders           aynı filtre + aynı sıralama, en fazla @MaxRows (≤ 10.000) satır — CSV kaynağı (S5)
     usp_GetOrderDetail         tek siparişin başlığı (müşteri, adres, ödeme, tarihler) + kalemleri (iki sonuç kümesi)

   Kurallar (docs/security.md S1–S3, S5, S7–S8 · docs/decisions.md R1, R11):
   - Yalnız parametre; dinamik SQL YOK. Tablo/veri DEĞİŞMEZ; indeks EKLENMEZ.
   - Sıralama kolonu ve yönü BEYAZ LİSTEDEN sayı kodu (@SortBy 1–4, @SortDesc 0/1); kullanıcı metni ORDER BY'a girmez.
     Eşit değerde ikinci anahtar OrderId (aynı yönde) → sıralama deterministik.
   - Arama metni LIKE kalıbına KAÇIŞLANARAK girer (%, _, [ ve \ harf olarak aranır; ESCAPE '\').
     Sipariş/müşteri numarası araması yalnız [A-Z0-9-] karakterleri kabul eder (önek araması, benzersiz indeks).
   - İsteğe bağlı filtreler ("catch-all") OPTION (RECOMPILE) ile derlenir: her çağrı yalnız VERİLEN filtrelerin planını alır
     (parametre gömme). Parameter sniffing (TD15) bu prosedürlerde oluşamaz; derleme maliyeti ölçüldü (docs/performance.md §14).
   - Tarih penceresi → anahtar aralığı (D107): sorgudan önce tarih aralığındaki en küçük/büyük OrderId columnstore'dan okunur ve
     filtreye EK koşul olarak verilir. Sonuç DEĞİŞMEZ (tarih koşulu yine uygulanır; aralık, tarih koşulunu sağlayan satırların
     kendi uçlarıdır) — yalnız kümelenmiş indekste okunacak bölge daralır. Pencere boşsa aralık çelişkili (1 > 0) → okuma yok.
   - Tarih sıralaması (D108): fiziksel anahtar OrderId. Veride OrderDate, OrderId ile AZALMAYAN (ölçüldü: 0 ters sıra) → sıra
     (OrderDate, OrderId) ile BİREBİR aynı; ama kümelenmiş indeks TOP ile okunur, pencerenin tamamı sıralanmaz. YALNIZ MEVCUT SENTETİK VERİDE
     geçerli (kısıtla zorlanmaz). Değişmez her çalıştırmada, HİÇBİR NESNEYE DOKUNMADAN ÖNCE denetlenir (bozuksa 50713 ile durur,
     mevcut nesneler korunur; F8.2-A) ve entegrasyon testiyle korunur. Veri yeniden üretilir ya da yeni sipariş yazılırsa yeniden çalıştırılır.
   - Hata kodları: 50701–50703, 50705–50707 (F4 ile aynı anlam) · 50720 sıralama · 50721 tutar · 50722 arama · 50723 sipariş
     kimliği · 50724 CSV satır sınırı · 50725 il · 50713 D108 değişmezi bozuk (kurulum).
   CREATE OR ALTER → tekrar çalıştırılabilir.
   ===================================================================== */

:on error exit
SET NOCOUNT ON;
GO

IF DB_NAME() <> N'ZoeNurAnalyticsDb' THROW 50700, N'Prosedürler yalnız ZoeNurAnalyticsDb üzerinde oluşturulur.', 1;
GO

/* ---------- D108 KAPISI — hiçbir nesne oluşturulmadan / değiştirilmeden ÖNCE (F8.2-A) ----------
   Tarih sıralaması OrderId üzerinden okunur (D108); bu yalnız OrderDate, OrderId ile AZALMIYORSA doğrudur. Bu, MEVCUT SENTETİK
   verinin bir özelliğidir (02_seed.sql siparişleri tarih sırasıyla numaralar); hiçbir kısıt bunu ZORLAMAZ (OrderId IDENTITY değil,
   CHECK/tetikleyici yok). Değişmez bozuksa 50713 → ":on error exit" betiği BURADA durdurur: fonksiyon, prosedürler ve izinler
   DOKUNULMADAN kalır (mevcut sürüm çalışmaya devam eder). Yalnız okuma (tam tarama, ~0,1 sn).
   Test kancası: oturuma özel SESSION_CONTEXT 'zn.d108.simulate' (yalnız ters sıra sayısına EKLENİR; gerçek ihlali gizleyemez) —
   başarısız kurulum senaryosu database/tests/10_d108_gate_failure_test.sql ile veri değiştirmeden sınanır. */
DECLARE @Inversions int = (
    SELECT COUNT(*) FROM (
        SELECT o.OrderDate, LAG(o.OrderDate) OVER (ORDER BY o.OrderId) AS PrevDate
        FROM dbo.Orders o) t
    WHERE t.OrderDate < t.PrevDate)
    + ISNULL(TRY_CONVERT(int, SESSION_CONTEXT(N'zn.d108.simulate')), 0);
IF @Inversions > 0
    THROW 50713, N'D108 değişmezi bozuk: OrderId sırası OrderDate sırasıyla uyuşmuyor. Kurulum durduruldu; mevcut nesneler değiştirilmedi. Tarih sıralaması yeniden tasarlanmalı.', 1;
PRINT N'D108 kapısı: ters sıra 0 (OrderId ↑ ⇒ OrderDate azalmaz) — kurulum devam ediyor.';
GO

/* ---------- Filtrenin tek tanımı ---------- */
CREATE OR ALTER FUNCTION dbo.ufn_FilterOrders
(
    @StartDate           date,
    @EndDate             date,
    @MinOrderId          int,              -- tarih penceresinin anahtar aralığı (prosedür hesaplar; D107)
    @MaxOrderId          int,
    @CityId              tinyint,          -- NULL = bütün iller
    @Status              tinyint,          -- NULL = bütün durumlar
    @OrderNoPrefix       varchar(15),      -- NULL = yok · yalnız [A-Z0-9-] (prosedür doğrular)
    @CustomerNoPrefix    varchar(11),      -- NULL = yok · yalnız [A-Z0-9-]
    @CustomerNamePattern nvarchar(210),    -- NULL = yok · KAÇIŞLANMIŞ LIKE kalıbı (%…%), ESCAPE '\'
    @MinAmount           decimal(18,2),    -- NULL = alt sınır yok (TotalAmount, iki uç dahil)
    @MaxAmount           decimal(18,2)     -- NULL = üst sınır yok
)
RETURNS TABLE
AS
RETURN
    SELECT o.OrderId, o.OrderNo, o.OrderDate, o.TotalAmount, o.CustomerId, o.ShipCityId, o.Status
    FROM dbo.Orders o
    WHERE o.OrderId   >= @MinOrderId
      AND o.OrderId   <= @MaxOrderId
      AND o.OrderDate >= @StartDate
      AND o.OrderDate <  DATEADD(day, 1, @EndDate)
      AND (@CityId        IS NULL OR o.ShipCityId = @CityId)
      AND (@Status        IS NULL OR o.Status     = @Status)
      AND (@OrderNoPrefix IS NULL OR o.OrderNo LIKE @OrderNoPrefix + '%')
      AND (@MinAmount     IS NULL OR o.TotalAmount >= @MinAmount)
      AND (@MaxAmount     IS NULL OR o.TotalAmount <= @MaxAmount)
      AND (   (@CustomerNoPrefix IS NULL AND @CustomerNamePattern IS NULL)
           OR EXISTS (SELECT 1
                      FROM dbo.Customers c
                      WHERE c.CustomerId = o.CustomerId
                        AND (@CustomerNoPrefix    IS NULL OR c.CustomerNo LIKE @CustomerNoPrefix + '%')
                        AND (@CustomerNamePattern IS NULL OR c.Name LIKE @CustomerNamePattern ESCAPE '\')));
GO

/* ---------- Q10 · Order Explorer sayfası ---------- */
CREATE OR ALTER PROCEDURE dbo.usp_ExploreOrders
    @StartDate     date,
    @EndDate       date,
    @CityId        tinyint       = NULL,
    @Status        tinyint       = NULL,
    @OrderNo       varchar(15)   = NULL,
    @CustomerNo    varchar(11)   = NULL,
    @CustomerName  nvarchar(100) = NULL,
    @MinAmount     decimal(18,2) = NULL,
    @MaxAmount     decimal(18,2) = NULL,
    @SortBy        tinyint       = 1,      -- 1 OrderDate · 2 TotalAmount · 3 OrderNo · 4 CustomerName
    @SortDesc      bit           = 1,
    @PageNumber    int           = 1,
    @PageSize      int           = 50
AS
BEGIN
    SET NOCOUNT ON;

    IF @StartDate IS NULL OR @EndDate IS NULL           THROW 50701, N'StartDate ve EndDate zorunludur.', 1;
    IF @StartDate > @EndDate                            THROW 50702, N'StartDate, EndDate''ten sonra olamaz.', 1;
    IF DATEDIFF(day, @StartDate, @EndDate) > 1100       THROW 50703, N'Tarih aralığı en fazla 1.100 gün olabilir.', 1;
    IF @CityId IS NOT NULL AND @CityId NOT BETWEEN 1 AND 81
                                                        THROW 50725, N'CityId 1–81 olmalı.', 1;
    IF @Status IS NOT NULL AND @Status NOT BETWEEN 1 AND 5
                                                        THROW 50705, N'Status 1–5 olmalı.', 1;
    IF @PageSize IS NULL OR @PageSize NOT IN (25, 50, 100)
                                                        THROW 50706, N'PageSize yalnız 25, 50 veya 100 olabilir.', 1;
    IF @PageNumber IS NULL OR @PageNumber < 1 OR @PageNumber > 100000
                                                        THROW 50707, N'PageNumber 1–100000 olmalı.', 1;
    IF @SortBy IS NULL OR @SortBy NOT BETWEEN 1 AND 4 OR @SortDesc IS NULL
                                                        THROW 50720, N'Sıralama kolonu 1–4, yön 0/1 olmalı.', 1;
    IF @MinAmount < 0 OR @MaxAmount < 0 OR @MinAmount > @MaxAmount
                                                        THROW 50721, N'Tutar aralığı geçersiz.', 1;
    IF (@OrderNo IS NOT NULL AND (LEN(@OrderNo) < 3 OR @OrderNo LIKE '%[^A-Z0-9-]%'))
    OR (@CustomerNo IS NOT NULL AND (LEN(@CustomerNo) < 3 OR @CustomerNo LIKE '%[^A-Z0-9-]%'))
    OR (@CustomerName IS NOT NULL AND LEN(@CustomerName) < 2)
                                                        THROW 50722, N'Arama metni geçersiz.', 1;

    /* Tarih penceresinin anahtar aralığı (D107): columnstore, satır grubu eleme. Pencerede sipariş yoksa sonuç boş. */
    DECLARE @MinOrderId int, @MaxOrderId int;
    SELECT @MinOrderId = MIN(w.OrderId), @MaxOrderId = MAX(w.OrderId)
    FROM dbo.Orders w WITH (INDEX (NCCI_Orders))   -- satır grubu eleme; clustered TOP taraması pencere ortadaysa ~30 bin sayfa okuyordu (ölçüldü)
    WHERE w.OrderDate >= @StartDate AND w.OrderDate < DATEADD(day, 1, @EndDate);
    /* Pencere boşsa çelişkili aralık (1 > 0): RECOMPILE ile plan sabit boş taramaya iner, tablo okunmaz. */
    SELECT @MinOrderId = ISNULL(@MinOrderId, 1), @MaxOrderId = ISNULL(@MaxOrderId, 0);

    /* Kaçışlanmış "içerir" kalıbı: kullanıcı metnindeki \ % _ [ harf olarak aranır. */
    DECLARE @NamePattern nvarchar(210) = CASE WHEN @CustomerName IS NULL THEN NULL ELSE
        N'%' + REPLACE(REPLACE(REPLACE(REPLACE(@CustomerName, N'\', N'\\'), N'%', N'\%'), N'_', N'\_'), N'[', N'\[') + N'%' END;

    /* Tutar sınırları YEREL değişkenden verilir (D112): SQL Server 2022 RTM'de (16.0.1000.6) istemcinin decimal(18,2) olarak
       bağladığı RPC parametresi, RECOMPILE'ın parametre gömmesiyle fonksiyona doğrudan geçince 8114 "void type to decimal"
       veriyordu (aynı değer EXEC metniyle çalışıyordu; ölçüldü). Değer ve tip aynı, sonuç değişmez. */
    DECLARE @MinA decimal(18,2) = @MinAmount, @MaxA decimal(18,2) = @MaxAmount;

    /* 1) Sayfanın OrderId'leri, sırasıyla (IDENTITY = sıra; INSERT … ORDER BY kimliği sıraya göre verir).
          ORDER BY'daki CASE'ler RECOMPILE ile sabite iner: plan yalnız seçilen kolonun sıralamasını içerir.
          Müşteri araması varsa satır hedefi (row goal) KAPALI (D109): isim "içerir" kalıbının seçiciliği tahmin edilemez;
          optimizer sıralı taramada 50 eşleşmeyi erken bulacağını sanıp, eşleşme azsa bütün pencereyi döngüyle geziyordu
          (eşleşmeyen isim: 1,4 sn · 2,2 M okuma, ölçüldü). Kapalıyken plan pencereyi bir kez tarar, sonra sıralar. */
    DECLARE @Page TABLE (RowNo int IDENTITY(1, 1) PRIMARY KEY, OrderId int NOT NULL);
    IF @CustomerNo IS NULL AND @CustomerName IS NULL
        INSERT @Page (OrderId)
        SELECT f.OrderId
        FROM dbo.ufn_FilterOrders(@StartDate, @EndDate, @MinOrderId, @MaxOrderId, @CityId, @Status,
                                  @OrderNo, @CustomerNo, @NamePattern, @MinA, @MaxA) f
        ORDER BY
            /* Tarih sıralaması fiziksel olarak OrderId'dir (D108): OrderDate, OrderId ile azalmayan → sıra BİREBİR aynı,
               ama clustered indeks geriye/ileriye TOP ile okunur, pencerenin tamamı sıralanmaz. Değişmez self-test + testle korunur. */
            CASE WHEN @SortBy = 1 AND @SortDesc = 0 THEN f.OrderId END ASC,
            CASE WHEN @SortBy = 1 AND @SortDesc = 1 THEN f.OrderId END DESC,
            CASE WHEN @SortBy = 2 AND @SortDesc = 0 THEN f.TotalAmount END ASC,
            CASE WHEN @SortBy = 2 AND @SortDesc = 1 THEN f.TotalAmount END DESC,
            CASE WHEN @SortBy = 3 AND @SortDesc = 0 THEN f.OrderNo END ASC,
            CASE WHEN @SortBy = 3 AND @SortDesc = 1 THEN f.OrderNo END DESC,
            CASE WHEN @SortBy = 4 AND @SortDesc = 0 THEN (SELECT sc.Name FROM dbo.Customers sc WHERE sc.CustomerId = f.CustomerId) END ASC,
            CASE WHEN @SortBy = 4 AND @SortDesc = 1 THEN (SELECT sc.Name FROM dbo.Customers sc WHERE sc.CustomerId = f.CustomerId) END DESC,
            CASE WHEN @SortDesc = 0 THEN f.OrderId END ASC,
            CASE WHEN @SortDesc = 1 THEN f.OrderId END DESC
        OFFSET (@PageNumber - 1) * @PageSize ROWS
        FETCH NEXT @PageSize ROWS ONLY
        OPTION (RECOMPILE);
    ELSE
        INSERT @Page (OrderId)
        SELECT f.OrderId
        FROM dbo.ufn_FilterOrders(@StartDate, @EndDate, @MinOrderId, @MaxOrderId, @CityId, @Status,
                                  @OrderNo, @CustomerNo, @NamePattern, @MinA, @MaxA) f
        ORDER BY
            /* Tarih sıralaması fiziksel olarak OrderId'dir (D108): OrderDate, OrderId ile azalmayan → sıra BİREBİR aynı,
               ama clustered indeks geriye/ileriye TOP ile okunur, pencerenin tamamı sıralanmaz. Değişmez self-test + testle korunur. */
            CASE WHEN @SortBy = 1 AND @SortDesc = 0 THEN f.OrderId END ASC,
            CASE WHEN @SortBy = 1 AND @SortDesc = 1 THEN f.OrderId END DESC,
            CASE WHEN @SortBy = 2 AND @SortDesc = 0 THEN f.TotalAmount END ASC,
            CASE WHEN @SortBy = 2 AND @SortDesc = 1 THEN f.TotalAmount END DESC,
            CASE WHEN @SortBy = 3 AND @SortDesc = 0 THEN f.OrderNo END ASC,
            CASE WHEN @SortBy = 3 AND @SortDesc = 1 THEN f.OrderNo END DESC,
            CASE WHEN @SortBy = 4 AND @SortDesc = 0 THEN (SELECT sc.Name FROM dbo.Customers sc WHERE sc.CustomerId = f.CustomerId) END ASC,
            CASE WHEN @SortBy = 4 AND @SortDesc = 1 THEN (SELECT sc.Name FROM dbo.Customers sc WHERE sc.CustomerId = f.CustomerId) END DESC,
            CASE WHEN @SortDesc = 0 THEN f.OrderId END ASC,
            CASE WHEN @SortDesc = 1 THEN f.OrderId END DESC
        OFFSET (@PageNumber - 1) * @PageSize ROWS
        FETCH NEXT @PageSize ROWS ONLY
        OPTION (RECOMPILE, USE HINT ('DISABLE_OPTIMIZER_ROWGOAL'));

    /* 2) JOIN'ler yalnız bu ≤ 100 satıra; sıra tablo değişkeninden (CSV ile aynı sıra garantisi). */
    SELECT /*SP:Q10*/
           o.OrderId,
           o.OrderNo,
           o.CustomerId,
           c.CustomerNo,
           c.Name       AS CustomerName,
           c.Email      AS CustomerEmail,
           c.Segment    AS CustomerSegment,
           o.ShipCityId AS CityId,
           ci.Name      AS CityName,
           o.OrderDate,
           o.TotalAmount,
           p.Method     AS PaymentMethod,
           o.Status
    FROM @Page pg
    JOIN dbo.Orders o    ON o.OrderId    = pg.OrderId
    JOIN dbo.Customers c ON c.CustomerId = o.CustomerId
    JOIN dbo.Cities ci   ON ci.CityId    = o.ShipCityId
    JOIN dbo.Payments p  ON p.OrderId    = o.OrderId
    ORDER BY pg.RowNo;
END
GO

/* ---------- Q11 · Order Explorer toplamları (toplam kayıt, sayfa sayısı, özet kartları, R11) ---------- */
CREATE OR ALTER PROCEDURE dbo.usp_ExploreOrdersSummary
    @StartDate     date,
    @EndDate       date,
    @CityId        tinyint       = NULL,
    @Status        tinyint       = NULL,
    @OrderNo       varchar(15)   = NULL,
    @CustomerNo    varchar(11)   = NULL,
    @CustomerName  nvarchar(100) = NULL,
    @MinAmount     decimal(18,2) = NULL,
    @MaxAmount     decimal(18,2) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    IF @StartDate IS NULL OR @EndDate IS NULL           THROW 50701, N'StartDate ve EndDate zorunludur.', 1;
    IF @StartDate > @EndDate                            THROW 50702, N'StartDate, EndDate''ten sonra olamaz.', 1;
    IF DATEDIFF(day, @StartDate, @EndDate) > 1100       THROW 50703, N'Tarih aralığı en fazla 1.100 gün olabilir.', 1;
    IF @CityId IS NOT NULL AND @CityId NOT BETWEEN 1 AND 81
                                                        THROW 50725, N'CityId 1–81 olmalı.', 1;
    IF @Status IS NOT NULL AND @Status NOT BETWEEN 1 AND 5
                                                        THROW 50705, N'Status 1–5 olmalı.', 1;
    IF @MinAmount < 0 OR @MaxAmount < 0 OR @MinAmount > @MaxAmount
                                                        THROW 50721, N'Tutar aralığı geçersiz.', 1;
    IF (@OrderNo IS NOT NULL AND (LEN(@OrderNo) < 3 OR @OrderNo LIKE '%[^A-Z0-9-]%'))
    OR (@CustomerNo IS NOT NULL AND (LEN(@CustomerNo) < 3 OR @CustomerNo LIKE '%[^A-Z0-9-]%'))
    OR (@CustomerName IS NOT NULL AND LEN(@CustomerName) < 2)
                                                        THROW 50722, N'Arama metni geçersiz.', 1;

    DECLARE @MinOrderId int, @MaxOrderId int;
    SELECT @MinOrderId = MIN(w.OrderId), @MaxOrderId = MAX(w.OrderId)
    FROM dbo.Orders w WITH (INDEX (NCCI_Orders))   -- satır grubu eleme; clustered TOP taraması pencere ortadaysa ~30 bin sayfa okuyordu (ölçüldü)
    WHERE w.OrderDate >= @StartDate AND w.OrderDate < DATEADD(day, 1, @EndDate);
    /* Pencere boşsa çelişkili aralık (1 > 0): RECOMPILE ile plan sabit boş taramaya iner, tablo okunmaz. */
    SELECT @MinOrderId = ISNULL(@MinOrderId, 1), @MaxOrderId = ISNULL(@MaxOrderId, 0);

    DECLARE @NamePattern nvarchar(210) = CASE WHEN @CustomerName IS NULL THEN NULL ELSE
        N'%' + REPLACE(REPLACE(REPLACE(REPLACE(@CustomerName, N'\', N'\\'), N'%', N'\%'), N'_', N'\_'), N'[', N'\[') + N'%' END;

    /* Tutar sınırları YEREL değişkenden verilir (D112): SQL Server 2022 RTM'de (16.0.1000.6) istemcinin decimal(18,2) olarak
       bağladığı RPC parametresi, RECOMPILE'ın parametre gömmesiyle fonksiyona doğrudan geçince 8114 "void type to decimal"
       veriyordu (aynı değer EXEC metniyle çalışıyordu; ölçüldü). Değer ve tip aynı, sonuç değişmez. */
    DECLARE @MinA decimal(18,2) = @MinAmount, @MaxA decimal(18,2) = @MaxAmount;

    /* Boş kümede de tam 1 satır: sayılar 0, tutar toplamı 0 (ortalama ve oran Business'ta; payda 0 → null). */
    SELECT /*SP:Q11*/
           COUNT(*)                                          AS TotalCount,
           ISNULL(SUM(f.TotalAmount), 0)                     AS TotalAmount,
           SUM(CASE WHEN f.Status = 3 THEN 1 ELSE 0 END)     AS DeliveredCount,
           SUM(CASE WHEN f.Status = 4 THEN 1 ELSE 0 END)     AS CancelledCount,
           SUM(CASE WHEN f.Status = 5 THEN 1 ELSE 0 END)     AS ReturnedCount
    FROM dbo.ufn_FilterOrders(@StartDate, @EndDate, @MinOrderId, @MaxOrderId, @CityId, @Status,
                              @OrderNo, @CustomerNo, @NamePattern, @MinA, @MaxA) f
    OPTION (RECOMPILE);
END
GO

/* ---------- Q12 · CSV dışa aktarma kaynağı (en fazla 10.000 satır, S5) ---------- */
CREATE OR ALTER PROCEDURE dbo.usp_ExportOrders
    @StartDate     date,
    @EndDate       date,
    @CityId        tinyint       = NULL,
    @Status        tinyint       = NULL,
    @OrderNo       varchar(15)   = NULL,
    @CustomerNo    varchar(11)   = NULL,
    @CustomerName  nvarchar(100) = NULL,
    @MinAmount     decimal(18,2) = NULL,
    @MaxAmount     decimal(18,2) = NULL,
    @SortBy        tinyint       = 1,
    @SortDesc      bit           = 1,
    @MaxRows       int           = 10000
AS
BEGIN
    SET NOCOUNT ON;

    IF @StartDate IS NULL OR @EndDate IS NULL           THROW 50701, N'StartDate ve EndDate zorunludur.', 1;
    IF @StartDate > @EndDate                            THROW 50702, N'StartDate, EndDate''ten sonra olamaz.', 1;
    IF DATEDIFF(day, @StartDate, @EndDate) > 1100       THROW 50703, N'Tarih aralığı en fazla 1.100 gün olabilir.', 1;
    IF @CityId IS NOT NULL AND @CityId NOT BETWEEN 1 AND 81
                                                        THROW 50725, N'CityId 1–81 olmalı.', 1;
    IF @Status IS NOT NULL AND @Status NOT BETWEEN 1 AND 5
                                                        THROW 50705, N'Status 1–5 olmalı.', 1;
    IF @SortBy IS NULL OR @SortBy NOT BETWEEN 1 AND 4 OR @SortDesc IS NULL
                                                        THROW 50720, N'Sıralama kolonu 1–4, yön 0/1 olmalı.', 1;
    IF @MinAmount < 0 OR @MaxAmount < 0 OR @MinAmount > @MaxAmount
                                                        THROW 50721, N'Tutar aralığı geçersiz.', 1;
    IF (@OrderNo IS NOT NULL AND (LEN(@OrderNo) < 3 OR @OrderNo LIKE '%[^A-Z0-9-]%'))
    OR (@CustomerNo IS NOT NULL AND (LEN(@CustomerNo) < 3 OR @CustomerNo LIKE '%[^A-Z0-9-]%'))
    OR (@CustomerName IS NOT NULL AND LEN(@CustomerName) < 2)
                                                        THROW 50722, N'Arama metni geçersiz.', 1;
    IF @MaxRows IS NULL OR @MaxRows NOT BETWEEN 1 AND 10000
                                                        THROW 50724, N'MaxRows 1–10000 olmalı.', 1;

    DECLARE @MinOrderId int, @MaxOrderId int;
    SELECT @MinOrderId = MIN(w.OrderId), @MaxOrderId = MAX(w.OrderId)
    FROM dbo.Orders w WITH (INDEX (NCCI_Orders))   -- satır grubu eleme; clustered TOP taraması pencere ortadaysa ~30 bin sayfa okuyordu (ölçüldü)
    WHERE w.OrderDate >= @StartDate AND w.OrderDate < DATEADD(day, 1, @EndDate);
    /* Pencere boşsa çelişkili aralık (1 > 0): RECOMPILE ile plan sabit boş taramaya iner, tablo okunmaz. */
    SELECT @MinOrderId = ISNULL(@MinOrderId, 1), @MaxOrderId = ISNULL(@MaxOrderId, 0);

    DECLARE @NamePattern nvarchar(210) = CASE WHEN @CustomerName IS NULL THEN NULL ELSE
        N'%' + REPLACE(REPLACE(REPLACE(REPLACE(@CustomerName, N'\', N'\\'), N'%', N'\%'), N'_', N'\_'), N'[', N'\[') + N'%' END;

    /* Tutar sınırları YEREL değişkenden verilir (D112): SQL Server 2022 RTM'de (16.0.1000.6) istemcinin decimal(18,2) olarak
       bağladığı RPC parametresi, RECOMPILE'ın parametre gömmesiyle fonksiyona doğrudan geçince 8114 "void type to decimal"
       veriyordu (aynı değer EXEC metniyle çalışıyordu; ölçüldü). Değer ve tip aynı, sonuç değişmez. */
    DECLARE @MinA decimal(18,2) = @MinAmount, @MaxA decimal(18,2) = @MaxAmount;

    /* Sıralama usp_ExploreOrders ile BİREBİR, aynı blok (CSV'nin ilk satırları ekrandaki ilk sayfayla aynı — testle korunur). */
    /* 1) Sayfanın OrderId'leri, sırasıyla (IDENTITY = sıra; INSERT … ORDER BY kimliği sıraya göre verir).
          ORDER BY'daki CASE'ler RECOMPILE ile sabite iner: plan yalnız seçilen kolonun sıralamasını içerir.
          Müşteri araması varsa satır hedefi (row goal) KAPALI (D109): isim "içerir" kalıbının seçiciliği tahmin edilemez;
          optimizer sıralı taramada 50 eşleşmeyi erken bulacağını sanıp, eşleşme azsa bütün pencereyi döngüyle geziyordu
          (eşleşmeyen isim: 1,4 sn · 2,2 M okuma, ölçüldü). Kapalıyken plan pencereyi bir kez tarar, sonra sıralar. */
    DECLARE @Page TABLE (RowNo int IDENTITY(1, 1) PRIMARY KEY, OrderId int NOT NULL);
    IF @CustomerNo IS NULL AND @CustomerName IS NULL
        INSERT @Page (OrderId)
        SELECT f.OrderId
        FROM dbo.ufn_FilterOrders(@StartDate, @EndDate, @MinOrderId, @MaxOrderId, @CityId, @Status,
                                  @OrderNo, @CustomerNo, @NamePattern, @MinA, @MaxA) f
        ORDER BY
            /* Tarih sıralaması fiziksel olarak OrderId'dir (D108): OrderDate, OrderId ile azalmayan → sıra BİREBİR aynı,
               ama clustered indeks geriye/ileriye TOP ile okunur, pencerenin tamamı sıralanmaz. Değişmez self-test + testle korunur. */
            CASE WHEN @SortBy = 1 AND @SortDesc = 0 THEN f.OrderId END ASC,
            CASE WHEN @SortBy = 1 AND @SortDesc = 1 THEN f.OrderId END DESC,
            CASE WHEN @SortBy = 2 AND @SortDesc = 0 THEN f.TotalAmount END ASC,
            CASE WHEN @SortBy = 2 AND @SortDesc = 1 THEN f.TotalAmount END DESC,
            CASE WHEN @SortBy = 3 AND @SortDesc = 0 THEN f.OrderNo END ASC,
            CASE WHEN @SortBy = 3 AND @SortDesc = 1 THEN f.OrderNo END DESC,
            CASE WHEN @SortBy = 4 AND @SortDesc = 0 THEN (SELECT sc.Name FROM dbo.Customers sc WHERE sc.CustomerId = f.CustomerId) END ASC,
            CASE WHEN @SortBy = 4 AND @SortDesc = 1 THEN (SELECT sc.Name FROM dbo.Customers sc WHERE sc.CustomerId = f.CustomerId) END DESC,
            CASE WHEN @SortDesc = 0 THEN f.OrderId END ASC,
            CASE WHEN @SortDesc = 1 THEN f.OrderId END DESC
        OFFSET 0 ROWS
        FETCH NEXT @MaxRows ROWS ONLY
        OPTION (RECOMPILE);
    ELSE
        INSERT @Page (OrderId)
        SELECT f.OrderId
        FROM dbo.ufn_FilterOrders(@StartDate, @EndDate, @MinOrderId, @MaxOrderId, @CityId, @Status,
                                  @OrderNo, @CustomerNo, @NamePattern, @MinA, @MaxA) f
        ORDER BY
            /* Tarih sıralaması fiziksel olarak OrderId'dir (D108): OrderDate, OrderId ile azalmayan → sıra BİREBİR aynı,
               ama clustered indeks geriye/ileriye TOP ile okunur, pencerenin tamamı sıralanmaz. Değişmez self-test + testle korunur. */
            CASE WHEN @SortBy = 1 AND @SortDesc = 0 THEN f.OrderId END ASC,
            CASE WHEN @SortBy = 1 AND @SortDesc = 1 THEN f.OrderId END DESC,
            CASE WHEN @SortBy = 2 AND @SortDesc = 0 THEN f.TotalAmount END ASC,
            CASE WHEN @SortBy = 2 AND @SortDesc = 1 THEN f.TotalAmount END DESC,
            CASE WHEN @SortBy = 3 AND @SortDesc = 0 THEN f.OrderNo END ASC,
            CASE WHEN @SortBy = 3 AND @SortDesc = 1 THEN f.OrderNo END DESC,
            CASE WHEN @SortBy = 4 AND @SortDesc = 0 THEN (SELECT sc.Name FROM dbo.Customers sc WHERE sc.CustomerId = f.CustomerId) END ASC,
            CASE WHEN @SortBy = 4 AND @SortDesc = 1 THEN (SELECT sc.Name FROM dbo.Customers sc WHERE sc.CustomerId = f.CustomerId) END DESC,
            CASE WHEN @SortDesc = 0 THEN f.OrderId END ASC,
            CASE WHEN @SortDesc = 1 THEN f.OrderId END DESC
        OFFSET 0 ROWS
        FETCH NEXT @MaxRows ROWS ONLY
        OPTION (RECOMPILE, USE HINT ('DISABLE_OPTIMIZER_ROWGOAL'));

    SELECT /*SP:Q12*/
           o.OrderNo,
           o.OrderDate,
           c.CustomerNo,
           c.Name           AS CustomerName,
           c.Segment        AS CustomerSegment,
           o.ShipCityId     AS CityId,
           ci.Name          AS CityName,
           o.Status,
           p.Method         AS PaymentMethod,
           p.Status         AS PaymentStatus,
           o.Subtotal,
           o.DiscountAmount,
           o.ShippingFee,
           o.TotalAmount
    FROM @Page pg
    JOIN dbo.Orders o    ON o.OrderId    = pg.OrderId
    JOIN dbo.Customers c ON c.CustomerId = o.CustomerId
    JOIN dbo.Cities ci   ON ci.CityId    = o.ShipCityId
    JOIN dbo.Payments p  ON p.OrderId    = o.OrderId
    ORDER BY pg.RowNo
    /* D114: satır sayısı 0–10.000 arası değişir. (1) RECOMPILE: önbellekteki plan ilk çağrının sayısına göre kalıyordu
       (3.000 satırlık hash planı 195 satırlık dosyayı 8 → 173 ms'ye çıkardı). (2) LOOP JOIN: üst sınır 10.000 ve her birleşme
       birincil anahtar araması; doğru sayıyla bile optimizer hash seçiyor ve büyük tabloları tarıyordu.
       Ölçüm (7 koşu medyanı, aynı oturum): 10.000 satır 368 → 161 ms · il+durum 464 → 305 · isim 471 → 259 · 195 satır 18 → 16.
       Sonuç kümeleri birebir aynı (özet hash). */
    OPTION (RECOMPILE, LOOP JOIN);
END
GO

/* ---------- Q13 · Sipariş detayı (çekmece) ---------- */
CREATE OR ALTER PROCEDURE dbo.usp_GetOrderDetail
    @OrderId int
AS
BEGIN
    SET NOCOUNT ON;

    IF @OrderId IS NULL OR @OrderId < 1                 THROW 50723, N'OrderId 1 veya daha büyük olmalı.', 1;

    /* 1) Başlık: sipariş + müşteri (güncel kayıt) + sipariş anındaki teslimat adresi + ödeme. Yoksa 0 satır. */
    SELECT /*SP:Q13H*/
           o.OrderId,
           o.OrderNo,
           o.OrderDate,
           o.Status,
           o.ShippedAt,
           o.DeliveredAt,
           o.Subtotal,
           o.DiscountAmount,
           o.ShippingFee,
           o.TotalAmount,
           o.ShipAddressLine,
           o.ShipCityId,
           sc.Name      AS ShipCityName,
           sc.Region    AS ShipRegion,
           c.CustomerId,
           c.CustomerNo,
           c.Name       AS CustomerName,
           c.Email      AS CustomerEmail,
           c.Segment    AS CustomerSegment,
           p.Method     AS PaymentMethod,
           p.Status     AS PaymentStatus,
           p.Amount     AS PaymentAmount,
           p.PaidAt,
           p.RefundedAt
    FROM dbo.Orders o
    JOIN dbo.Customers c ON c.CustomerId = o.CustomerId
    JOIN dbo.Cities sc   ON sc.CityId    = o.ShipCityId
    LEFT JOIN dbo.Payments p ON p.OrderId = o.OrderId
    WHERE o.OrderId = @OrderId;

    /* 2) Kalemler: satış anındaki birim fiyat; LineTotal hesaplanan kolon (Quantity × UnitPrice). */
    SELECT /*SP:Q13L*/
           d.LineNumber,
           d.ProductId,
           pr.Sku,
           pr.Name      AS ProductName,
           k.Name       AS CategoryName,
           d.Quantity,
           d.UnitPrice,
           d.LineTotal
    FROM dbo.OrderDetails d
    JOIN dbo.Products pr  ON pr.ProductId = d.ProductId
    JOIN dbo.Categories k ON k.CategoryId = pr.CategoryId
    WHERE d.OrderId = @OrderId
    ORDER BY d.LineNumber;
END
GO

/* ---------- İzinler: mevcut salt okunur rol, yalnız yeni prosedürlerde EXECUTE (S3, en az yetki) ----------
   Fonksiyona izin VERİLMEZ: prosedürler onu sahiplik zinciriyle (dbo) kullanır; rol fonksiyonu doğrudan çağıramaz. */
IF DATABASE_PRINCIPAL_ID(N'app_salespulse_reader') IS NULL
    THROW 50710, N'Rol app_salespulse_reader yok: önce database/08_app_login.sql çalıştırılmalı.', 1;
GO
GRANT EXECUTE ON OBJECT::dbo.usp_ExploreOrders        TO app_salespulse_reader;
GRANT EXECUTE ON OBJECT::dbo.usp_ExploreOrdersSummary TO app_salespulse_reader;
GRANT EXECUTE ON OBJECT::dbo.usp_ExportOrders         TO app_salespulse_reader;
GRANT EXECUTE ON OBJECT::dbo.usp_GetOrderDetail       TO app_salespulse_reader;
PRINT N'İzinler: 4 yeni prosedürde EXECUTE (app_salespulse_reader). Tablo ve fonksiyon izni verilmedi.';
GO

/* ---------- İsteğe bağlı yetki öz-testi (SelfTest=1) ---------- */
IF $(SelfTest) = 1
BEGIN
    DECLARE @R TABLE (Probe nvarchar(60), Expected int, Actual int);
    DECLARE @e int;
    IF DATABASE_PRINCIPAL_ID(N'app_selftest_f8') IS NULL CREATE USER app_selftest_f8 WITHOUT LOGIN;
    ALTER ROLE app_salespulse_reader ADD MEMBER app_selftest_f8;

    EXECUTE AS USER = N'app_selftest_f8';
    BEGIN TRY EXEC dbo.usp_ExploreOrders @StartDate = '2025-01-01', @EndDate = '2025-01-31'; SET @e = 0; END TRY BEGIN CATCH SET @e = ERROR_NUMBER(); END CATCH
    INSERT @R VALUES (N'EXEC usp_ExploreOrders', 0, @e);
    BEGIN TRY EXEC dbo.usp_ExploreOrdersSummary @StartDate = '2025-01-01', @EndDate = '2025-01-31'; SET @e = 0; END TRY BEGIN CATCH SET @e = ERROR_NUMBER(); END CATCH
    INSERT @R VALUES (N'EXEC usp_ExploreOrdersSummary', 0, @e);
    BEGIN TRY EXEC dbo.usp_ExportOrders @StartDate = '2025-01-01', @EndDate = '2025-01-01', @MaxRows = 10; SET @e = 0; END TRY BEGIN CATCH SET @e = ERROR_NUMBER(); END CATCH
    INSERT @R VALUES (N'EXEC usp_ExportOrders', 0, @e);
    BEGIN TRY EXEC dbo.usp_GetOrderDetail @OrderId = 1; SET @e = 0; END TRY BEGIN CATCH SET @e = ERROR_NUMBER(); END CATCH
    INSERT @R VALUES (N'EXEC usp_GetOrderDetail', 0, @e);
    BEGIN TRY EXEC dbo.usp_ExploreOrders @StartDate = '2025-01-01', @EndDate = '2025-01-31', @SortBy = 9; SET @e = 0; END TRY BEGIN CATCH SET @e = ERROR_NUMBER(); END CATCH
    INSERT @R VALUES (N'usp_ExploreOrders beyaz liste dışı sıralama', 50720, @e);
    BEGIN TRY DECLARE @x TABLE (OrderId int);
               INSERT @x SELECT OrderId FROM dbo.ufn_FilterOrders('2025-01-01', '2025-01-01', 1, 2, NULL, NULL, NULL, NULL, NULL, NULL, NULL);
               SET @e = 0; END TRY BEGIN CATCH SET @e = ERROR_NUMBER(); END CATCH
    INSERT @R VALUES (N'SELECT ufn_FilterOrders (fonksiyon izni yok)', 229, @e);
    BEGIN TRY DECLARE @n int = (SELECT COUNT(*) FROM dbo.Orders); SET @e = 0; END TRY BEGIN CATCH SET @e = ERROR_NUMBER(); END CATCH
    INSERT @R VALUES (N'SELECT dbo.Orders (tablo izni yok)', 229, @e);
    REVERT;

    ALTER ROLE app_salespulse_reader DROP MEMBER app_selftest_f8;
    DROP USER app_selftest_f8;
    SELECT 'SELFTEST' AS Tag, Probe, Expected, Actual, CASE WHEN Expected = Actual THEN 'OK' ELSE 'FAIL' END AS Result FROM @R;
    IF DATABASE_PRINCIPAL_ID(N'app_selftest_f8') IS NOT NULL THROW 50712, N'Geçici test kullanıcısı kaldı.', 1;
    IF EXISTS (SELECT 1 FROM @R WHERE Expected <> Actual) THROW 50711, N'F8 yetki öz-testi BAŞARISIZ.', 1;
END
GO

SELECT 'PROC' AS Tag, name, CONVERT(varchar(19), modify_date, 120) AS ModifiedAt FROM sys.procedures WHERE name LIKE N'usp[_]%' ORDER BY name;
SELECT 'FUNC' AS Tag, name, type_desc FROM sys.objects WHERE name = N'ufn_FilterOrders';
GO
