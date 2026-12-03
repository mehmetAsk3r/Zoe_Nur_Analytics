# Karar Günlüğü

Biçim: **Kimlik · karar · gerekçe · tarih · durum.** Yeni karar en alta eklenir; eski karar silinmez, durumu değişir.
Durum: ✅ Onaylandı · 🔵 Onaylandı, uygulanması bekliyor · ⏸ Ertelendi · ⛔ Geçersiz (yerine geçen belirtilir)

## Faz 2 — Mimari onayları (01.12.2026)

| # | Karar | Gerekçe | Durum |
|---|---|---|---|
| D1 | Ürün **SalesPulse**; teknik ad **ZoeNur Analytics**; solution `ZoeNurAnalytics.sln`; projeler `ZoeNurAnalytics.{Entity,DataAccess,Business,API,WebUI,Tests}`; DB `ZoeNurAnalyticsDb`; sipariş no `ZN-YYYY-NNNNNNN` | Case adı ürünü, repo adı teknik kimliği taşır | ✅ (F0.1) |
| D2 | **01.12.2026 Stitch tasarımı** ana tasarım kaynağıdır | Daha yeni; Tailwind ile uyumlu; Implementation Guide içeriyor | ✅ |
| D3 | Çift sürümlü ekranlar karşılaştırılıp nihai seçim kullanıcı onayıyla yapılır | Yanlış sürümün kodlanmasını önlemek | ✅ → R2 |
| D4 | Eklenecek alanlar: Customer Segment, Shipping Address, Shipping Fee, Discount Amount, CreatedAt, ShippedAt, DeliveredAt. Telefon/kişisel veri yalnız gerekirse **sentetik**. Plaka `CityId`'den türetilir. PDF fatura MVP dışı | Stitch ekranlarını gerçek veriyle beslemek | 🔵 F1 (bkz. R5) |
| D5 | 5 katman + ayrı test projesi. WebUI → API **Typed HttpClient** (sunucu tarafı). API iş kuralı içermez; Business doğrulama/kural; DataAccess yalnız veri erişimi; Entity ortak modeller. CORS yok. Generic Repository, UoW, MediatR, AutoMapper, EF yok | Case §07 katman/servis ayrımı; aşırı mühendislikten kaçınma | ✅ (F0.1–F0.3) |
| D6 | Çalışma modeli: plan → onay → yalnız ilgili faz → build/test raporu → kavramlar → kabul kriteri → **dur**. Uygulamayı Claude yapar, kararları kullanıcı verir | Kontrollü AI destekli geliştirme + mentorluk | ✅ |
| D7 | Hedef hacim: ≥2.000.000 sipariş, 100.000 müşteri, 5.000 ürün, 30 kategori, 81 şehir, ~3.500.000 kalem, 2.000.000 ödeme. Üretim tarihi ve **random seed** kaydedilir; veri tekrar üretilebilir; gerçek müşteri bilgisi yok | Case §03 + ölçümlerin tekrarlanabilirliği | 🔵 F2 |
| D8 | `Orders.ShipCityId` eklenir | Bölgesel raporlarda bir JOIN azalır; teslimat şehri gerçekçi | 🔵 F1 |

## Faz 2 — Açık kararlar (R1–R11)

R1–R11, Faz 2 raporundaki önerilerdir ve F0.4 talimatında "onaylanan kararlar" olarak kaydedilmeleri istenmiştir. **R6 ve R7 açıkça teyit edilmiştir.** Diğerleri, uygulanacakları fazın başında tekrar teyit edilecektir.

| # | Karar | Uygulandığı faz | Durum |
|---|---|---|---|
| R1 | **Ciro = Σ `LineTotal`**; İptal ve İade siparişler hariç; indirim ve kargo ciroya dahil değil, ayrıca gösterilir. Toplam Sipariş = tüm durumlar. Ortalama Sepet = Ciro ÷ ciroya giren sipariş sayısı. Order Explorer "Tutar" = `TotalAmount` | F5–F9 | 🔵 F5'te teyit |
| R2 | Nihai ekranlar: Dashboard **`ecab9132aa5946babfc2cf72623b9867`**, Sales Intelligence **`b65c7c423ab24a16ad7a98e14561406f`**; tek token seti Dashboard sürümünden | F6 | 🔵 F6'da teyit |
| R3 | "Stokta / Kritik Stok" kolonu kaldırılır, yerine "Ciro Payı %" gelir (stok modeli yok) | F7 | 🔵 |
| R4 | Segment yalnız **Bireysel / Kurumsal** saklanır; "VIP" saklanmaz, gerekirse sıralamadan türetilir | F1 | ✅ Kullanıcı (F1) → D18 |
| R5 | Adres `Customers` tablosunda tutulur (sipariş başına değil); `CreatedAt` ayrı kolon olmaz, `OrderDate` kullanılır | F1 | ⛔ Kısmen değişti → D19, D20 (sipariş anındaki adres de tutulur), D21 |
| R6 | Kök klasör adı (`Zoe_Nur_Analytics`) **şimdilik değiştirilmez** | — | ✅ Kullanıcı (F0.2) |
| R7 | `git add/commit/push` **yalnız kullanıcı** tarafından yapılır | Tüm fazlar | ✅ Kullanıcı (F0.2) |
| R8 | Veri aralığı 36 ay, anchor tarih = üretim günü, tohum `20261201` | F2 | ✅ Kullanıcı (F2) → D31 |
| R9 | Columnstore (performans E aşaması) ölçülür | F4 | 🔵 |
| R10 | Pasif öğeler: PDF İndir, Harita Detayı, bildirim, profil. "Excel" ve "Raporu Dışa Aktar" = CSV. "Günlük Batch" metni değişir. İlk 20 müşteri tablosunda sayfalama yok | F6–F9 | 🔵 |
| R11 | Teslimat oranı: **Başarılı Tamamlanma Oranı = Teslim Edildi ÷ (Teslim Edildi + İade + İptal)**; Hazırlanıyor/Kargoda paydada yok; payda 0 → "—" | F8 | 🔵 |

