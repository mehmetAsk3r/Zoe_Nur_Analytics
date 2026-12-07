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
| R11 | Teslimat oranı: **Başarılı Tamamlanma Oranı = Teslim Edildi ÷ (Teslim Edildi + İade + İptal)**; Hazırlanıyor/Kargoda paydada yok; payda 0 → "—" | F8 | ✅ F8: usp_ExploreOrdersSummary sayıları + Business (1 hane, yarıyı yukarı); payda 0 → 
ull, KPI boş durum (sayı uydurulmaz) |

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
| D28 | Tablolar arası kurallar (Σ kalem = ara toplam, ödeme = toplam, durum eşleşmesi) trigger ile değil, her üretimden sonra `07_consistency_checks.sql` ile doğrulanır | Trigger toplu üretimi yavaşlatır; veri değişmez | ✅ (script F2) |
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

Kullanıcı onayları (F5 talimatı): geliştirmede **Windows kimlik doğrulaması**; `salespulse_app` login'i oluşturulmaz (D52, TD14 korunur); Order Explorer'ın gelişmiş filtreleri, toplam sayım ve alternatif sıralama **F8**'de (TD12); mevcut 4 SP kullanılır; uygulama veri değiştirmez.

| # | Karar | Gerekçe | Durum |
|---|---|---|---|
| D55 | **DTO ↔ SP eşlemesi:** DTO'lar SP sonuç kolonlarıyla aynı ad ve sırada `record`; tipler SQL'le birebir (`tinyint`→`byte`/enum, `smallint`→`short`, `datetime2`→`DateTime`, tutar→`decimal`). Dapper önce repository içindeki **nullable satır sınıfına** okur: boş aralıkta NULL dönen toplamlar 0'a çevrilir; tanımsız oranlar (`AverageBasket`, `RepeatRatePct`) `null` kalır; olmaması gereken NULL ya da enum dışı kod `InvalidDataException` verir (sessizce 0 yazılmaz) | SQL metadata'sı toplamları ve hesaplanan `TotalAmount`'u nullable bildirir; Dapper değer tipine NULL'u sessizce varsayılan değer olarak yazabilir. Sözleşme testi DTO'yu `sys.dm_exec_describe_first_result_set_for_object` ile karşılaştırır | ✅ |
| D56 | **Yaşam döngüleri:** `ISqlConnectionFactory` ve `StoredProcedureRunner` Singleton (durumsuz, yalnız ayar tutar); repository'ler ve servisler Scoped. Bağlantı her çağrıda açılıp `await using` ile kapanır | Açık bağlantı saklanmaz (AGENTS §6.5); `ValidateScopes` + `ValidateOnBuild` testle doğrulandı | ✅ |
| D57 | **Doğrulama iki katmanlı:** Business, SP sınırlarının aynısını (`ValidationLimits`) veritabanına gitmeden uygular ve bütün hataları birlikte `RequestValidationException` (alan + kod + Türkçe mesaj) olarak atar. SP'nin 50701–50707 reddi DataAccess'te `StoredProcedureValidationException`'a, Business'ta aynı koda çevrilir ve **sözleşme kayması uyarısı** loglanır. İl için uygulamaya özel kural: 1–81 (`InvalidCity`; SP bilinmeyen ilde boş sonuç döndürür). Diğer DB hataları yutulmaz; API'de (F5b) genel 500 ProblemDetails olur | Geçersiz parametre DB'ye ulaşmaz; SP savunma hattı kalır; kullanıcı mesajında SQL ayrıntısı yok | ✅ |
| D58 | **Sayfa sonucu:** `PagedResult<T>(Items, PageNumber, PageSize)` — toplam sayı yok (SP döndürmüyor). **F8:** Order Explorer kendi sözleşmesini kullanır (OrderExplorePage: TotalCount + TotalPages + özet, D106); PagedResult ve GET /api/orders değişmedi. Servis, SP'nin sayfa boyutundan / 10 kategoriden fazla satır döndürmesini sözleşme ihlali sayar | Kırpıp gizlemek yerine hata | ✅ |
| D59 | **Komut zaman aşımı:** `DataAccess:CommandTimeoutSeconds` = 30 (1–300, açılışta doğrulanır) | En yavaş nihai sorgu ~0,25 sn; S8 | ✅ |
| D60 | **Entegrasyon testleri:** bağlantı API User Secrets'tan (ya da ortam değişkeninden); yalnız `ZoeNurAnalyticsDb` kabul edilir; bağlantı yoksa testler **kırmızı** olur (atlanmış/başarılı görünmez). Kategoriler: `Integration` (13) ve `Performance` (1); yalnız birim testleri için `--filter "Category!=Integration&Category!=Performance"` | Sahte başarı yok; test DB'si (90K) referanslarla karışmaz | ✅ |
| D61 | **Veri erişim ölçümü ayrı metriktir:** istemci duvar saati (havuzdan bağlantı + SP + ağ + eşleme), 1 ısınma + 7 ölçüm; SQL benchmark'ıyla (sunucu `dm_exec_query_stats`) aynı tabloda karıştırılmaz | performance.md §8 | ✅ |
| D62 | Roadmap F5 kapsamı daraltıldı: `AnalyticsFilter` yerine ekran ihtiyacına göre `DateRangeRequest` + `OrderSearchRequest`; `ToSqlOrderBy` (kolon sıralaması) ve CSV üreticisi **F8**'e (Order Explorer'ın işi; kullanıcı kararı TD12) | "Kullanılmayacak model oluşturma" (F5 talimatı) | ✅ |

## F5b — API kararları (03.12.2026)

Sözleşme: [api.md](api.md). Kullanıcı onayları (F5b talimatı): uçlar `/api/dashboard/kpis`, `/api/orders`, `/api/sales-intelligence/top-categories`, `/api/sales-intelligence/repeat-customer-rate`; sarmalayıcı yok; boş liste 200; 504 yalnız zaman aşımı anlamında; TD14–TD16 korunur, SQL Server yapılandırması değişmez.