## F0 — Altyapı kararları (01.12.2026)

| # | Karar | Gerekçe | Durum |
|---|---|---|---|
| D9 | Portlar: API `https://localhost:7110` / `http://localhost:5110`; WebUI `https://localhost:7120` / `http://localhost:5120`. Hem `launchSettings.json` hem `appsettings.json` `Urls`; `AllowedHosts: localhost`; IIS Express profili yok | Sabit, yalnız localhost; başlatma yolundan bağımsız | ✅ F0.3 |
| D10 | `net8.0` korunur; SDK `global.json` ile **9.0.313** (`rollForward: latestPatch`) | Akademi gereği; VS 2022 / MSBuild 17.14 uyumu | ✅ F0.2 |
| D11 | xUnit **2.9.3** şimdilik korunur | Çalışıyor, açık yok; v3 geçişi ayrı karar | ✅ F0.3 |
| D12 | Ortak ayarlar `Directory.Build.props`: `net8.0`, Nullable, ImplicitUsings, `WarningsAsErrors=nullable` | Tek kaynak; nullable borcu baştan engellenir | ✅ F0.2 |
| D13 | DataAccess/Business `FrameworkReference Microsoft.AspNetCore.App` kullanır | DI/Configuration için ek NuGet paketi gerekmez | ✅ F0.2 |
| D14 | API "Empty" şablonundan kuruldu; controller + Swagger elle eklendi. Test projesi classlib'den xUnit'e dönüştürüldü | Paket yükleme yasağı döneminde şablon paketlerinden kaçınmak | ✅ F0.1–F0.2 |
| D15 | Eski `Zoe_Nur_Tech/` ve `Zoe_Nur_Analytics.sln` silinmez; `.git/info/exclude` ile **yerel** olarak git dışı | Koruma + ilk commit'e girmemesi | ✅ F0.3 |
| D16 | `ISqlConnectionFactory` singleton; her çağrıda yeni `SqlConnection`. Bağlantı cümlesi yoksa açılışta hata (fail-fast) | Havuzlama ADO.NET'te; açık bağlantı saklanmaz | ✅ F0.2 |
| D17 | Ping uç noktası veritabanına bağlanmaz ve DB durumu iddia etmez | Yanıltıcı sağlık bilgisi vermemek | ✅ F0.3 |

## F1 — Veri modeli kararları (01.12.2026)

Şema ayrıntısı: [database-schema.md](database-schema.md).

| # | Karar | Gerekçe | Durum |
|---|---|---|---|
| D18 | `Customers.Segment`: 1 Bireysel · 2 Kurumsal | Kullanıcı kararı (R4) | ✅ |
| D19 | `Customers` müşterinin **güncel** adresini tutar (`CityId`, `AddressLine`) | Müşteri profili | ✅ |
| D20 | `Orders` **sipariş anındaki** teslimat adresini (`ShipAddressLine`) ve ilini (`ShipCityId`) tutar; müşteri adresi değişse de geçmiş siparişler etkilenmez | Tarihsel doğruluk. Bedeli: Orders satırı ~95 B'tan ~215 B'a çıkar ([performance.md](performance.md) §5) | ✅ |
| D21 | `CreatedAt` yok; sipariş anı `OrderDate` | Tekrarı önlemek | ✅ |
| D22 | Telefon tutulmaz | Gereksiz kişisel veri | ✅ |
| D23 | Stok yönetimi MVP dışı (R3 ile uyumlu) | Case istemiyor | ✅ |
| D24 | Veri tablolarında IDENTITY yok; kimlikler seed'de deterministik üretilir. Yalnız `SeedRuns` IDENTITY | Tekrar üretilebilirlik (D7) | ✅ |
| D25 | Tarihler `datetime2(0)`, Türkiye yerel saati (UTC+3) | Günlük/aylık raporlar yerel güne göre | ✅ |
| D26 | **Ciro** ile **Net Tahsilat** ayrı kavramlardır. Ödeme durumu (`Payments.Status`: Beklemede/Tahsil Edildi/İade Edildi/İptal) sipariş durumundan bağımsız tutulur; iptal ve iade edilen siparişler başarılı tahsilat sayılmaz. Beklemede yalnız Kapıda Ödeme için | Kullanıcı kararı; finansal doğruluk | ✅ |
| D27 | İade **tam** iadedir (kısmi iade yok) | MVP sadeliği | ✅ |
| D28 | Tablolar arası kurallar (Σ kalem = ara toplam, ödeme = toplam, durum eşleşmesi) trigger ile değil, her üretimden sonra `07_consistency_checks.sql` ile doğrulanır | Trigger toplu üretimi yavaşlatır; veri salt okunur | ✅ (script F2) |
| D29 | Harmanlama `Turkish_100_CI_AS` | Türkçe arama/sıralama ("istanbul" = "İstanbul"). Not: `tempdb` Latin1 olduğundan F2'de geçici tablolarda `COLLATE DATABASE_DEFAULT` kullanılır | ✅ |
| D30 | Recovery modeli `SIMPLE` | Veri yeniden üretilebilir; log büyümesi sınırlanır | ✅ |

## F2 — Veri üretimi kararları (01.12.2026)

Ayrıntı: [data-generation.md](data-generation.md).

| # | Karar | Gerekçe | Durum |
|---|---|---|---|
| D31 | Üretim parametreleri: 36 ay, `AnchorDate` 2026-12-01 (ilk başarılı üretim), tohum `20261201`, script `seed-1.0.0`. AnchorDate zorunlu parametredir, otomatik değişmez | Kullanıcı kararı (R8) | ✅ |
| D32 | Rastgelelik `SHA2_256(Seed|akış|anahtar)`'tan türetilir; ağırlıklı seçim tamsayı CDF ile; her ağırlık toplamı < 2³¹ (bigint taşma koruması) | Tekrar üretilebilirlik + taşma riski yok | ✅ |
| D33 | Parti başına atomik yazım (sipariş + kalem + ödeme). Aynı parametrelerle yarım kalmışsa kaldığı yerden devam; tamamlanmışsa no-op; başka durumda dur. Veri otomatik silinmez. `BatchSize` veri kimliğinin parçası değildir | Yarım/belirsiz veri bırakmamak | ✅ |
| D34 | Dağılım oranları **sentetik model varsayımıdır**, gerçek istatistik olarak sunulmaz | Kullanıcı kuralı | ✅ |
| D35 | Ayrı `ZoeNurAnalyticsTestDb`: şema testleri, pilot, tekrar üretilebilirlik ve bütünlük testleri için. En fazla 200.000 sipariş; uygulama bağlantısı yönlendirilmez; onaysız silinmez | Ana DB dolu olduğu için kısıt testleri boş şemada koşmalı | ✅ |
| D36 | `01_schema.sql` `DatabaseName` sqlcmd değişkeniyle çalışır; yalnız iki izinli ad kabul edilir | Aynı şemanın test DB'de birebir kurulması | ✅ |
| D37 | Adres geçmişi: müşterilerin %8'i dönem içinde taşınır (öncesi eski adres), siparişlerin %5'i başka adrese | "Geçmiş adres korunur" kuralını veride görünür kılmak | ✅ |
| D38 | İptalde ödeme: kart/cüzdan → İade Edildi (tahsil edilip geri ödendi), havale/kapıda → İptal (hiç tahsil edilmedi) | D26 matrisiyle uyumlu, gerçekçi | ✅ |

## F3 — Başlangıç ölçümü kararları (01.12.2026)

Ayrıntı: [performance.md](performance.md).

| # | Karar | Gerekçe | Durum |
|---|---|---|---|
| D39 | Q01 KPI: Toplam sipariş = dönemdeki tüm siparişler (her durum); Müşteri = dönemde sipariş veren **tekil** müşteri (her durum); Ciro ve Ortalama Sepet R1'e göre (iptal/iade hariç) | Case §04 "toplam müşteri" tarih filtresiyle anlamlı olsun; JOIN çoğaltması `COUNT DISTINCT` ile önlenir | ✅ |
| D40 | Q04 "satın alma" = ciroya giren sipariş (iptal 4 / iade 5 hariç); tekrar eden = dönemde ≥ 2 satın alma | R1 ile tutarlı | ✅ |
| D41 | Order Explorer: şehir filtresi = **teslimat ili** (`ShipCityId`); tutar = `TotalAmount`; sıralama `OrderDate DESC, OrderId DESC` (benzersiz ikinci anahtar → deterministik sayfalama) | D20, R1; aynı sayfa her zaman aynı satırları verir | ✅ |
| D42 | Ölçüm yöntemi: `sp_executesql` + ortak parametre imzası; değerler `sys.dm_exec_query_stats.last_*`; 1 ısınma + 7 ölçüm; plan ayrı oturumda; sonuç doğrulama ayrı modda | Uygulamayla aynı çağrı yolu; plan toplama süreyi etkilemez | ✅ |
| D43 | Sıcak önbellek ölçümü; `DROPCLEANBUFFERS`/`FREEPROCCACHE` yok, servis yeniden başlatılmaz; **soğuk önbellek kapsam dışı**; SQL Server sürümü F3–F4 boyunca korunur | Kullanıcı kararı (F3); diğer veritabanlarını etkilememek | ✅ |
| D44 | Express paralel plan üretmez (`NoParallelPlansInDesktopOrExpressEdition`) → DOP 1 bir ayar değil sürüm sınırıdır; MAXDOP'a dokunulmaz | Plan XML kanıtı | ✅ (gözlem) |
| D45 | `UPDATE STATISTICS … WITH FULLSCAN` yalnız `ZoeNurAnalyticsDb` 8 tablosunda, aşama A öncesi (01.12.2026) | Kullanıcı onayı; örneklemli istatistikler A'yı adaletsiz kılabilirdi | ✅ |