| # | Karar | Gerekçe | Durum |
|---|---|---|---|
| D63 | **Uçlar yalnız GET**, sorgu dizesi camelCase, mevcut istek modelleri `[FromQuery]` ile; yanıt doğrudan DTO / `PagedResult<T>` (sarmalayıcı yok); kod alanları (`status`, `paymentMethod`) sayı | Sistem yalnızca raporlama yapar; DTO'lar zaten SP sözleşmesi; WebUI etiketleri kendisi basar | ✅ |
| D64 | **Hata eşleme zinciri:** DataAccess sınıflar (bağlantı açılırken hata → `DataSourceUnavailableException`; sorgu sırasında SqlClient -2 → `DataSourceTimeoutException`; 50701–50707 → `StoredProcedureValidationException`), Business kendi tipine çevirir (`AnalyticsUnavailableException`, `AnalyticsTimeoutException`, `RequestValidationException`), API yalnız Business tiplerini eşler: **400 / 503 / 504**; istemci iptali 499 (gövdesiz); diğer her şey 500. Biçim (model bağlama) hataları da aynı 400 biçiminde, kod `InvalidFormat`; alan adları camelCase | API SQL istemcisini tanımaz (testle korunur); kullanıcı tek biçim görür; 504 yalnız veri kaynağı zaman aşımı | ✅ |
| D65 | `UseExceptionHandler` **her ortamda** (Development dahil) + `UseStatusCodePages`: beklenmeyen hata ayrıntısız 500 ProblemDetails; geliştirici hata sayfası (stack trace) API yanıtına çıkmaz | F5b şartı: stack trace yanıtta yok; Development'ta da testle doğrulandı | ✅ |
| D66 | Controller'larda `[Produces("application/json")]` **kullanılmaz** (sonuç filtresi olarak hata yanıtlarının `application/problem+json` tipini eziyordu); içerik tipi yalnız `ProducesResponseType` meta verisinde | Testte yakalandı (6 test kırmızı) | ✅ |
| D67 | **HTTP testleri yeni paket olmadan:** API, test içinde gerçek Kestrel ile `127.0.0.1:0`'da, uygulamanın kendi `AddApiServices` + `UseApiPipeline` koduyla başlar (`TestApiHost`); `Microsoft.AspNetCore.Mvc.Testing` eklenmedi. Hata senaryoları: Business gerçek, repository test çifti; bağlantı hatası için ulaşılamayan adres (`127.0.0.1,1`); zaman aşımı için 1 sn timeout + `WAITFOR` (veri değiştirmeyen). SQL Server servisi durdurulmaz | Gerçek HTTP; gereksiz NuGet yok (F5b şartı) | ✅ |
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

## F6.2 — Performans kararları (04.12.2026)

Kullanıcı onayı: F6.2 talimatı (TD15 ve TD16 önerileri koşullu onaylandı). Kanıt: [performance.md](performance.md) §11.