## F4 — Optimizasyon kararları (02.12.2026)

Ayrıntı: [performance.md](performance.md) §6.4–7.

| # | Karar | Gerekçe | Durum |
|---|---|---|---|
| D46 | Q01'de ciro, sipariş düzeyinde saklanan `Orders.Subtotal` üzerinden toplanır (tanım değişmez: Σ LineTotal) | `Subtotal = Σ LineTotal` her üretimde `07` C07 ile 0 ihlal; kalem JOIN'i ve COUNT DISTINCT kalkar. VERIFY, F3 referansı ve kalem yolundan hesaplanan özgün sorguyla birebir karşılaştırır | ✅ |
| D47 | Q03'te kalem tutarı `LineTotal`'ın tanımıyla hesaplanır: `CAST(Quantity * UnitPrice AS decimal(18,2))` | Hesaplanan kolon columnstore'a alınamaz (hata 35307); sonuç birebir aynı (VERIFY 9/9) | ✅ |
| D48 | **Nihai indeksler:** `IX_Orders_ShipCity_Status_OrderDate` (Q02) · `NCCI_Orders` (Q01, Q04, Q03) · `NCCI_OrderDetails` (Q03). Toplam 96,9 MB | Ölçüm: beş hedefin beşi (F) | ✅ |
| D49 | **Alınmayan indeksler:** `IX_Orders_OrderDate` (columnstore varken kullanılmadı, Q03'ü yavaşlattı) · `IX_OrderDetails_ProductId` (Q03'ü yavaşlattı) · `IX_Orders_CustomerId_OrderDate` (hiç kullanılmadı) | "Fayda sağlamayan indeks nihai mimariye girmez" | ✅ |
| D50 | Columnstore Express'te kullanılır (batch mode, DOP 1) | Express uyumluluğu oluşturma + plan (`ActualExecutionMode=Batch`) ile doğrulandı; segment önbelleği sınırı (~352 MB) içinde | ✅ |
| D51 | Dört SP (`usp_GetDashboardKpis`, `usp_SearchOrders`, `usp_GetTopCategories`, `usp_GetRepeatCustomerRate`): optimize sorgu gövdeleri; dinamik SQL yok; girdi doğrulaması (tarih zorunlu/sıralı/≤ 1.100 gün; PageSize ∈ {25, 50, 100}; PageNumber 1–100.000; Status 1–5) hata kodları 50701–50707; kolon adları DTO ile aynı | SP performans artışı **varsayılmadı**: D ≈ F (ölçüldü). Değeri güvenlik ve sözleşme | ✅ |
| D52 | Uygulama erişimi: rol `app_salespulse_reader` = yalnız 4 SP'de EXECUTE; dbo şemasında INSERT/UPDATE/DELETE/ALTER DENY. Login `salespulse_app` **kullanıcı onayı bekliyor**; şifre yalnız `SALESPULSE_APP_PASSWORD` ortam değişkeninden | En düşük yetki (S3); rol öz-testi 6/6 | 🔵 login onayı |
| D53 | Ölçüm atfı: her ölçümde ilgili `dm_exec_query_stats` kaydının `execution_count`'u tam 1 artmalı (SP'lerde ifade, prosedür nesnesi + etiketle bulunur) | Ölçümün doğru çalıştırmaya ait olduğu kesin | ✅ |
| D54 | `01_schema.sql` "beklenmeyen indeks" kontrolü `IX_%` / `NCCI_%` adlarını dışlar; bunlar `04_indexes.sql`'in sorumluluğundadır | Şema doğrulaması indekslerle de çalışsın | ✅ |

## F5 — DataAccess ve Business kararları (02.12.2026)

Kullanıcı onayları (F5 talimatı): geliştirmede **Windows kimlik doğrulaması**; `salespulse_app` login'i oluşturulmaz (D52, TD14 korunur); Order Explorer'ın gelişmiş filtreleri, toplam sayım ve alternatif sıralama **F8**'de (TD12); mevcut 4 SP kullanılır; uygulama salt okunur.

| # | Karar | Gerekçe | Durum |
|---|---|---|---|
| D55 | **DTO ↔ SP eşlemesi:** DTO'lar SP sonuç kolonlarıyla aynı ad ve sırada `record`; tipler SQL'le birebir (`tinyint`→`byte`/enum, `smallint`→`short`, `datetime2`→`DateTime`, tutar→`decimal`). Dapper önce repository içindeki **nullable satır sınıfına** okur: boş aralıkta NULL dönen toplamlar 0'a çevrilir; tanımsız oranlar (`AverageBasket`, `RepeatRatePct`) `null` kalır; olmaması gereken NULL ya da enum dışı kod `InvalidDataException` verir (sessizce 0 yazılmaz) | SQL metadata'sı toplamları ve hesaplanan `TotalAmount`'u nullable bildirir; Dapper değer tipine NULL'u sessizce varsayılan değer olarak yazabilir. Sözleşme testi DTO'yu `sys.dm_exec_describe_first_result_set_for_object` ile karşılaştırır | ✅ |
| D56 | **Yaşam döngüleri:** `ISqlConnectionFactory` ve `StoredProcedureRunner` Singleton (durumsuz, yalnız ayar tutar); repository'ler ve servisler Scoped. Bağlantı her çağrıda açılıp `await using` ile kapanır | Açık bağlantı saklanmaz (AGENTS §6.5); `ValidateScopes` + `ValidateOnBuild` testle doğrulandı | ✅ |
| D57 | **Doğrulama iki katmanlı:** Business, SP sınırlarının aynısını (`ValidationLimits`) veritabanına gitmeden uygular ve bütün hataları birlikte `RequestValidationException` (alan + kod + Türkçe mesaj) olarak atar. SP'nin 50701–50707 reddi DataAccess'te `StoredProcedureValidationException`'a, Business'ta aynı koda çevrilir ve **sözleşme kayması uyarısı** loglanır. İl için uygulamaya özel kural: 1–81 (`InvalidCity`; SP bilinmeyen ilde boş sonuç döndürür). Diğer DB hataları yutulmaz; API'de (F5b) genel 500 ProblemDetails olur | Geçersiz parametre DB'ye ulaşmaz; SP savunma hattı kalır; kullanıcı mesajında SQL ayrıntısı yok | ✅ |
| D58 | **Sayfa sonucu:** `PagedResult<T>(Items, PageNumber, PageSize)` — toplam sayı yok (SP döndürmüyor, F8). Servis, SP'nin sayfa boyutundan / 10 kategoriden fazla satır döndürmesini sözleşme ihlali sayar | Kırpıp gizlemek yerine hata | ✅ |
| D59 | **Komut zaman aşımı:** `DataAccess:CommandTimeoutSeconds` = 30 (1–300, açılışta doğrulanır) | En yavaş nihai sorgu ~0,25 sn; S8 | ✅ |
| D60 | **Entegrasyon testleri:** bağlantı API User Secrets'tan (ya da ortam değişkeninden); yalnız `ZoeNurAnalyticsDb` kabul edilir; bağlantı yoksa testler **kırmızı** olur (atlanmış/başarılı görünmez). Kategoriler: `Integration` (13) ve `Performance` (1); yalnız birim testleri için `--filter "Category!=Integration&Category!=Performance"` | Sahte başarı yok; test DB'si (90K) referanslarla karışmaz | ✅ |
| D61 | **Veri erişim ölçümü ayrı metriktir:** istemci duvar saati (havuzdan bağlantı + SP + ağ + eşleme), 1 ısınma + 7 ölçüm; SQL benchmark'ıyla (sunucu `dm_exec_query_stats`) aynı tabloda karıştırılmaz | performance.md §8 | ✅ |
| D62 | Roadmap F5 kapsamı daraltıldı: `AnalyticsFilter` yerine ekran ihtiyacına göre `DateRangeRequest` + `OrderSearchRequest`; `ToSqlOrderBy` (kolon sıralaması) ve CSV üreticisi **F8**'e (Order Explorer'ın işi; kullanıcı kararı TD12) | "Kullanılmayacak model oluşturma" (F5 talimatı) | ✅ |

## F5b — API kararları (03.12.2026)

Sözleşme: [api.md](api.md). Kullanıcı onayları (F5b talimatı): uçlar `/api/dashboard/kpis`, `/api/orders`, `/api/sales-intelligence/top-categories`, `/api/sales-intelligence/repeat-customer-rate`; sarmalayıcı yok; boş liste 200; 504 yalnız zaman aşımı anlamında; TD14–TD16 korunur, SQL Server yapılandırması değişmez.