| # | Karar | Gerekçe | Durum |
|---|---|---|---|
| D78 | **TD15:** `usp_GetDashboardKpis`, `usp_GetTopCategories`, `usp_GetRepeatCustomerRate` ana SELECT'ine yalnız `OPTION (OPTIMIZE FOR UNKNOWN)`. `usp_SearchOrders` **değişmedi**. Parametre, sonuç kolonu, iş kuralı, 50701–50703 kodları ve EXECUTE izinleri aynı; tanım farkı her prosedürde yalnız bu satır | Plan artık ilk çağrının aralığına bağlı değil (her derleme aralığında tek plan hash'i). Boş aralık önce gelince Q03 365 gün 7.547 → 214 ms; RECOMPILE'a göre derleme maliyeti yok, plan izlenebilir. Q02'de ipucu sayfa 1000'i kötüleştiriyordu (F6.1) | ✅ (F6.2) |
| D79 | **TD16:** yalnız `ZoeNurAnalyticsDb` için `AUTO_CLOSE OFF` (`ROLLBACK IMMEDIATE` yok, oturum kesilmedi, servis yeniden başlatılmadı). Temiz kurulum `01_schema.sql` aynı ayarı yalnız bu veritabanı için uygular; **test veritabanı `AUTO_CLOSE ON` kalır** (onay kapsamı dışında) | Boşta kalan uygulamada DB kapanıp plan önbelleği ve sayfalar atılıyordu (soğuk açılış +~50 ms, ilk sorgu ×2, her seferinde yeniden derleme) | ✅ (F6.2) |
| D80 | **Bağımsız geri dönüş:** değişiklik öncesi dört tanım canlı veritabanından birebir okunup `database/rollback/F62_rollback_procedures.sql`'e gömüldü (her tanımın SHA-256'sı, `VERIFY` modu transaction içinde dener ve geri alır); AUTO_CLOSE için `F62_rollback_auto_close.sql`. İkisi de `Approved=YES` olmadan durur | `05_procedures.sql` güncellendiği için eski tanımların kaynağı olamaz (F6.2 talimatı §3) | ✅ (F6.2) |
| D81 | **F7 tarih filtresi önerisi** (F7'de onaylandı ve uygulandı → D84): hazır aralıklar ("Son 7/30/90/365 gün", "Tüm veri") **takvimin bugününe değil, verinin son tarihine** sabitlenir; son tarih veritabanından okunur (`MAX(OrderDate)`, bugün 30.11.2026) ve ekranda yazılır ("Veri 30.11.2026'ya kadar"). Kullanıcının seçtiği özel aralık verinin dışına taşarsa kısmi/boş olduğu açıkça söylenir; sahte veri üretilmez, tarih kullanıcıdan habersiz kaydırılmaz | Bugün 04.12.2026; takvime göre "bugün" ve "son 7 gün" **boş** (01–04.12) ya da **kısmi** (28.11–04.12'de yalnız 3 gün veri) döner. F6.2 bu boş aralığın TD15'i tetiklediğini gösterdi; ipucu sonrası performans riski yok, risk yanlış anlaşılan boş ekran | ✅ (F7, D84) |
| D82 | Ölçüm ortamı kuralı: performans ölçümünden önce güç durumu kaydedilir (`Win32_Battery.BatteryStatus`, 2 = şarjda). Pilde alınan süreler hedeflerle karşılaştırılmaz | F6.1 pilde ölçüldü → süreler F4'ün ~2,2 katı; F6.2 şarjda yeniden ölçüldü | ✅ |

## F7 — Genel Bakış ve marka kararları (04.12.2026)

Kullanıcı onayı: F7 talimatı (marka kimliği, D81 tarih filtresi, yeni SP/endpoint izni; yeni indeks ve sunucu ayarı ayrıca onaya bağlı — **ikisine de gerek olmadı**). Kanıt: [performance.md](performance.md) §12 · [frontend.md](frontend.md) · [api.md](api.md).

| # | Karar | Gerekçe | Durum |
|---|---|---|---|
| D83 | **Ürün markası Zonurix:** ürün adı "Zonurix Analytics", açıklama "E-Commerce Analytics Platform", slogan "Intelligence Through Data". Tek kaynak `WebUI/Branding/ProductBrand.cs` (kenar çubuğu, üst çubuk kırıntısı, `<title>`, meta açıklama); Swagger başlığı "Zonurix Analytics API". **Teknik adlar değişmedi** (çözüm, projeler, ad alanları, veritabanı, klasörler, SQL nesneleri ve rolü `app_salespulse_reader`, API yolları). Simge F6'daki D-B işareti olarak kaldı; **nihai logo kullanıcı kararı**. Geçmiş faz raporları ve ölçüm kanıtları değiştirilmedi (içlerindeki "SalesPulse" o günün adıdır) | F7 talimatı §1; yeniden adlandırma riski (bağlantı cümlesi, rol, betikler) olmadan görünür marka | ✅ |
| D84 | **D81 uygulandı:** hazır aralıklar (Bugün, Son 7/30/90/365 gün, Bu Yıl, Tüm Veri) veritabanındaki son sipariş gününe göre (`usp_GetDataCoverage` → 30.11.2026); "Bugün" = veri tarihi ve ekranda yazılır; varsayılan **Bu Yıl (YTD)** (D-B'de seçili sekme). Özel aralık **hiç değiştirilmez**, kapsam dışı/kısmi kısım açıklanır; ters, eksik ya da 1.100 günü aşan aralıkta hiçbir rapor çağrısı yapılmaz. Kapsam yanıtı WebUI'de 10 dk önbellekte (yalnız başarı). Sözleşme tek: `?range=…&start=…&end=…` (GET); bütün bileşenler aynı aralığı alır | Statik sentetik veri; takvime göre "bugün" boş dönerdi (D81 gerekçesi) | ✅ |
| D85 | **Aylık trend penceresi:** seçili aralığın **bitiş ayı dahil son 12 takvim ayı** (Business `SalesTrendWindow`); seçimle kesişen aylar koyu, diğerleri soluk; bitiş ayın son günü değilse son ay "kısmi" (*). Veri olmayan aylar sıfırla doldurulmaz | KPI ve tablolar seçili aralığın tamamını, trend o aralığın sonuna kadarki yılı anlatır; "Bugün" seçiliyken bile anlamlı | ✅ |
| D86 | **Yüzde değişim yalnız gerçek önceki dönemle:** aynı uzunlukta, hemen önceki günler; seçili aralık ve önceki dönem **tamamen** veri kapsamındaysa ve önceki değer 0 değilse. Aksi hâlde oran yazılmaz, nedeni şeritte söylenir. Yuvarlama 1 ondalık, `AwayFromZero` | Kapsam dışı günlerin "0"ı veri yokluğudur: test bunu yakaladı (Aralık 2026 seçilince sahte "−%100" çıkıyordu) | ✅ |
| D87 | **Yeni veri kaynakları:** 5 SP (`database/09_dashboard_procedures.sql`, yeniden çalıştırılabilir, `SelfTest=1`): veri kapsamı, aylık trend, ilk 10 il, durum dağılımı (her zaman 5 satır), ilk 10 ürün. Hepsi 50701–50703 doğrulaması + `OPTIMIZE FOR UNKNOWN` (D78 dersi); EXECUTE yalnız mevcut `app_salespulse_reader` rolüne; yeni login yok; tablo/şema/kayıt değişmedi; mevcut 4 SP'ye dokunulmadı. **Yeni indeks yok:** il sorgusu mevcut indekslerle 365 günde ~200 ms (indeks ipucuyla 155 ms; kazanç onay istemeye değmedi) | F7 talimatı §6; toplama SQL'de | ✅ |
| D88 | **KPI alt satırları (D-B'deki yerler, gerçek veriyle):** Toplam Sipariş → teslim edilen sipariş (durum dağılımından) · Toplam Ciro → günlük ortalama (aralığın veri kapsamındaki gün sayısına bölünür) · Toplam Müşteri → tekrar alışveriş oranı (mevcut uç) · AOV → ciroya giren sipariş. Ortalama sepet tanımsızsa kart **Boş** (uydurulmaz); gerçek sıfır "0" yazılır | Tasarımdaki alt satırların hiçbiri sahte metin değil; yeni sorgu gerekmedi | ✅ |
| D89 | **Ürün tablosu ciroya göre sıralanır;** D-B'deki "Durum (Stokta)" kolonu yerine **"Ciro Payı"** (stok verisi yok, R3). "Tüm Listeyi Gör" konmadı (Ürün Performansı sayfası kapsamda yok). Sipariş durumu donut'u bütün durumları (iptal/iade dahil) toplam siparişe göre gösterir; renkler D-B | Stitch başlığı "Satış Adedi & Ciro"; ciro asıl ölçüt (R1) | ✅ |
| D90 | **Veri akışı sunucu tarafında:** WebUI controller → `DashboardPageService` → Typed HttpClient (`IDashboardApiClient`) → API. Uçlar **paralel** çağrılır, her biri kendi durumunu taşır (biri düşerse diğerleri görünür); aynı uç aynı aralıkla iki kez çağrılmaz. Tarayıcı API'yi görmez (CORS yok, JS'den veri isteği yok); grafik yapılandırması Razor ile **kodlanmış** öznitelikte | Mevcut mimari (D-WebUI → API); güvenlik yüzeyi küçük; JS kapalıyken de sayılar okunur | ✅ |
| D91 | **Bileşen durumları:** Yükleniyor · Hazır · Boş · Hata · **Bağlantı yok** (API kapalı / 503) · **Zaman aşımı** (HttpClient / 504) — her biri ayrı görünüm ve `data-state`. Yükleniyor: filtre değişip yeni sayfa beklenirken `aria-busy` katmanı (app.js); sunucu çizimi asla "busy" değildir. API kapalıyken sayfa 200 döner, hiçbir sayı yazılmaz | F7 talimatı §9 | ✅ |
| D92 | Kapsam dışı/sonraki faz öğeleri **görünür ama pasif ve etiketli:** "Harita Detayı" → Pasif (R10), "Raporu Dışa Aktar" → Yakında (F8) → **F8'de Pasif** (D116). Çoklu site (V2) ve AI (V3) için hiçbir şey eklenmedi; filtre sözleşmesine ileride bir `site` parametresi eklenebilir (D84 tek sözleşme) | AGENTS §6.6; F7 §14 | ✅ |

## F7.1 — Global Motion Design System kararları (04.12.2026)

Kullanıcı onayı: F7.1 talimatı (backend, SQL, API sözleşmesi, finansal hesaplar ve tarih kuralları **değişmez**; yeni npm/CDN/NuGet yok; Git yazma yok). Kanıt: [design/MOTION_SYSTEM.md](design/MOTION_SYSTEM.md) · [performance.md](performance.md) §13 · [ui/f7.1/visual-validation-report.md](ui/f7.1/visual-validation-report.md).

| # | Karar | Gerekçe | Durum |
|---|---|---|---|
| D93 | **Tek hareket sistemi:** CSS token'ları (`Styles/motion/motion-tokens.css`) tek kaynak; Tailwind varsayılan geçişi ve JS (`ZN.motion.ms`) aynı token'ı okur. 4 CSS dosyası `app.css`'e `@import` edilir (Standalone CLI içe alır), `@layer` dışında (silinmez). 5 JS modülü + motor, sabit yükleme sırası; sayfaya özel animasyon kodu yok | Talimat §5–6; süre/eğri tek yerden değişir | ✅ |
| D94 | **Dinleyici yalnız motor üzerinden:** `M.register(ad, fn)` + `M.bind(anahtar, …)` (anahtarlı `AbortController`, ikinci bağlama yok). Sonradan yüklenen betik (`chart-setup.js`) de modül olarak kaydolur ve `M.init()` çağırır. Tarayıcıda `init` ×2 → 17, `teardown` → 0, `init` → 17 | Tarayıcı doğrulaması doğrudan `bind`'ın `teardown` sonrası kaybolduğunu yakaladı (13/17) | ✅ |
| D95 | **SPA yok; sayfa geçişi View Transitions (çok sayfalı) ile aşamalı iyileştirme.** Kenar çubuğu/üst çubuk sabit, `<main>` geçer, aktif gösterge ve seçili hap aynı adla kayar. Destek yoksa normal gezinme; geri/ileri tarayıcının | Talimat §8; React/Angular ve istemci yönlendirmesi yasak | ✅ |
| D96 | **Kabuk tercihleri çerezde, sunucu okur:** `zn-sidebar=compact`, `zn-motion=reduce` → `ShellPreferences` → `<html>` sınıfı ve düğmelerin `aria-expanded`/`aria-pressed` değerleri **ilk çizimde**. Çerezler yalnız görünüm tercihidir (kimlik/kişisel veri yok) | localStorage ilk çizimde okunamaz → titreme; ekran okuyucu yanlış durumu duyardı (doğrulama yakaladı) | ✅ |
| D97 | **KPI sayacı içerik değildir:** değer sunucuda biçimlenir; sayaç yalnız ara kareleri çizer, son kare **sunucunun metni**. Görünen sayı `aria-hidden` + `sr-only` gerçek değer. Değer değişmez kültürde öznitelikte (`CountAttributes`). Filtre değişince **önceki gerçek değerden** sayar (`sessionStorage`). Ready dışı durumda sayaç yok. JS gelmezse değer en geç 1,2 sn'de görünür | Talimat §10; sahte sayı animasyonu yasak | ✅ |
| D98 | **Grafik:** Chart.js varsayılanları **alan alan** değiştirilir (nesneyi değiştirmek Chart.js'i bozdu: "this._fn is not a function"); hareketi azaltta `animation:false`; aynı sayfa + aynı etiketse önceki veriden geçiş; çizim ilk boyamadan sonraki görevde; eski nesne `destroy()`; < 520 px tuvalde eksen başlıkları gizli (F7'deki 390 px çakışması) | Ölçüm (§13.3) ve talimat §11 | ✅ |
| D99 | **Hareketi azalt iki yoldan:** sistem tercihi (CSS medya sorgusu, kullanıcı düğmesi pasif) ve uygulama düğmesi (çerez). İkisinde de token'lar ~0, `!important` sıfırlama, sayfa geçişi kapalı, sayaç/grafik hemen son hâl. Hafif mod (≤ 2 çekirdek / `saveData`) ve mobil (≤ 639 px) yalnız hareket **açıkken** kısaltır | Talimat §20; mobil/hafif kurallarının azaltmayı ezmesi bulundu ve kapsamlandı | ✅ |
| D100 | **Katman güvenliği:** çekmece/modal açılırken `<body>`'ye taşınır | `<main>`'in `view-transition-name`'i yığılma bağlamı açıyor; z-70 çekmece kenar çubuğunun altında kalıyordu (gerçek tarayıcıda yakalandı) | ✅ |
| D101 | **Yerleşim kararlılığı:** Material Symbols kutusu 1em × 1em, grafik tuvali sabit kaplı → CLS 0,34 → 0. Yükleniyor örtüsü 120 ms gecikmeli (kısa istekte titreme yok). Kenar çubuğu **genişlik** ile canlanır (içerik doğru genişlikte kalsın) — 120 Hz'de %16–29 kare kaybı ölçüldü, TD19 | Ölçüm (§13) | ✅ |
| D102 | **Tıklanabilirlik dürüst:** tıklanmayan kart `zn-card` (yükselmez, el imleci yok), tıklanan `zn-card-interactive`; dokunmatikte hover efekti kapalı. Hata/Bağlantı yok/Zaman aşımı'nda "Tekrar dene" (aynı adres, gerçek istek); **Boş hata değildir**, tekrar dene yok | Talimat §13–14 | ✅ |
| D103 | **LCP bedeli kabul edildi:** bölümler `opacity:0`'dan girdiği için Genel Bakış LCP'si ön yüz payında ~+200 ms (98 → 282–336 ms). 0,01 opaklık gibi ölçüt hilesi yapılmadı; gerekirse giriş süresi token'dan kısaltılır | Ölçüm dürüstlüğü (talimat §21) | ✅ kabul |
| D104 | **Bu kurallar F8 ve F9 için bağlayıcı** ([AGENTS.md](../AGENTS.md) §13): yeni ekran token/sınıf/`data-zn-*` ile yapılır ve tarayıcı doğrulamasından geçer. Logo ve marka renkleri değişmedi (D83 kullanıcı kararı) | Talimat §18 | ✅ |

## F8 — Sipariş Yönetimi (Order Explorer) kararları (04.12.2026)

Kullanıcı onayı: F8 talimatı (yeni SQL login yok, veri/tablo şeması/sunucu ayarı değişmez, genel önbellek temizlenmez, yeni indeks gerekirse önce onay; Git yazma yok). **Yeni indeks ve şema değişikliği gerekmedi.** Kanıt: [performance.md](performance.md) §14 · [perf/results/F8_sql_summary.csv](perf/results/F8_sql_summary.csv) · [ui/f8/browser-validation.json](ui/f8/browser-validation.json).

| # | Karar | Gerekçe | Durum |
|---|---|---|---|
| D105 | **Filtrenin tek tanımı** satır içi tablo fonksiyonu `dbo.ufn_FilterOrders`; sayfa, özet ve CSV prosedürleri aynı fonksiyonu çağırır. İsteğe bağlı filtreler "catch-all" + `OPTION (RECOMPILE)` (parametre gömme): her çağrı yalnız verilen filtrelerin planını alır. **Dinamik SQL yok**; sıralama kolonu/yönü beyaz listeden **sayı kodu** (`@SortBy` 1–4, `@SortDesc`), kullanıcı metni `ORDER BY`'a girmez | Üç ekran parçası aynı satırları saysın (CSV = liste = özet); TD12'nin "catch-all plan sorunu" RECOMPILE ile ölçülerek kapatıldı (derleme süresi ölçümün içinde) | ✅ |
| D106 | **Arama türü metinden:** `ZN-` → sipariş no öneki, `CUST-` → müşteri no öneki (yalnız `[A-Z0-9-]`, ≥ 3), diğer → müşteri adında "içerir" (≥ 2, `\ % _ [` kaçışlı, `ESCAPE '\'`). **Liste = iki prosedür** (`usp_ExploreOrders` sayfa + `usp_ExploreOrdersSummary` toplam/özet) API'de paralel; tek uç `GET /api/orders/explore` | Tek arama kutusu (tasarım); `COUNT(*) OVER()` sayfaya eklenince her sayfada bütün pencere sayılıyordu — özet ayrı ve her filtre için bir kez | ✅ |
| D107 | **Tarih penceresi → anahtar aralığı:** tarihteki en küçük/büyük `OrderId` columnstore'dan (`NCCI_Orders`, satır grubu eleme) okunur ve filtreye **ek** koşul olur; sonuç değişmez, okunacak bölge daralır. Pencere boşsa çelişkili aralık (1 > 0) → tablo okunmaz | İlk sayfa (365 gün) 193 → 10 ms, 31.903 → 3.683 okuma; boş aralık 218 → 3 ms (V1 → son, sonuç birebir) | ✅ |
| D108 | **Tarih sıralaması fiziksel olarak `OrderId`:** veride `OrderDate`, `OrderId` ile azalmayan (ölçüldü: 0 ters sıra) → sıra `(OrderDate, OrderId)` ile **birebir** aynı, kümelenmiş indeks TOP ile okunur. Değişmez kurulum betiğinde denetlenir (bozuksa **50713** ile durur) ve entegrasyon testiyle korunur. **Kapsam (F8.2-A, 05.12.2026):** bu, **yalnız mevcut sentetik verinin** bir özelliğidir (`02_seed.sql` siparişleri tarih sırasıyla numaralar); `OrderId` IDENTITY değildir ve hiçbir kısıt/tetikleyici sırayı **zorlamaz**. Geriye tarihli bir sipariş yazılırsa tarih sıralaması sessizce yanlış olur — bu yüzden kapı **hiçbir nesneye dokunmadan önce** çalışır; başarısız kurulumda mevcut fonksiyon, prosedürler ve izinler korunur (`10_d108_gate_failure_test.sql` ile kanıtlandı) | Sayfa 1000: 361 → 16 ms. Veri yeniden üretilir ya da yeni sipariş yazılırsa betik yeniden çalıştırılır (kapı denetler); gerçek veri akışında D108 yeniden tasarlanmalıdır | ✅ |
| D109 | **Müşteri adı aramasında satır hedefi kapalı** (`DISABLE_OPTIMIZER_ROWGOAL`) | "İçerir" kalıbının seçiciliği tahmin edilemez; eşleşmeyen isimde iç içe döngü bütün pencereyi geziyordu (1,4 sn · 2,2 M okuma) → 82 ms · 4.756 okuma | ✅ |
| D110 | **İl listesi WebUI'de sabit** (`TurkishCities`, 81 il, plaka sırası + Türkçe alfabe) — ayrı API ucu yok. `dbo.Cities`'ten üretildi, **entegrasyon testi birebir eşitliği** denetler | WebUI veritabanına bağlanmaz; 81 il değişmez veri; yeni uç yalnız bir açılır liste için yüzey büyütürdü | ✅ |
| D111 | **Arama yazarken gönderilmez** (Enter / Filtrele); açılır listeler 300 ms gecikmeyle kendiliğinden gönderir (`data-zn-debounce`), aynı adrese ikinci gezinme engellenir | Sayfa sunucuda çiziliyor: her tuşta gezinme odağı ve yazılan karakterleri kaybettirir (tarayıcıda B3 doğrular) | ✅ |
| D112 | **Tutar sınırları yerel değişkenden** fonksiyona verilir | SQL Server 2022 **RTM**'de (TD10) istemcinin `decimal(18,2)` RPC parametresi RECOMPILE'ın parametre gömmesiyle fonksiyona geçince **8114** "void type to decimal" veriyordu (aynı değer EXEC metniyle çalışıyordu). Değer ve tip aynı; gerileme entegrasyon testiyle korunur | ✅ |
| D113 | **CSV hız sınırı (S10):** API'de yerleşik `RateLimiter`, istemci başına **60 sn'de 10** dışa aktarma; aşımda **429** + `Retry-After` + ProblemDetails. Liste ve detay etkilenmez | CSV en pahalı uç (10.000 satır akış); paket eklenmedi | ✅ |
| D114 | **CSV son birleşmesi `OPTION (RECOMPILE, LOOP JOIN)`** | Satır sayısı 0–10.000; plan önbelleğe ilk çağrının sayısıyla giriyordu (3.000 satırlık hash planı 195 satırı 8 → 173 ms yaptı). Doğru sayıyla bile optimizer hash seçip büyük tabloları tarıyordu: aynı oturumda 7 koşu medyanı 10.000 satır **368 → 161** · il+durum 464 → 305 · isim 471 → 259 ms; sonuç kümeleri birebir | ✅ |
| D115 | **URL sözleşmesi + detay parçası:** ekranın bütün durumu sorgu dizesinde (`range start end city status q min max sort dir page size`; varsayılanlar yazılmaz) → yenile/geri/yer imi aynı sonucu verir. Sözdizimi bozuksa (ör. `city=abc`) **API çağrılmaz**, hata açıklanır; iş kuralı reddi API'nin Türkçe mesajıyla gösterilir. Detay `X-ZN-Fragment` başlığıyla **parça**, başlıksız **tam sayfa** (JS'siz çalışır); durum kodu sonucu yansıtır (404/503/504). Çekmece tembel yükler, başarılı parçayı önbelleğe alır (30), yeni tıklama eskisini iptal eder, istemci süresi API süresi + 5 sn | SPA yok (D95); sunucu çizimi; tarayıcıda B7, B8, B9, B11, B12, B17 doğrular | ✅ |
| D116 | **CSV WebUI üzerinden akar** (`/Orders/Export` → API → SQL okuyucusu; belleğe toplanmaz). Akış başlamadan oluşan hata sayfaya `exportError=limit|invalid|unavailable|timeout|error` ile döner; akış ortasında bağlantı kesilir (eksik dosya "tamamlandı" görünmez). **Genel Bakış'taki "Raporu Dışa Aktar" Pasif** (gerekçe rozette): özet ekranı dışa aktarılmaz, sipariş listesi buradan indirilir (D92 güncellendi). **"Filtrelenen Hacim" bütün durumların toplamıdır, ciro değildir** (etiket "Tüm durumlar · ciro değil") | Tarayıcı API'ye doğrudan gitmez (S10); PDF/Excel kapsam dışı | ✅ |

## F9-A — Sales Intelligence backend kararları (05.12.2026)

Kullanıcı onayı: F9-A talimatı (mevcut SP/Dapper/Business/API altyapısı, finansal kurallar ve performans korunur; ön yüz ve V2 yok; yeni SQL login yok, veri/tablo şeması/sunucu ayarı değişmez, genel önbellek temizlenmez; Git yazma yok). **Yeni indeks ve şema değişikliği gerekmedi.** Case §06'nın altı maddesinden **dördünün veri kaynağı zaten vardı** (S2 `usp_GetTopCities`, S4 `usp_GetTopProducts`, S5 `usp_GetRepeatCustomerRate`, S6 için KPI + tekrar oranı); yalnız eksik ikisi yazıldı. Kanıt: [performance.md](performance.md) §15 · [perf/results/F9_verify.txt](perf/results/F9_verify.txt) · [perf/results/F9_sql_summary.csv](perf/results/F9_sql_summary.csv).

| # | Karar | Gerekçe | Durum |
|---|---|---|---|
| D117 | **S1 · İlk 20 müşteri** `usp_GetTopCustomers` → `GET /api/sales-intelligence/top-customers`. Ciro R1 (`Subtotal`, durum 4/5 hariç), ortalama sepet = ciro ÷ ciroya giren sipariş (`decimal(18,2)`), pay paydası aralığın toplam cirosu (pencere `TOP`'tan **önce**), sıra ciro azalan + `CustomerId`. İl = müşterinin **güncel** adresi (`Customers.CityId`; sipariş anındaki teslimat ili değil). **E-posta döndürülmez.** Sabit 20 satır, **sayfalama yok** (R10); SP 20'den fazla dönerse Business hata verir | Case "ilk 20" diyor; ekran listesi için e-posta gerekmez (S12 yüzeyi küçülür). Teslimat ili sipariş başına değişebilir, müşteri başına tek il gerekir | ✅ |
| D118 | **S3 · Kategorilerin aylık performansı** `usp_GetCategoryMonthlySales` → `GET /api/sales-intelligence/category-trend`. Aralığın cirosuna göre **ilk 5 kategori** (`DENSE_RANK`, eşitlikte `CategoryId`), her biri için aylık ciro ve adet; tek geçiş (ay × kategori toplamı + pencere). Ay ekseni **yalnız verisi olan aylar** (D85 ilkesi, uydurma ay yok); bu ayların içinde satışı olmayan kategori **gerçek 0** ile doldurulur. Aralığın kestiği ay `isPartialMonth` | Çoklu çizgi grafiği 30 kategoriyle okunmaz; 5 seri ekranda ayırt edilebilir. Doldurma Business'ta (`CategoryTrendBuilder`) — SQL satır uydurmaz | ✅ |
| D119 | **S6 · Dönem karşılaştırması** `GET /api/sales-intelligence/period-comparison` (`startDate/endDate` + `compareStartDate/compareEndDate`). **Yeni SQL yok:** iki dönem için mevcut `usp_GetDashboardKpis` + `usp_GetRepeatCustomerRate` ve bir kez `usp_GetDataCoverage` — 5 çağrı paralel. Değişim **D86 kuralı** (yüzde, 1 hane, `AwayFromZero`); tekrar oranı değişimi **puan**. İki dönemden biri veri kapsamının tamamen içinde değilse ya da karşılaştırma değeri 0 ise değişim **yazılmaz** (`changeStatus = 1`). Yeni metrik **müşteri başına ciro** = ciro ÷ satın alan müşteri (2 hane, `AwayFromZero`). `sameLength` dönem uzunluklarının eşitliğini bildirir (2024 artık yıl) | Rakamlar Genel Bakış ve tekrar oranı uçlarıyla **birebir aynı** kaynaktan (entegrasyon testi); eksik veri sahte düşüş gibi görünmez. Uzunluk farkı gizlenmez, ekranda belirtilmesi için alan olarak döner | ✅ |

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
| TD12 | `usp_SearchOrders` şimdilik il ve durumu **zorunlu** alır, sıralama sabittir; Order Explorer'ın isteğe bağlı filtreleri (müşteri arama, tutar), kolon sıralaması (beyaz liste) ve toplam kayıt sayısı F8'de eklenecek | Ölçülen sorguyla birebir sözleşme | ✅ **ÇÖZÜLDÜ — F8 (04.12, D105–D109):** yeni prosedürler (usp_SearchOrders değişmedi); isteğe bağlı filtreler RECOMPILE ile, sıralama beyaz liste, toplam ayrı özet prosedüründe; 41 senaryonun hepsi tek sonuç, ölçüm [performance.md](performance.md) §14 |
| TD14 | `08_app_login.sql` `CreateLogin=1` yolu şifreyi sqlcmd değişkeniyle SQL metnine yerleştirir; metin plan önbelleğine/Query Store'a düşebilir | Login oluşturulursa şifre sızıntısı riski (henüz login oluşturulmadı) | Onaydan önce yöntem değişecek: login'i şifre metne girmeden (ör. SSMS "New Login" veya `CREATE LOGIN` tek seferlik, önbelleğe alınmayan oturumda) oluşturmak; script yalnız kullanıcı + rol üyeliğini yapar |
| TD13 | Q02 nihai planında `MemoryGrantWarning` (küçük fazla bellek tahsisi; columnstore sonrası batch sort) | Mutlak etki ~1 ms | İzlenir |
| TD15 | ~~🔴~~ **Parameter sniffing:** SP planı, plan önbelleğine ilk giren çağrının tarih aralığına göre derlenir. Kanıt (F5): önbellek boşken önce 2021 (boş aralık) çağrısı → plan `ParameterCompiledValue='2021-01-01'`, Nested Loops; ardından 2025 aralığı **8.112 / 7.515 ms** (doğru planla 221–235 ms). Tam test paketinde (boş ya da ters aralıklı bir test önce koştuğunda; ters aralıkta SP hata verse de plan o parametrelerle derlenir) Q01 543 ms, Q03 7.540 ms (medyan) | Dar ya da boş aralıkla açılan ekran, sonraki bütün kullanıcıların raporlarını ×30 yavaşlatabilir; TD16 bunu sık tetikler | ✅ **ÇÖZÜLDÜ — F6.2 (04.12, D78):** ipucu uygulandı; gerçek prosedürlerle 7 derleme × 7 çalıştırma aralığında her sorgunun **tek planı** kaldı, en kötü sıra 365 gün Q01 528→33 · Q03 **7.547→231** · Q04 514→26 ms (şarjda); Dapper/HTTP'de boş aralık önce gelince Q03 7.742→236 ms; 3.990 ölçümün hepsi doğru sonuç. Bedel: tüm veri aralığında en iyi plana göre Q01 +%11–17, Q03 +%7–16. Geri dönüş: `database/rollback/F62_rollback_procedures.sql`. *F6.1 kaydı:* Q01/Q04 dar aralıkla derlenince geniş aralıkta ×7–9 (tempdb taşması); Q03 boş aralıkla derlenince 365 gün **10,6 sn**, tüm veri **25,3 sn**; Q02 hedef içinde. PSP bu sorgularda çalışmıyor (aralık koşulu). **Öneri: Q01, Q03, Q04'e `OPTION (OPTIMIZE FOR UNKNOWN)`, Q02 değişmez** — [F61_TD15_optimize_for_unknown.sql](perf/proposals/F61_TD15_optimize_for_unknown.sql); geri dönüş `05_procedures.sql`. Kanıt: [performance.md](performance.md) §10 · [F5_sniffing_probe.txt](perf/results/F5_sniffing_probe.txt) |
| TD16 | `ZoeNurAnalyticsDb`'de **`AUTO_CLOSE = ON`** (Express varsayılanı). Son bağlantı kapanınca veritabanı kapanır; plan önbelleği ve tampon sayfaları atılır. SQL hata günlüğü: 01.12 22:36 – 02.12 02:46 arası **138** "Starting up database" | Boşta kalan uygulamada ilk istek soğuk (F5 entegrasyon çalışmasında ilk Q03 ~8 sn); planlar sık yeniden derlenir (TD15) | ✅ **ÇÖZÜLDÜ — F6.2 (04.12, D79):** `AUTO_CLOSE OFF` uygulandı (yalnız uygulama DB'si; test DB'si ON kalır). Sonrasında bağlantılar kapansa ve havuz 9 dk boşta kalsa da DB açık kaldı, hata günlüğüne yeni "Starting up database" düşmedi, plan önbelleği korundu (ayrıntı [performance.md](performance.md) §11.6). Geri dönüş: `database/rollback/F62_rollback_auto_close.sql`. *F6.1 kaydı:* soğuk açılış 117–173 ms (sıcak 6–8 ms) + ilk sorgu +60–130 ms; havuzlu bağlantı 60 sn boşta sıcak, **9 dk boşta soğuk** (havuz bırakınca DB kapanıyor, plan önbelleği sıfırlanıyor). Öneri `AUTO_CLOSE OFF` — [F61_TD16_auto_close_off.sql](perf/proposals/F61_TD16_auto_close_off.sql) (`Mode=ROLLBACK` geri alır). F3/F4 ölçümleri etkilenmedi: her vaka aynı oturumda ısınmayla başladı |
| TD17 | F6.2 sonrası kalan: (a) `ZoeNurAnalyticsTestDb` **`AUTO_CLOSE = ON`** kaldı (onay yalnız uygulama DB'si içindi); (b) `OPTIMIZE FOR UNKNOWN` tüm veri aralığında en iyi plana göre Q01 +%11–17, Q03 +%7–16 yavaş (Q03 ALL ~585–633 ms, şarjda); (c) eşzamanlı yük ölçülmedi | (a) test DB'si 90K pilot, performans ölçülmüyor; (b) hedefler 365 gün için, tüm veri hedef dışı; (c) tek kullanıcılı geliştirme | (a) gerekirse ayrı onayla — **açık**; (b) **F7'de ölçüldü** (04.12): "Tüm veri" artık ekranda; SQL en kötü sıra Q03 606,6 · Q07 449,8 · Q06 234,3 · Q09 212,5 ms, sayfa 782 ms (tek kullanıcı) — hedef dışı aralık, kabul; (c) **F7'de ölçüldü** (N = 1·2·4·8 sayfa) → bulgu **TD18**'e taşındı ([performance.md](performance.md) §12) |
| TD18 | **Sorgu belleği tahsisi / eşzamanlılık tavanı:** `OPTIMIZE FOR UNKNOWN` tahsisi ortalama yoğunluğa göre sabitliyor; bir Genel Bakış açılışı ~935 MB **istiyor** (Q03 400 · Q09 288 · Q07 104 MB; 365d'de kullanılan 49 · 22 · 26 MB). SQL Express semaforu 5.220 MB: **8 eşzamanlı** sayfada istek 6.583 MB, 8 tahsis kuyrukta, 35 `RESOURCE_SEMAPHORE` beklemesi (5.496 ms), sayfa medyanı 1.382 ms (tek başına 307). 4 eşzamanlıya kadar bekleme yok | Çok kullanıcılı demo/sunumda sayfa süresi bellek kuyruğu yüzünden uzar; tek geliştiricide görünmez | **Açık — öneri, uygulanmadı (onay gerekir):** (1) Q03/Q09/Q07'ye `MAX_GRANT_PERCENT` ipucu (prosedür gövdesi; sözleşme değişmez, önce ölçülür) · (2) WebUI'da sonuç önbelleği (`IMemoryCache`, veri statik — kapsam önbelleğinin kalıbı) · (3) eşzamanlı API çağrı sınırı. Kanıt: [performance.md](performance.md) §12.5 · [F7_concurrency.csv](perf/results/F7_concurrency.csv) · **F9-A:** iki yeni SP aynı kalıpta (365d istenen / kullanılan: kategori aylık 275 / 28 MB, ilk 20 müşteri 95 / 10 MB; spill 0) — Satış Analitiği ekranı (F9-B) açılış başına isteği büyütecek, eşzamanlılıkla **ölçülmedi** ([performance.md](performance.md) §15) |
| TD19 | **F7.1 açıkları:** (a) kenar çubuğu daralt/genişlet `width` ile canlanır → her karede yerleşim, 120 Hz'de 85–101 fps (p95 17–25 ms); (b) **Sipariş Yönetimi FCP ön yüz payı +43/+51 ms**, nedeni ayrıştırılamadı (font ön yüklemesi Genel Bakış'ta A/B ile dışlandı); (c) yüklü makinede Genel Bakış'ta 1 × ~58 ms uzun görev (Chart.js çizimi); (d) gerçek ekran okuyucuyla dinlenmedi, Safari/Firefox denenmedi | Akıcılık ve ilk boyama; erişilebilirlik kanıtı otomatik düzeyde | (a) içerik alanını `transform` + son karede genişlik ile canlandırmak (değerlendirme) · (b) F8'de Sipariş sayfası yeniden ölçülür (dönüşümlü A/B) — **F8'de A/B tekrarlanmadı**; TTFB 111 · DCL 183 · load 218 ms, CLS 0 ölçüldü ([performance.md](performance.md) §14.4), açık · (c) izlenir · (d) F10 öncesi elle kontrol |
| TD20 | **F8 tarih dışı sıralamalar hedefsiz:** sipariş no sıralaması ilk sayfada **261 ms** (365 günün ~672 bin satırı sıralanıyor; okuma 9.106), tutar sıralamasında sayfa 1000 **212 ms**, tüm veride sayfa 19.999 201 ms. F6.2 hedefleri (≤ 50 / ≤ 100) yalnız tarih sıralaması için tanımlı ve orada 10 / 16 ms | Kullanıcı kolon sıralaması seçince ilk sayfa 80–260 ms; 500 ms'nin altında | **Açık — öneri, uygulanmadı:** sipariş no sıralamasında UQ_Orders_OrderNo sırasıyla okuyup tarih penceresini kalıntı koşulu yapmak (plan zorlaması, ölçülerek) · gerekirse hedef tanımına tarih dışı sıralamalar eklenir. Yeni indeks önerilmez |
| TD21 | **CSV hız sınırı tarayıcılar arasında ortaktır (D113):** API bölüm anahtarı bağlantının `RemoteIpAddress`'i ([CsvExportRateLimit.cs](../src/ZoeNurAnalytics.API/RateLimiting/CsvExportRateLimit.cs)); tarayıcı CSV'yi WebUI vekilinden aldığı için API her isteği WebUI'nin yerel adresinden görür → bütün kullanıcılar **tek** 60 sn / 10 kovasını paylaşır. Sınır bellek içidir (API yeniden başlayınca sıfırlanır, birden çok örnekte paylaşılmaz) | Tek kullanıcılı localhost'ta sorun yok; çok kullanıcılı sunumda bir kullanıcının 10 indirmesi diğerlerini 429'a düşürür | **Açık — uygulanmadı.** Seçenek: sınırı WebUI'da tarayıcı başına uygulamak ya da WebUI'nin ilettiği istemci kimliğine göre bölmek (`X-Forwarded-For` yalnız güvenilir vekilden kabul edilerek). Yayın öncesi karar |
| TD22 | **WebUI–API çalışma zamanı bağımlılığı:** WebUI'nin bütün veri ekranları ve CSV indirmesi çalışan API sürecine bağlıdır; WebUI sorgu sonuçlarını önbelleğe almaz (yalnız veri kapsamı önbelleklenir; TD18 önerisi uygulanmadı). CSV vekili indirme boyunca API'ye açık bir bağlantı tutar; API düşerse sayfalar "Erişilemiyor" durumuna, akış ortasındaki indirme kesilmeye düşer. Uçtan uca akış testleri (`CsvStreamFailureTests`, `SensitiveLoggingTests`) iki sunucuyu birlikte başlatır | API bakımında ya da yeniden başlatmada kullanıcı veri göremez; davranış doğru ve testli (bozulmaz, sızdırmaz) ama kesintisiz değil | **Açık — kabul.** Mimari gereği (WebUI yalnız HTTP ile API'ye erişir, veritabanına bağlanamaz — X-API2). İzleme/sağlık kontrolü ve gerekirse TD18'in sonuç önbelleği yayın öncesi değerlendirilir |
| TD23 | **D108 test kancası üretim kurulum betiğinde:** `10_order_explorer_procedures.sql` kapısı ters sıra sayısına `SESSION_CONTEXT(N'zn.d108.simulate')` değerini ekler (F8.2-A). Kanca yalnız sayıyı **artırabilir** (gerçek ihlali gizleyemez), yalnız o oturumu etkiler ve veri yazmaz; ama test amaçlı kod üretim betiğinde durur | Kurulumu yapan oturum anahtarı kendisi koymadıkça etkisiz; bilerek konursa kurulumu yalnız durdurur | **Açık — kabul.** Yayın öncesi seçenek: kancayı ayrı test sarmalayıcısına taşımak ya da `SelfTest=1` ile sınırlamak. Kanıt: [testing.md](testing.md) F8.2-A |
| TD11 | Model sınırlamaları: ücretsiz kargo oranı %80,8 (ortalama sepet eşiğin çok üstünde) · en yüksek %10 müşterinin ciro payı %78,3 (yoğunlaşma yüksek) | Raporlarda bu oranlar gerçek pazar davranışı gibi yorumlanmamalı | Veri yeniden üretilmez (kullanıcı kararı F3); [data-generation.md](data-generation.md) §6 |