| # | Karar | Gerekçe | Durum |
|---|---|---|---|
| D63 | **Uçlar yalnız GET**, sorgu dizesi camelCase, mevcut istek modelleri `[FromQuery]` ile; yanıt doğrudan DTO / `PagedResult<T>` (sarmalayıcı yok); kod alanları (`status`, `paymentMethod`) sayı | Salt okunur sistem; DTO'lar zaten SP sözleşmesi; WebUI etiketleri kendisi basar | ✅ |
| D64 | **Hata eşleme zinciri:** DataAccess sınıflar (bağlantı açılırken hata → `DataSourceUnavailableException`; sorgu sırasında SqlClient -2 → `DataSourceTimeoutException`; 50701–50707 → `StoredProcedureValidationException`), Business kendi tipine çevirir (`AnalyticsUnavailableException`, `AnalyticsTimeoutException`, `RequestValidationException`), API yalnız Business tiplerini eşler: **400 / 503 / 504**; istemci iptali 499 (gövdesiz); diğer her şey 500. Biçim (model bağlama) hataları da aynı 400 biçiminde, kod `InvalidFormat`; alan adları camelCase | API SQL istemcisini tanımaz (testle korunur); kullanıcı tek biçim görür; 504 yalnız veri kaynağı zaman aşımı | ✅ |
| D65 | `UseExceptionHandler` **her ortamda** (Development dahil) + `UseStatusCodePages`: beklenmeyen hata ayrıntısız 500 ProblemDetails; geliştirici hata sayfası (stack trace) API yanıtına çıkmaz | F5b şartı: stack trace yanıtta yok; Development'ta da testle doğrulandı | ✅ |
| D66 | Controller'larda `[Produces("application/json")]` **kullanılmaz** (sonuç filtresi olarak hata yanıtlarının `application/problem+json` tipini eziyordu); içerik tipi yalnız `ProducesResponseType` meta verisinde | Testte yakalandı (6 test kırmızı) | ✅ |
| D67 | **HTTP testleri yeni paket olmadan:** API, test içinde gerçek Kestrel ile `127.0.0.1:0`'da, uygulamanın kendi `AddApiServices` + `UseApiPipeline` koduyla başlar (`TestApiHost`); `Microsoft.AspNetCore.Mvc.Testing` eklenmedi. Hata senaryoları: Business gerçek, repository test çifti; bağlantı hatası için ulaşılamayan adres (`127.0.0.1,1`); zaman aşımı için 1 sn timeout + `WAITFOR` (salt okunur). SQL Server servisi durdurulmaz | Gerçek HTTP; gereksiz NuGet yok (F5b şartı) | ✅ |
| D68 | **HTTP yanıt süresi ayrı metrik:** istemci gönderimi → gövdenin tamamı okundu; yerel geri döngü HTTP, Production ortamı, 1 ısınma + 7 ölçüm; SQL (F4) ve Dapper (F5) tablolarıyla karıştırılmaz | performance.md §9 | ✅ |
| D69 | API ve Entity'de XML yorum dosyası (Swagger açıklama + örnek); bu iki projede CS1591 (açıklamasız public üye) bastırılır | "0 uyarı" korunur | ✅ |

## F6 — Ön yüz kararları (03.12.2026)

Ayrıntı: [frontend.md](frontend.md). Kullanıcı kararları (F6 talimatı): Stitch onaylı ekranlar D-B + S-B, ortak token D-B; yeni tasarım yok; yerel kütüphaneler, CDN yok; React/Angular/Vue/zorunlu Node.js yok; gerçek veri F7–F9; Git yazma işlemleri kalıcı olarak yalnız kullanıcıda (AGENTS §10); F5b commit'i beklenmeden geliştirme.

| # | Karar | Gerekçe | Durum |
|---|---|---|---|
| D70 | **Token'lar tek merkezde:** D-B'nin Tailwind yapılandırması (49 renk, köşe yarıçapları, Plus Jakarta Sans) `tailwind.config.js`'e birebir kopyalandı. Bileşen sınıf eşlemeleri C#'ta tam metin (`ComponentStyles`); Tailwind `Models/ViewComponents/Navigation` .cs dosyalarını da tarar | Tasarımla birebir; çalışma anında birleştirilen sınıf CSS'ten düşmesin (test: her bileşen sınıfı derlenmiş CSS'te) | ✅ |
| D71 | **Sahte veri yok:** analitik bileşenler F6'da `Pending` durumundadır ve bağlanacakları fazı söyler; değer yalnız `Ready`'de yazılır. Tasarımdaki kişi adı/fotoğrafı, "CANLI VERİ AKIŞI", "Son güncelleme", örnek sayılar alınmadı; sahte telemetri rozeti yerine **gerçek API bağlantı durumu** | Case + AGENTS §6.6; çalışmayan öğe çalışıyor gibi görünmez | ✅ |
| D72 | Kontrast için tek sapma: metin olarak kullanılan `text-outline` (#94a3b8, 2,6:1) yerine `text-on-surface-variant` (#64748b, 4,8:1); kaydırma çubukları gizlenmez | WCAG AA (tarayıcı denetimi: etkin metinlerde 0 ihlal) | ✅ |
| D73 | Onaylı ekranlarda karşılığı olmayan parçalar (yükleniyor/boş/hata durumu, genel çekmece, mobil çekmece, "İçeriğe geç") **D-B token'larıyla** kuruldu; sipariş detay çekmecesinin içeriği (Stitch ekranı onaylı değil) F8'de | Yeni tasarım uydurmadan eksik durumları karşılamak | ✅ |
| D74 | WebUI HTML kodlayıcısı bütün Unicode aralıklarını güvenli sayar (`AddWebEncoders` + `UnicodeRanges.All`): Türkçe harfler `&#x131;` olmaz; `< > & " '` yine kodlanır | Testte bulundu: varsayılan kodlayıcı Türkçe metni sayısal koda çeviriyordu | ✅ |
| D75 | **Tailwind derlemesi:** Standalone CLI v3.4.19, sürüm + SHA-256 sabit (`tools/tailwind/tailwind.ps1`); ikili depoya girmez, **derlenmiş `app.css` girer**; `dotnet build` CLI varsa CSS'i artımlı üretir, yoksa sessizce atlar (0 uyarı) | Node.js/npm yok; CLI olmayan makinede aynı CSS | ✅ |
| D76 | Bootstrap, jQuery, jQuery Validation(+Unobtrusive), şablon `Privacy` sayfası, `_Layout.cshtml.css`, `_ValidationScriptsPartial` **kaldırıldı** | Kullanılmıyorlardı (form yok); tek CSS sistemi | ✅ |
| D77 | Varsayılan sayfa **Genel Bakış** (`/` → Dashboard); API bağlantı kontrolü `/Home` "Sistem Durumu" sayfasında ve her sayfanın kenar çubuğunda (istek başına tek ping). Bileşen kataloğu `/Components` **yalnız Development**. Partial'lar `Views/Partials/` (Stitch rehberi), adla çağrılır. WebUI istek kültürü `tr-TR` | Rehberdeki dizin yapısı; F0.3 kontrolü korunur | ✅ |

## 15.10.2026 hazırlık kararlarının durumu (K1–K10)

| # | Karar | Durum |
|---|---|---|
| K1 | Ad "SalesPulse" | ⛔ → D1 (ürün adı olarak korundu) |
| K2 | 4 katman | ⛔ → D5 (+ API) |
| K3 | Katman başına `Add…Services()` extension | ✅ |
| K4 | Veri üretimi T-SQL (set tabanlı) | 🔵 F2 |
| K5 | Chart.js 4.4.1 | 🔵 F6–F7 |
| K6 | Yüzey A (açık zemin + beyaz kart) ve prototip token'ları | ⛔ → D2 / R2 (açık zemin + beyaz kart ilkesi korunur) |
| K7 | Diğer sayfaların tasarımını Claude türetir | ⛔ → D2 (Stitch'te hazır) |
| K8 | İndekslerden **önce** ilk ölçüm | ✅ → [performance.md](performance.md) |
| K9 | Hoca şablon vermiyor, sıfırdan | ✅ |
| K10 | .NET 8 + ASP.NET Core MVC | ✅ → D10 |

## Paket sürümleri

| Proje | Paket | Sürüm | Not |
|---|---|---|---|
| DataAccess | Dapper | 2.1.100 | net8.0 hedefi var |
| DataAccess | Microsoft.Data.SqlClient | 7.1.2 | 8.0.0 net8'i doğrudan hedeflemiyor |
| API | Swashbuckle.AspNetCore | 10.3.1 | 11.x yalnız net10+ |
| Tests | Microsoft.NET.Test.Sdk | 18.12.0 | |
| Tests | xunit | 2.9.3 | NuGet'te "Legacy" (TD4) |
| Tests | xunit.runner.visualstudio | 3.1.5 | xUnit v2 uyumlu |

Güvenlik taraması (01.12.2026, doğrudan + geçişli): açık yok.

## Çalışma ortamı (01.12.2026)

Windows 11 Home · Visual Studio 2022 Community, MSBuild 17.14.40 · .NET SDK 9.0.313 (yüklü: 9.0.301, 9.0.313, 10.0.103) · runtime Microsoft.NETCore.App / AspNetCore.App 8.0.26 · SQL Server Express `MEHMET\SQLEXPRESS` · HTTPS geliştirme sertifikası güvenilir (geçerlilik 06.03.2027).

## Teknik borç

| # | Borç | Etki | Planlanan çözüm |
|---|---|---|---|
| TD1 | **.NET 8 desteği 10.11.2026'da bitti** | Güvenlik yaması yok | Yayın öncesi TD3 |
| TD2 | **SDK 9.0.313 desteği bitti** | Derleme aracı yaması yok | TD3 ile birlikte |
| TD3 | **.NET 10 LTS geçişi** yayın öncesi değerlendirilecek | VS 2026 / MSBuild 18 gerektirir | Akademi teslimi sonrası karar |
| TD4 | xUnit v2 (2.9.3) "Legacy"; önerilen `xunit.v3` | Yeni özellik yok | Ayrı karar |
| TD5 | SQL Server Express: veri dosyası 10 GB, tampon ~1,4 GB | Ölçümler makineye bağlı; sıcak önbellekte fiziksel okuma 0 | Soğuk ölçüm protokolü + README'de belirtme |
| TD6 | Eski `Zoe_Nur_Tech/` ve `Zoe_Nur_Analytics.sln` geçici olarak korunuyor | Karışıklık riski | Kullanıcı kararıyla kaldırılacak |
| TD7 | Razor Türkçe karakterleri HTML varlığına çeviriyor (`&#x11F;`) | Yalnız kaynak okunurluğu | F6: `WebEncoderOptions` |
| TD8 | Bağlantı cümlesinde `TrustServerCertificate=True` | Yalnız yerel geliştirme için kabul edilebilir | Yayın öncesi geçerli sertifika |
| TD9 | WebUI hâlâ şablon Bootstrap/jQuery içeriyor | Ölü bağımlılık | F6'da Tailwind ile değişir |
| TD10 | SQL Server 2022 Express **RTM** (16.0.1000.6), kümülatif güncelleme (CU) uygulanmamış | Bilinen hata ve güvenlik düzeltmeleri yok | **F3–F4 boyunca bilinçli olarak korunur** (ölçüm karşılaştırılabilirliği). F4 sonrası bakım: aday CU28 (KB5125472, 16.0.4325.4) veya GDR (KB5132747, 16.0.1220.3) — yedek + doğrulama planı F3.0 raporunda |
| TD12 | `usp_SearchOrders` şimdilik il ve durumu **zorunlu** alır, sıralama sabittir; Order Explorer'ın isteğe bağlı filtreleri (müşteri arama, tutar), kolon sıralaması (beyaz liste) ve toplam kayıt sayısı F8'de eklenecek | Ölçülen sorguyla birebir sözleşme | F8: isteğe bağlı filtrelerde "catch-all" plan sorunu ölçülerek tasarlanır |
| TD14 | `08_app_login.sql` `CreateLogin=1` yolu şifreyi sqlcmd değişkeniyle SQL metnine yerleştirir; metin plan önbelleğine/Query Store'a düşebilir | Login oluşturulursa şifre sızıntısı riski (henüz login oluşturulmadı) | Onaydan önce yöntem değişecek: login'i şifre metne girmeden (ör. SSMS "New Login" veya `CREATE LOGIN` tek seferlik, önbelleğe alınmayan oturumda) oluşturmak; script yalnız kullanıcı + rol üyeliğini yapar |
| TD13 | Q02 nihai planında `MemoryGrantWarning` (küçük fazla bellek tahsisi; columnstore sonrası batch sort) | Mutlak etki ~1 ms | İzlenir |
| TD15 | 🔴 **Parameter sniffing:** SP planı, plan önbelleğine ilk giren çağrının tarih aralığına göre derlenir. Kanıt (F5): önbellek boşken önce 2021 (boş aralık) çağrısı → plan `ParameterCompiledValue='2021-01-01'`, Nested Loops; ardından 2025 aralığı **8.112 / 7.515 ms** (doğru planla 221–235 ms). Tam test paketinde (boş ya da ters aralıklı bir test önce koştuğunda; ters aralıkta SP hata verse de plan o parametrelerle derlenir) Q01 543 ms, Q03 7.540 ms (medyan) | Dar ya da boş aralıkla açılan ekran, sonraki bütün kullanıcıların raporlarını ×30 yavaşlatabilir; TD16 bunu sık tetikler | **Onay bekliyor.** Öneri: ilgili SP ifadelerine `OPTION (RECOMPILE)` (derleme maliyeti ölçülerek) ya da `OPTIMIZE FOR UNKNOWN`; iki seçenek 06 protokolüyle ölçülüp karar verilir. Kanıt: [F5_sniffing_probe.txt](perf/results/F5_sniffing_probe.txt) |
| TD16 | `ZoeNurAnalyticsDb`'de **`AUTO_CLOSE = ON`** (Express varsayılanı). Son bağlantı kapanınca veritabanı kapanır; plan önbelleği ve tampon sayfaları atılır. SQL hata günlüğü: 01.12 22:36 – 02.12 02:46 arası **138** "Starting up database" | Boşta kalan uygulamada ilk istek soğuk (F5 entegrasyon çalışmasında ilk Q03 ~8 sn); planlar sık yeniden derlenir (TD15) | **Onay bekliyor:** `ALTER DATABASE ZoeNurAnalyticsDb SET AUTO_CLOSE OFF` (veri değişmez; veritabanı ayarı). F3/F4 ölçümleri etkilenmedi: her vaka aynı oturumda ısınmayla başladı |
| TD11 | Model sınırlamaları: ücretsiz kargo oranı %80,8 (ortalama sepet eşiğin çok üstünde) · en yüksek %10 müşterinin ciro payı %78,3 (yoğunlaşma yüksek) | Raporlarda bu oranlar gerçek pazar davranışı gibi yorumlanmamalı | Veri yeniden üretilmez (kullanıcı kararı F3); [data-generation.md](data-generation.md) §6 |
