# Test

## Çalıştırma

```powershell
dotnet test ZoeNurAnalytics.sln                                                        # tam paket (F10-B2.1: 724/724) — veritabanı gerekir
dotnet test ZoeNurAnalytics.sln --filter "Category!=Integration&Category!=Performance"  # birim + mimari + HTTP + WebUI + DB betikleri — DB gerekmez
dotnet test ZoeNurAnalytics.sln --filter "Category=Integration"                         # gerçek DB, yalnız okuma (75)
dotnet test ZoeNurAnalytics.sln --filter "Category=Performance"                         # Dapper + HTTP + F7 sayfa/eşzamanlılık süresi (3) — TEK BAŞINA çalıştırın
dotnet test ZoeNurAnalytics.sln --filter "FullyQualifiedName~SystemApiClientTests"     # tek sınıf
```

- Birim ve mimari testleri veritabanına ve ağa çıkmaz. `HttpClient` testleri `HttpMessageHandler` stub'ı, servis testleri elle yazılmış sahte repository'ler kullanır (mock kütüphanesi yok).
- **Veritabanı testleri** (D60): bağlantı API User Secrets'taki `ConnectionStrings:ZoeNurAnalyticsDb`'den (ya da `ConnectionStrings__ZoeNurAnalyticsDb` ortam değişkeninden) okunur; yalnız `ZoeNurAnalyticsDb` kabul edilir. Bağlantı yoksa ya da başka veritabanını gösteriyorsa testler **kırmızı** olur — atlanmış ya da başarılı görünmez. Yalnız okuma yapılır (16 SP + katalog sorguları: kolon sözleşmesi, izinler, bellek tahsisi DMV'leri).
- Ölçüm testi sayı raporlanacaksa yine **tek başına** çalıştırılır (makine yükü). F6.2'den önce tam pakette boş/ters aralıklı bir test önce koşunca plan bozuluyordu (TD15; paket 3 dk 40 sn sürüyordu); `OPTIMIZE FOR UNKNOWN` sonrası paket **~10 sn** ([performance.md](performance.md) §11). F7'de ölçüm testleri dahil tam paket **1 dk 38 sn** (F7 ölçümü ~1 dk 21 sn; `ZOENUR_F7_PERF_OUTPUT` ortam değişkeni verilirse ham CSV'leri yazar).
- **HTTP testleri** (F5b, D67): API test içinde gerçek Kestrel ile `127.0.0.1:0`'da, uygulamanın kendi `AddApiServices` + `UseApiPipeline` koduyla başlar (`Api/TestApiHost.cs`); yeni NuGet paketi yok. Veritabanı gerektirmeyen HTTP testlerinde Business servisleri gerçek, repository'ler test çiftidir. SQL Server servisi hiçbir testte durdurulmaz.

## Test türleri

| Tür | Kapsam | Başladığı faz |
|---|---|---|
| Birim | Fabrika, DI kayıtları, API istemcisi, controller, filtre doğrulama, beyaz liste, CSV kaçışı | F0.2 |
| Mimari | Katman referansları (csproj `ProjectReference`) | F0.3 |
| Entegrasyon | Servis + repository + SP gerçek DB'ye karşı; sonuçlar F3 referans değerleri/SHA-256 ile karşılaştırılır; DTO ↔ SP kolon sözleşmesi (yalnız yerel) | F5 |
| Ölçüm | Dapper çağrı süresi, 1 ısınma + 7 ölçüm (eşik iddiası yok) | F5 |
| SQL tutarlılık | Σ kalem = `Subtotal`, durum–tarih kuralları, hacimler | F2 |
| Manuel | Faz kapanışında senaryo tablosu | Her faz |

## Mevcut testler (F6.2: 301 / 301 geçti · 04.12.2026)

F0.4'ün 24 testi korunuyor; F5'te 82, F5b'de 55, F6'da 124, **F6.2'de 16** test eklendi (veritabanı betikleri 10 — DB'siz · canlı DB 6). F6'nın 285 testi değişmeden geçiyor.

| Dosya | Test | Doğruladığı |
|---|---|---|
| `Business/DashboardServiceTests.cs` | 11 | Tarih ve `CancellationToken` repository'ye aynen iletilir · aynı gün ve 1.100 gün geçerli · eksik başlangıç/bitiş · ikisi birden eksik · ters aralık · 1.101 gün · SP reddi → doğrulama hatası · beklenmeyen hata yutulmaz · `null` istek |
| `Business/OrderServiceTests.cs` | 38 | Bütün değerler + token iletimi · varsayılan sayfalama (1/50) · durum 0/6/255 ve eksik · il 0/82/255 ve eksik · il sınırları 1/81 · sayfa no 0/-1/100.001/`int.MaxValue` · sınırlar 1/100.000 · sayfa boyutu 0/10/49/51/1.000/-50 · 25/50/100 · ters tarih · **bütün hatalar tek seferde** · sayfadan fazla satır → hata · **SP kodlarının 7/7 eşlemesi** (mesajda SQL ayrıntısı yok) · iptal yayılır. Her geçersiz durumda repository **hiç çağrılmaz** |
| `Business/SalesIntelligenceServiceTests.cs` | 4 | İki metotta tarih + token iletimi · geçersiz aralıkta repository çağrılmaz · 10'dan fazla kategori → hata |
| `Business/BusinessServiceRegistrationTests.cs` | 11 | 7 kaydın yaşam döngüsü (çalıştırıcı Singleton, repository/servis Scoped) · `ValidateScopes` + `ValidateOnBuild` ile çözülme · timeout varsayılanı 30 · 0 ve 301 → `OptionsValidationException` |
| `Architecture/AssemblyDependencyTests.cs` | 8 | Business derlemesinde ASP.NET Core / Dapper / SqlClient yok · DataAccess'te ASP.NET Core yok · Entity yalnız çalışma zamanı · hiçbir katmanda EF Core yok · **API derlemesinde Dapper/SqlClient yok · 3 analitik controller yalnız Business servis arayüzü alır · bütün action'lar GET** · **F7: WebUI derlemesinde SqlClient/Dapper/Business/DataAccess yok** |
| `Integration/StoredProcedureIntegrationTests.cs` | 13 | **F3 referansları:** KPI değerleri · Order Explorer s.1 ve s.1.000 SHA-256 (+ 50 satır, sıra SQL'den, durum) · ilk 10 kategori SHA-256 · tekrar oranı · boş aralık: 0'lar ve `null` oranlar · **DTO ↔ SP kolon adı/sırası/tipi 4/4** · Business atlanırsa SP reddi (50706, 50702) tipli istisnaya çevrilir · hazır iptal · çalışan sorgunun iptali |
| `DataAccess/DatabaseScriptTests.cs` (F6.2) | 10 | `05_procedures.sql`: `OPTION (OPTIMIZE FOR UNKNOWN)` yalnız Q01/Q03/Q04'te (Q02'de 0, başka ipucu/RECOMPILE yok) 4 · 50701–50707 kodları prosedür başına korunmuş 4 · `01_schema.sql` AUTO_CLOSE OFF yalnız `ZoeNurAnalyticsDb` koşuluyla, ROLLBACK IMMEDIATE yok · geri dönüş betiği 4 öncesi tanımı içeriyor, ipucunu içermiyor, onaysız çalışmıyor. Yorumlar ayıklanarak ölçülür |
| `Integration/PerformanceStabilizationTests.cs` (F6.2) | 6 | Canlı tanımlarda ipucu 3/3 var, `usp_SearchOrders`'ta yok · uygulama DB'sinde `AUTO_CLOSE` kapalı · **önce verinin bittiği tarihten sonraki boş aralık, sonra 2025** → KPI, ilk 10 kategori (SHA-256), tekrar oranı F3 referansıyla birebir |
| `Integration/DataAccessPerformanceTests.cs` | 1 | 5 senaryo × (1 ısınma + 7 ölçüm); her ölçülen çağrının sonucu referansla aynı |
| `Api/ApiHttpTests.cs` | 41 | Gerçek HTTP, DB gerekmez: ping · KPI 200 + camelCase + **decimal ölçeği** (`1234.50`) · sipariş filtrelerinin aynen iletilmesi · boş sonuç 200 · **14 Business doğrulama senaryosu** (alan + kod; repository hiç çağrılmaz) · **6 biçim hatası** (`InvalidFormat`, il parametresine enjeksiyon denemesi dahil) · **gerçek SqlClient bağlantı hatası → 503** · zaman aşımı → 504 · SP reddi → 400 · beklenmeyen hata → 500 (Production ve Development; gövdede sızıntı yok) · **istemci iptali repository'ye iner** · POST/PUT/DELETE 405 · bilinmeyen yol 404 · Swagger Dev (5 yol, açıklama, örnek, hata kodları) / Prod 404 · yabancı Host 400 |
| `Integration/ApiHttpIntegrationTests.cs` | 8 | Gerçek DB + gerçek HTTP: KPI, Order Explorer s.1 ve s.1.000, ilk 10 kategori, tekrar oranı **F3 referansıyla birebir** (JSON'dan geri okunan değerlerle SHA-256) · HTTP sonucu = doğrudan servis sonucu · boş aralık 200 · geçersiz istek 400 |
| `Integration/DataAccessTimeoutIntegrationTests.cs` | 2 | Gerçek komut zaman aşımı (1 sn + `WAITFOR`) → `DataSourceTimeoutException` · ulaşılamayan sunucu → `DataSourceUnavailableException` |
| `Integration/ApiPerformanceTests.cs` | 1 | 5 senaryo × (1 ısınma + 7 ölçüm) HTTP; durum, boyut, her yanıt referansla aynı |
| `WebUI/WebUiPageTests.cs` | 27 | Gerçek HTTP (WebUI gerçek Kestrel, `TestWebUiHost`): 4 rota 200 + başlık + **tek aktif menü öğesi** (masaüstü + mobil) · bilinmeyen yol 404 · menü bağlantıları, mobil menü düğmesi, "İçeriğe geç" · bileşen kataloğu yalnız Development · **API bağlı → rozet, istek başına tek ping** · **API kapalı (gerçek HttpClient, ulaşılamayan adres) → sayfalar 200 + kontrollü mesaj** · Sistem Durumu `data-api-status` · **sahte değer yok** (Ready yok, canvas yok, satır yok, ₺/% + rakam yok, tasarımdaki sahte metinler yok) · yalnız yerel kaynak, Bootstrap/jQuery yok · Chart.js yalnız grafik sayfalarında · yerel dosyalar sunuluyor · şablon kalıntıları 404 · hata sayfası ayrıntısız |
| `WebUI/WebUiComponentTests.cs` | 25 | Rozet renkleri (5 durum, rehber §2) · sayfalama hesabı (4 durum + pasif) · navigasyon aktifliği · sayfa iskeletlerinde Ready/değer yok · **gerçek Razor çıktısı** (test derlemesindeki `ComponentTestController`): KPI değeri yalnız Ready'de · rozet · durum bileşenleri `role` · sayfalama aralığı ve pasif düğmeler · **grafik yapılandırmasındaki `<script>` kodlanıyor** · tablo durumu kaydırma alanı dışında · filtre pasif/etkin · çekmece `role="dialog"` |
| `WebUI/FrontendAssetTests.cs` | 71 | **Derlenmiş CSS her bileşen sınıfını içeriyor** (Tailwind safelist; 50 bileşen sınıfı + 5 kabuk sınıfı) · CSS yalnız yerel font · `tailwind.config.js` D-B token'ları · yerel kütüphaneler + lisanslar · THIRD-PARTY envanteri · Bootstrap/jQuery klasörleri yok · `Views`'ta `Html.Raw(` ve dış URL yok · WebUI derlemesi Business/DataAccess/Dapper/SqlClient referans etmiyor |
| `DataAccess/DataAccessServiceRegistrationTests.cs` | 5 | Fabrika singleton · her çağrıda yeni, kapalı `SqlConnection` · bağlantı cümlesi eksikse açılışta hata (null/boş/boşluk) |
| `Api/SystemControllerTests.cs` | 1 | Ping 200, `status=ok`, servis adı, sabit `TimeProvider` saati |
| `WebUI/SystemApiClientTests.cs` | 9 | Başarı + doğru yol · API kapalı · HttpClient zaman aşımı · çağıran iptali yukarı iletilir · HTTP 500 · bozuk JSON · `null` · `status=down` · HTML yanıt |
| `WebUI/WebUiServiceRegistrationTests.cs` | 4 | `BaseAddress`/`Timeout` yapılandırmadan · geçersiz `Api` ayarı → `OptionsValidationException` (3 durum) |
| `Architecture/LayerDependencyTests.cs` | 5 | Beş projenin referansları izin verilen listeyle birebir |

### F5 entegrasyon sonucu ve veritabanı değişmezliği

- 13/13 entegrasyon + 1/1 ölçüm geçti; beş referans senaryosu F3/F4 ile birebir.
- Testlerden önce ve sonra alınan fotoğraf **aynı**: 8 tablonun satır sayıları, `CHECKSUM_AGG(BINARY_CHECKSUM(OrderId, Status, Subtotal))` = 2043679572, 4 SP (son değişiklik 01:04:19), 19 indeks. Test DB: 90.000 sipariş, 0 SP.

## SQL testleri

| Script | Kapsam | Son sonuç |
|---|---|---|
| [`database/tests/01_schema_integrity_tests.sql`](../database/tests/01_schema_integrity_tests.sql) | 3 hesaplanan kolon/varsayılan testi + 3 geçerli senaryo + 51 kısıt ihlali (CHECK 547, FK 547, PK/UNIQUE 2627, FK silme koruması). Tek transaction + ROLLBACK; IDENTITY sayacı sıfırlanır | F1 (ana DB): 57/57 · **F2 (test DB): 57/57**, kalan satır 0 |
| `database/01_schema.sql` (doğrulama bölümü) | Kolon/tip/null/hesaplanan/kısıt adı birebir; güvenilmeyen kısıt yok; beklenmeyen indeks yok | Her iki DB: 8 tablo / 58 kolon / 58 kısıt |
| [`database/07_consistency_checks.sql`](../database/07_consistency_checks.sql) | 19 HATA kuralı (ilişkisel, finansal, tarih, hacim) + 6 BİLGİ. Veri değiştirmeden çalışır | **F2 ana DB: 19/19** (20 sn) · pilot: 18/18 |
| [`database/tests/02_seed_integrity_tests.sql`](../database/tests/02_seed_integrity_tests.sql) | 22 dağılım aralığı testi; `Fingerprint=1` ile tablo başına SHA-256 parmak izi. Veri değiştirmeden çalışır | **F2 ana DB: 22/22** (10 sn) · pilot: 22/22 |

| [`database/03_baseline_measure.sql`](../database/03_baseline_measure.sql) `Mode=VERIFY` | Q01–Q04 sonuçları bağımsız sorgularla (farklı hesap yolu: `Subtotal`, `IN` alt sorgusu, pencere fonksiyonu, `ROW_NUMBER`) karşılaştırılır; Q02 sayfa 1.000'in dolu olduğu, Σ kategori cirosu = Q01 cirosu sınanır; referans değerler yazılır | **F3: 17/17** ([F3_A_verify.txt](perf/results/F3_A_verify.txt)) |

| [`database/06_after_measure.sql`](../database/06_after_measure.sql) `Mode=VERIFY` | Aday küme (BASELINE / OPTIMIZED / PROC) sonuçları (1) F3 referans değerleri/SHA-256 ve (2) aynı anda çalıştırılan özgün sorgu çıktısıyla iki yönlü `EXCEPT`; Q02 ve Q03'te **satır sırası** da karşılaştırılır | **F4: her aşamada 9/9** (B, C1, C2, C1cand, C2cand, E, F, D) |
| `database/08_app_login.sql` `SelfTest=1` | Geçici `WITHOUT LOGIN` kullanıcıyla: SP EXECUTE izinli; tabloya SELECT, UPDATE, DELETE, DDL reddedilir; beyaz liste dışı PageSize → 50706. Kullanıcı sonunda silinir | **F4: 6/6** |
| SP girdi doğrulaması (ad hoc, çıktı [F4_sp_validation.txt](perf/results/F4_sp_validation.txt)) | Ters tarih, NULL tarih, > 1.100 gün, NULL il, durum 9, PageSize 999, PageNumber 0, il parametresine metin (SQL injection denemesi → 8114), son sayfadan sonrası (boş, hata yok) | **F4: 9/9**, Orders hâlâ 2.000.000 |

F4'te optimize edilen her sorgu ve SP, [performance.md](performance.md) §6.3 referans değerleriyle **birebir** eşittir.

Hangi veritabanında koşar: şema testleri **yalnız boş** şemada → `ZoeNurAnalyticsTestDb`; tutarlılık ve dağılım testleri her ikisinde. Komutlar: [database-schema.md](database-schema.md) §7 ve [README](../README.md#veritabanı).

## Tekrar üretilebilirlik testi (F2)

Test veritabanında, pilot parametreleriyle. Ayrıntı: [data-generation.md](data-generation.md) §5.

| Deney | Yöntem | Sonuç |
|---|---|---|
| A ×2 | Dış transaction içinde üret → parmak izi → ROLLBACK | İki koşu aynı |
| B | Kalıcı üretim | A ile 7/7 tablo aynı |
| A ↔ B tam döküm | Tüm satırlar PK sırasıyla dosyaya; SHA-256 + satır satır karşılaştırma | 348.589 satır, fark 0 |
| D | 2 partiden sonra dur → farklı `BatchSize` ile devam | A ile aynı |
| C (negatif kontrol) | Farklı tohum | İş verisi farklı |
| İdempotens | B'den sonra aynı parametrelerle tekrar | Değişiklik yok |
| Koruma | Dolu DB'de farklı tohum | 50111 ile durdu |

## Manuel doğrulama kaydı

### F6 (03.12.2026) — tarayıcı testleri (C# testlerinden AYRI)

Gerçek **Chrome** (Playwright 1.65, `channel=chrome`, geçici sanal ortamda; projeye bağımlılık eklenmedi), gerçek süreçler (API 7110 + WebUI 7120, HTTPS, Development). Ham rapor: [ui/f6/tarayici-dogrulama-raporu.json](ui/f6/tarayici-dogrulama-raporu.json) · görüntüler: [ui/f6/](ui/f6/)

| Senaryo | Sonuç |
|---|---|
| 5 çözünürlük (1920×1080 · 1440×900 · 1024×768 · 768×1024 · 390×844) × 5 sayfa | 25/25 açıldı · **yatay taşma 0** |
| ≥ 1024 px kenar çubuğu, < 1024 px menü düğmesi | 25/25 doğru |
| Aktif menü öğesi | Her sayfada doğru (masaüstü + çekmece) |
| Plus Jakarta Sans (ğüşıöçİĞÜŞÖÇ) + Material Symbols yüklü | 25/25 |
| KPI kartlarında rakam · çizilen grafik | 0 · 0 (Chart.js 4.6.2 yüklü, `ZN.charts.ready`) |
| Dış istek · konsol hatası · başarısız istek | 0 · 0 · 0 |
| Kontrast (1440 px, görünür etkin metin, WCAG AA) | 0 ihlal (devre dışı öğeler kapsam dışı) |
| Mobil menü (390): aç → odak içeride → 12× Tab yine içeride → Esc kapanır → odak düğmeye döner → arka plan tıklamasıyla kapanır → çekmeceden sayfa geçişi | ✅ hepsi · `aria-expanded` false→true→false · arka plan kayması kilitli |
| Klavye: ilk Tab "İçeriğe geç" (görünür) → Enter → odak `main` · menüde odak çerçevesi | ✅ (`solid 3px`) |
| Genel çekmece (bileşen kataloğu): aç, odak içeride, Esc, odak geri | ✅ |
| Stitch ile yan yana (1280 px, 2×) | D-B ve S-B karşılaştırma görüntüleri; kalan farklar [frontend.md](frontend.md) §7 |

### F5b (03.12.2026) — gerçek süreç, HTTPS 7110, gerçek User Secrets bağlantısı

| Senaryo | Development | Production |
|---|---|---|
| `GET /api/system/ping` | 200 | 200 |
| `/swagger/v1/swagger.json` | 200 (22 KB) | **404** |
| Dört analitik uç (2025, il 34, durum 3) | 200 · 116 / 9.382 / 1.100 / 75 B | 200 · aynı |
| Ters tarih | 400 `application/problem+json` | 400 |
| Yabancı Host başlığı | 400 (ASP.NET host filtresi, `text/html`) | 400 |
| `http://localhost:5110` | 307 → HTTPS | 307 |
| Dinleme | yalnız `127.0.0.1`, `::1` | aynı |
| Veritabanı önce/sonra | satır sayıları, `Orders` sağlama toplamı, 4 SP, 19 indeks **aynı** | |

### F2 (01.12.2026)

| Senaryo | Beklenen | Sonuç |
|---|---|---|
| `01_schema.sql` ana DB'de (parametreli) | "değişiklik yapılmadı" | ✅ |
| `DatabaseName=master` | Reddedilir (50000) | ✅ |
| Test DB oluşturma | DB + 8 tablo | ✅ |
| Ana DB tam üretim | 2M sipariş, Completed | ✅ 100 sn |
| Diğer 15 veritabanı | Şema değişikliği yok | ✅ |

### F1 (01.12.2026)

| Senaryo | Beklenen | Sonuç |
|---|---|---|
| `01_schema.sql` ilk çalıştırma | DB + 8 tablo, COMMIT | ✅ |
| 2. çalıştırma | "değişiklik yapılmadı" | ✅ |
| Tabloya fazladan kolon (dış transaction) | Durur, farkı listeler (50004) | ✅ şema korundu |
| Eksik tablo (dış transaction) | Durur, kısmi şema (50003) | ✅ şema korundu |
| Oluşturma yolu (dış transaction, sonra ROLLBACK) | CREATE modu doğrular | ✅ |
| Dış transaction varken doğrulama | Dış transaction COMMIT edilmez | ✅ (`@OwnTransaction`) |
| Diğer 15 veritabanı | Şema değişikliği yok | ✅ (önce/sonra `MAX(modify_date)`) |

### F0.3 (01.12.2026)

| Senaryo | Beklenen | Sonuç |
|---|---|---|
| `GET https://localhost:7110/api/system/ping` | 200 + JSON | ✅ |
| `http://localhost:5110/...` | 307 → HTTPS | ✅ |
| Swagger (Development) | 200, ping ucu listede | ✅ |
| Swagger (Production) | 404 | ✅ |
| Dinleme adresleri | yalnız `127.0.0.1`, `::1` | ✅ |
| `Host: evil.example` | 400 | ✅ |
| WebUI, API açık | 200 · `Connected` | ✅ |
| WebUI, API kapalı | 200 · `Unavailable` · hata sayfası yok | ✅ |

## F7 eklemeleri (04.12.2026 · 412 / 412 geçti, şarjda)

Önceki 301 testin hiçbiri silinmedi; **üçü F7'nin gerçek değişikliğine uyarlandı** (iddia gevşetilmedi, yeni duruma taşındı):

| Test | F6'da | F7'de | Neden |
|---|---|---|---|
| `WebUiPageTests` başlık iddiası | `· SalesPulse` | `· Zonurix Analytics` | Marka (D83) |
| `WebUiPageTests.Pages_ShowNoAnalyticValues` | `/` dahil 4 sayfa | `/` çıkarıldı (27 test) | Genel Bakış artık canlı veri gösteriyor; "sahte değer yok" iddiası `DashboardPageTests`'te API kapalı/boş senaryolarıyla sürüyor |
| `WebUiComponentTests` iskelet testi | Genel Bakış + Satış Analitiği iskeletleri (8 KPI) | Yalnız Sipariş Yönetimi + Satış Analitiği iskeletleri (4 KPI); aynı iddialar (Ready yok, değer yok, filtre/sayfalama pasif) | `PageSkeletons.Dashboard` kaldırıldı (sayfa canlı) |

| Dosya | Test | Doğruladığı |
|---|---|---|
| `Business/DashboardF7ServiceTests.cs` | 14 | Trend penceresi = bitiş ayı dahil 12 takvim ayı (D85) · SP pencereyle çağrılır, token iletilir · kısmi son ay ve seçimle kesişen aylar işaretlenir · **veritabanının döndürmediği ay sıfırla uydurulmaz** · ters aralık ve > 1.100 gün yeni uçlarda repository'ye ulaşmadan reddedilir · kapsam olduğu gibi döner · veri kaynağı hataları yeni uçlarda da tipli istisnaya çevrilir |
| `Api/DashboardF7ApiTests.cs` | 19 | Gerçek HTTP, DB gerekmez: 5 uç 200 + ISO tarih + camelCase + decimal ölçeği · boş sonuç 200 (4 uç) · ters/uzun/eksik/bozuk tarih → 400, repository çağrılmaz (4 uç) · 503/504 ayrıntısız (4 uç) · gerçek SqlClient hatası → 503 · POST/DELETE 405 · Swagger başlığı "Zonurix Analytics API" + 5 yol + SP adları |
| `WebUI/DashboardModelTests.cs` | 40 | Tarih filtresi: "Bugün" = veri tarihi ve yazılır · bilinmeyen/eksik aralık → YTD · kapsam yoksa hazır aralık tahmin edilmez · özel aralık aynen korunur, kısmi kapsam açıklanır · sınır API ile aynı (1.100) · **önceki dönem eşit uzunlukta, hemen önce ve yalnız kapsam içinde** (Aralık 2026'da sahte −%100 yakalandı → düzeltildi) · yüzde değişim gerçek önceki değere göre, karşılaştırılabilir değer yoksa uydurulmaz · çubuk yüzdesi · ₺ `tr-TR` biçimi · geçersiz filtre → her yerde hata · kapsam yok → Unavailable · **Typed HttpClient:** camelCase okuma + değişmez tarih biçimi, HTTP kodu → bileşen durumu, 400 mesajı, bağlantı reddi → Unavailable, zaman aşımı → Timeout, okunamayan gövde → Error, çağıran iptali yutulmaz |
| `WebUI/DashboardPageTests.cs` | 25 | Gerçek Razor + gerçek Kestrel (`TestWebUiHost` + `FakeDashboardApiClient`): canlı veriyle her bölüm · varsayılan YTD ve **her uç aynı aralıkla bir kez** · Tüm Veri'de oran uydurulmaz · özel aralık değiştirilmez · bozuk tarih sayfayı düşürmez · geçersiz aralıkta rapor ucu çağrılmaz · **API kapalı → 200, her bölüm Unavailable, sayı yok** · zaman aşımı kendi durumu · bir ucun hatası diğerlerini gizlemez · **gerçek sıfır 0, tanımsız ortalama Empty** · sunucu çizimi asla busy değil, her bölümde yükleniyor katmanı · **XSS:** API metni ve grafik JSON'u HTML kodlanıyor · marka her sayfada Zonurix, eski ad görünmüyor |
| `Integration/DashboardF7IntegrationTests.cs` | 12 | Gerçek DB: kapsam (01.12.2023–30.11.2026, 2.000.000) · trend, il, durum, ürün 2025 sonuçları **bağımsız referans sorgularıyla SHA-256 birebir** · Σ trend cirosu/siparişi = KPI · Σ durum = KPI toplam sipariş · boş aralık (Aralık 2026) · **DTO ↔ SP kolon sözleşmesi 5/5** · 5 SP'de EXECUTE **yalnız** `app_salespulse_reader` |
| `Integration/DashboardF7PerformanceTests.cs` | 1 | Dapper (5 uç × 5 aralık) · HTTP (8 uç × 5 aralık) · sayfa verisi ve tam sayfa (7 aralık) · eşzamanlılık N = 1/2/4/8 + bellek tahsisi DMV örneklemesi; her ölçülen sonuç referansla ve "Ready" durumuyla doğrulanır ([performance.md](performance.md) §12) |

Yardımcılar: `WebUI/FakeDashboardApiClient.cs` (çağrı kaydı, durum enjeksiyonu), `Business/FakeRepositories.cs` (+5 metot), `WebUI/TestWebUiHost.cs` (dashboard istemcisi ve zaman aşımı parametresi).

### F7 (04.12.2026) — tarayıcı testleri (C# testlerinden AYRI)

Gerçek **Chrome** (Playwright, `channel=chrome`, geçici sanal ortam; projeye bağımlılık eklenmedi), gerçek süreçler (API 7110 + WebUI 7120, HTTPS, Development), canlı veritabanı. Ham rapor: [ui/f7/tarayici-dogrulama-raporu.json](ui/f7/tarayici-dogrulama-raporu.json) · görüntüler: [ui/f7/](ui/f7/)

| Senaryo | Sonuç |
|---|---|
| 5 çözünürlük (1920×1080 · 1440×900 · 1024×768 · 768×1024 · 390×844) | Yatay taşma **0** · 4 KPI + 5 bölüm **9/9 Ready** · 2 grafik çizili (trend 12 ay × 2 veri seti, halka 5 dilim) · ilk 10 kategori/il, 10 ürün satırı |
| Üst çubuk | 5/5 görünür, `position: fixed`; 1.500 px kaydırma sonrası yine üstte · marka bağlantısı "Zonurix Analytics" görünür · `<title>` "Genel Bakış · Zonurix Analytics" |
| Kontrast (WCAG AA, 5 çözünürlükte, görünür etkin metin) | **İlk koşuda 7 ihlal bulundu** (pasif filtre sekmeleri 4,38:1, "Bugün" açıklaması 4,44:1 — `#64748b` gri zeminde) → `text-slate-600` (#475569) yapıldı → **0 ihlal** |
| KPI değişim rozeti | **İlk koşuda 1280–1440 px'te ciro rozeti kartın dışına taşıyordu** (₺9.315.820.007 uzun) → değer satırı `flex-wrap`, rozet `whitespace-nowrap` → her genişlikte tam görünür |
| Filtre: "Son 30 Gün" tıklaması | 9/9 bölümde yükleniyor örtüsü (`aria-busy`) → yeni sayfa `?range=30d`, örtü 0, KPI'lar değişti (628.973 → 106.246 sipariş) |
| Özel aralık formu: 2025 | KPI = API = bağımsız referans: 671.898 · ₺7.515.908.889,11 · 69.837 · ₺12.575,41 · önceki dönem 02.01.2024–31.12.2024 |
| Bugün / Tüm Veri | "Bugün" = 30.11.2026 ve ekranda açıklanıyor · Tüm Veri'de önceki dönem yok → oran yazılmıyor, nedeni şeritte |
| Boş aralık (Aralık 2026) | Tarih değiştirilmedi · "kapsam dışında" uyarısı · 4 bölüm Empty · trend penceredeki veriyle · AOV Empty (tanımsız) |
| Ters aralık | Rose hata şeridi, 9/9 Error, grafik yok, API'ye istek yok |
| API kapalı (yalnız WebUI çalışıyor) | Sayfa **200**, 9/9 **Unavailable**, hiçbir sayı yok, kontrast ihlali 0 |
| Mobil (390) | Çekmece açılıyor, odak içeride, aktif öğe Genel Bakış, Esc kapatıyor · 8 filtre bağlantısı erişilebilir (sekme şeridi yatay kayar) |
| Ağ | Dış istek 0 · **tarayıcıdan API'ye istek 0** (D90) · konsol hatası 0 · başarısız istek 0 |
| Stitch ile yan yana (1280 px, 2×) | [14-karsilastirma-stitch-DB.png](ui/f7/14-karsilastirma-stitch-DB.png); farklar [frontend.md](frontend.md) §8.6 |

## F7.1 eklemeleri (04.12.2026 · 463 / 463 geçti, şarjda · build 0 uyarı / 0 hata)

Önceki 412 testin **hiçbiri değişmedi ve silinmedi** (F7.1 sırasında 4'ü kırmızıya döndü: boş `class=""` yazılıyordu → test değil **kod** düzeltildi, `ShellPreferences.HtmlClass` tercih yoksa `null`). DB gerektirmeyen: 419.

| Dosya | Test | Doğruladığı |
|---|---|---|
| `WebUI/MotionSystemTests.cs` | 51 | **Token tek kaynak** (11 token yalnız `motion-tokens.css`'te tanımlı) · talimat aralıkları (grafik/sayaç 600–900 ms, ötelem 40–70 ms) · Tailwind varsayılan geçişi token'dan · `app.css` dört dosyayı içe alır · **derlenmiş CSS** 11 parça (token, keyframe, `@view-transition`, hareketi azalt medya sorgusu + kullanıcı sınıfı, kompakt kenar çubuğu, ikon kutusu 1em, tuval kabı) ve `@import` yok, azaltılmışta sayfa geçişi kapalı · **betik sırası** motor → … → app.js · 5 motion betiğinde dış URL / `eval` / `new Function` / `innerHTML` / motor dışı `addEventListener` yok · `chart-setup.js` ve `app.js` **modül olarak kaydoluyor** · sayaç `getBoundingClientRect` kullanmıyor · Chart.js varsayılanı nesneyle değiştirilmiyor · **çerez → `<html>` sınıfı** (5 durum, tanınmayan değer yok sayılır) · tercih yokken `<html lang="tr">` · tercih varken sınıf + `aria-pressed=true` + `aria-expanded=false` **ilk çizimde** · Ready KPI'da değişmez kültürde sayaç öznitelikleri + `sr-only` değer · Error/Timeout'ta **sayaç yok, "Tekrar dene" var** · Boş'ta sayaç yok, tekrar dene yok, gerçek sıfır sayaçlı · `CountAttributes` tr-TR kültüründe bile noktalı · lejant düğmeleri yalnız Ready grafikte · katalogda çekmece/modal/akordeon · çekmece `<body>`'ye taşınıyor |

### F7.1 (04.12.2026) — gerçek tarayıcı testleri (C# testlerinden AYRI)

Betik **repoda**: [`tools/browser-validation/f71_motion_validation.py`](../tools/browser-validation/f71_motion_validation.py) (Python + Playwright, yüklü Chrome; projeye bağımlılık eklenmedi). Gerçek süreçler (API 7110 + WebUI 7120, Development), canlı veritabanı.

| Mod | Kapsam | Sonuç |
|---|---|---|
| `live` | 5 çözünürlük × 4 sayfa (taşma, kontrast, durumlar, sayaç = sunucu, grafik sayısı, eksen başlığı, CLS, uzun görev) + 15 etkileşim senaryosu (açılış, sayaç, filtre, grafik, sayfa geçişi, kenar çubuğu, kartlar, mobil menü, hareketi azalt ×2, hızlı filtre, geri/ileri, klavye, dinleyici temizliği, katalog) + konsol/ağ | **75 / 75** · 4 ekran kaydı |
| `apidown` | Yalnız WebUI: Bağlantı yok durumları, sayaç yok, ikon/dürtme, Tekrar dene, kontrast | **9 / 9** · 1 ekran kaydı |

Rapor ve ilk koşularda yakalanıp düzeltilen 3 hata: [ui/f7.1/visual-validation-report.md](ui/f7.1/visual-validation-report.md) · ham: [ui/f7.1/browser-validation.json](ui/f7.1/browser-validation.json).
Performans/kare süresi betikleri: `f71_frontend_perf.py` · `f71_long_frames.py` · `f71_frame_timing.py` ([performance.md](performance.md) §13).

## F8 eklemeleri (04.12.2026 · 650 / 650 geçti, şarjda · build 0 uyarı / 0 hata)

Önceki 463 testten **1 InlineData kaldırıldı, 1 test uyarlandı**, hiçbiri gevşetilmedi: Sipariş Yönetimi artık iskelet değil, canlı veri gösteriyor.

| Önceki test | Önce | Şimdi | Neden |
|---|---|---|---|
| `WebUiPageTests` iskelet sayfa teorisi | `/Orders` + `/SalesIntelligence` | Yalnız `/SalesIntelligence` (−1 vaka) | `/Orders` canlı; ayrıntılı kapsam `OrdersPageTests`'te |
| `WebUiComponentTests.PageSkeletons_ContainNoReadyStateAndNoValues` | Sipariş + Satış iskeletleri | Yalnız Satış iskeleti | `PageSkeletons.Orders()` kaldırıldı |

463 − 1 + 188 = **650**. DB gerektirmeyen: 582 · entegrasyon 65 · ölçüm 3.

| Dosya | Test | Doğruladığı |
|---|---|---|
| `Business/OrderExploreServiceTests.cs` | 74 | Arama türü önekten (`ZN-` / `CUST-` / ad), tek harf ve 100+ karakter reddi, `ZN` tiresiz = ad · tutar sınırları (negatif, > 1 milyar, 3 ondalık, min > max; eşit uçlar aynen) · il 1–81, tanımsız sıralama/yön/durum · sayfa boyutu yalnız 25/50/100 · **sayfa ve özet birer kez** çağrılır, özet ve R11 hesabı (payda 0 → null, yarım yukarı 1 hane) · SP sayfa boyutundan fazla satır dönerse hata · yeni SP hata kodları 50720–50725 → doğrulama kodu · paralel iki çağrıdan biri erişilemez/zaman aşımı · detay: id ≤ 0 DB'ye gitmeden red, yoksa null · **CSV:** formül nötrleme ve tırnaklama, ondalık virgül, ASCII dosya adı, BOM + başlık + CRLF, boş sonuç yalnız başlık, açılış hatası çevrilir ve okuyucu kapatılır, filtre okuyucudan önce doğrulanır, iptalde durur |
| `Api/OrderExplorerApiTests.cs` | 15 | Gerçek HTTP, DB gerekmez: explore 200 (satırlar + toplam + özet) · geçersiz parametre → 400, **repository çağrılmaz** · 503/504 ayrıntı sızdırmaz · detay 200/404/400 · CSV başlıkları, BOM, satırlar · CSV 400/503 **akıştan önce** · 11. istek **429 + Retry-After** + ProblemDetails · eski `/api/orders` sözleşmesi değişmedi |
| `WebUI/OrdersModelTests.cs` | 50 | URL ↔ `OrdersQuery` (ayrıştırma, rota değerleri, API sorgusu, tr-TR kültüründe bile noktalı) · sıralama anahtarları · sayfa boyutları ve CSV sınırı = Business sabitleri · **ekran etiketleri = CSV etiketleri** · 81 il Türk alfabesiyle · baş harfler, tarih biçimi · sayfalama penceresi ve boyut bağlantıları · `orders-explorer.js` statik kuralları · Orders görünümlerinde `Html.Raw` / `<style>` / `@keyframes` / satır içi betik yok, görünüm listesi tam 6 dosya |
| `WebUI/OrdersPageTests.cs` | 25 | WebUI + gerçek API süreçleri (test çiftli repository): satırlar, özet kartları, R11 · API kapalı · 6 sözdizimi hatası **API çağrılmadan** · iş kuralı reddi · boş durum · XSS kodlaması · çipler ve sıfırlama bağlantıları · `aria-sort` · sayfalama penceresi · detay parçası, tam sayfa, 404, 503 · CSV vekili başlıkları ve BOM · 11. CSV → `exportError=limit` · bilinmeyen `exportError` yok sayılır · CSV bağlantısında sayfa yok, 10.000+ uyarısı · betik ve şablonlar · çekmece zaman aşımı 10 sn · Genel Bakış dışa aktarma pasif |
| `Integration/OrderExplorerIntegrationTests.cs` | 24 | Gerçek DB, yalnız okuma; **bağımsız referans** (düz JOIN + `ROW_NUMBER`) ile: 4 sıralama × 2 yön × sayfa 1/37 (il 34) · ondalık tutar sınırları · ad araması "yılmaz", `%` ve `_` harf olarak (0 sonuç) · özet = referans (il 6, 2025) · son sayfa / ötesi / aralık dışı · **D108: LAG ile ters sıra 0** · detay (id 1, 250.000, 1.000.000, 1.999.999 + ilk dönen sipariş: kalem toplamı, R1, satır no, ödeme, il adı) · CSV 10.000 satır ve ilk 100 satır = sayfa · `TurkishCities` = `dbo.Cities` |

### F8 SQL öz-sınaması

`database/10_order_explorer_procedures.sql` `-v SelfTest=1`: geçici `WITHOUT LOGIN` kullanıcıyla: 4 yeni SP'de EXECUTE izinli (4) · beyaz liste dışı sıralama → 50720 (1) · `ufn_FilterOrders` ve `dbo.Orders`'a doğrudan erişim → 229 (2) — **7 / 7**. Diğer hata kodları (50721–50725) ve D108 ters sırası (0) entegrasyon testlerinde ve F8 ölçüm betiğinde. Kullanıcı sonunda silinir.

### F8.2-C (05.12.2026) — son doğrulama

Tam koşu: build 0 hata · **675 / 675** (607 DB'siz + 65 entegrasyon + 3 performans) · 1 dk 52 sn.

Gerçek Chrome (API 7110 + WebUI 7120, Development, canlı veritabanı; bu fazda elle, betik eklenmedi):

| Kontrol | Sonuç |
|---|---|
| CSP / clickjacking | `X-Frame-Options: DENY` · `/`, `/Orders`, `/SalesIntelligence`: 9 betik/stil/görsel kaynağının hepsi yüklendi, yazı tipi hatası 0, dış istek 0 · nonce'lu layout betiği çalıştı · nonce'suz enjekte betik ve `<style>` engellendi (`script-src-elem`, `style-src-elem`) · aynı kökenli `<iframe>` çizilmedi |
| Grafikler | Genel Bakış 2/2 canvas Chart.js ile çizildi (boyalı piksel var) · Satış Analitiği F9'a kadar "Yakında" (grafik beklenmiyor) |
| Animasyonlar | Hareket motoru (`ZN.motion`) kuruldu · Genel Bakış açılışında 66 Web Animation · sayaçlar ara değerden son değere (627.816 → 628.973) |
| Detay çekmecesi | `/Orders/Detail/2000000` 200, `[data-zn-detail]` yerleşti ve görünür |
| CSV indirmesi | Son 30 gün (106.246 kayıt) → gerçek indirme `zonurix-siparisler_20261101-20261130.csv`: 1.507.270 bayt, UTF-8 BOM, başlık + **10.000** satır (sınır), `no-store`, `DENY` |
| Günlük | Gerçek Development sürecinde WebUI günlüğünde `HttpClient` satırı 0; API ve WebUI'de uyarı/hata 0 |

⚠️ Yöntem notu: tarayıcı aracının konsol okuyucusu ve tamponlu `ReportingObserver`, kasıtlı ihlali de göstermedi (pozitif kontrol boş) → sayfa açılışında "ihlal 0" bu iki araçla **kanıtlanmadı**; yerine engellenebilecek her kaynağın yüklendiği ve çalıştığı doğrulandı.

### F8.2-B (05.12.2026) — CSP, sahte içerik, CSV akış hatası, günlük sızıntısı

Yeni: `SecurityHeadersTests` 15 · `CsvStreamFailureTests` 3 · `SensitiveLoggingTests` 3 · `OrdersPageTests` +2 (API kapalıyken uydurma yüzde/tutar/tasarım metni yok; veriyle görünen yüzdeler yalnız API'den: `%0,01` genel pay ve `%90,0` R11). Bulunan gerçek açık: WebUI `HttpClient` günlüğü arama metnini yazıyordu → `System.Net.Http.HttpClient: Warning` ([security.md](security.md) S9).

### F8.2-A (05.12.2026) — D108 kapısı kurulum senaryoları

| Senaryo | Komut | Beklenen | Sonuç |
|---|---|---|---|
| Başarısız kurulum (ihlal oturuma özel `SESSION_CONTEXT` ile simüle; veri yazılmaz) | `sqlcmd … -v SelfTest=0 -i database\tests\10_d108_gate_failure_test.sql` | Çıkış 1, Msg 50713; [`10_d108_gate_state.sql`](../database/tests/10_d108_gate_state.sql) önce = sonra | **Çıkış 1 · 50713 · 5 nesnenin tanım SHA-256'sı, `modify_date` ve 13 izin birebir aynı** |
| Başarılı kurulum | `sqlcmd … -v SelfTest=1 -i database\10_order_explorer_procedures.sql` | Çıkış 0, kapı "ters sıra 0", öz-sınama 7/7 | **Çıkış 0 · 7/7 · 5 tanım SHA-256'sı ve 13 izin öncekiyle aynı** (yalnız `modify_date` yenilendi) |

Statik: `DatabaseScriptTests` +2 (kapı `:on error exit`'ten sonra, ilk nesne ve izinden önce, tek 50713; test kancası yalnız sayıya ekler; başarısız senaryo betiği yazma komutu içermez).

### F8 (04.12.2026) — gerçek tarayıcı testleri (C# testlerinden AYRI)

Betik **repoda**: [`tools/browser-validation/f8_order_explorer_validation.py`](../tools/browser-validation/f8_order_explorer_validation.py) (Python + Playwright, yüklü Chrome 158). Gerçek süreçler (API 7110 + WebUI 7120), canlı veritabanı.

| Mod | Kapsam | Sonuç |
|---|---|---|
| `live` | 5 çözünürlük (liste + çekmece görüntüsü, taşma, kontrast) · B0–B17: hareket anahtarları, otomatik gönderme, il seçimi durumu koruyor, Enter ile arama, çipler ve sıfırlama, tutar sıralaması, sonraki sayfa / boyut, geri-ileri, çekmece odağı + Esc + önbellek, yarış, klavye, bağlantı kesilince Erişilemiyor → Tekrar dene, 15 sn gecikmede zaman aşımı, CSV (BOM, başlık, Türkçe etiket, sıralama, kilit), bozuk URL, API 400 mesajı, hareketi azalt, JS kapalı tam sayfa · C1–C3 süreler · konsol/ağ (kasıtlı hatalar ayrı) | **52 / 52** · 1 ekran kaydı |
| `apidown` | Yalnız WebUI: liste ve çekmece Erişilemiyor durumları, kontrast | **9 / 9** · 1 ekran kaydı |

Ham sonuç: [ui/f8/browser-validation.json](ui/f8/browser-validation.json) · [ui/f8/browser-validation-apidown.json](ui/f8/browser-validation-apidown.json) · görüntüler [ui/f8/screenshots/](ui/f8/screenshots/) · kayıtlar [ui/f8/recordings/](ui/f8/recordings/). Süreler [performance.md](performance.md) §14.4.

## F9-A eklemeleri (05.12.2026 · ilgili testler 217 + 56 geçti, şarjda · build 0 uyarı / 0 hata)

Önceki 675 testten **hiçbiri gevşetilmedi**; tek uyarlama: `SalesIntelligenceService` kurucusu `IDashboardRepository` aldı → `SalesIntelligenceServiceTests` test çiftini geçirir (iddialar aynı). Test çiftleri genişledi (`FakeRepositories.cs`: dönem başına KPI/tekrar oranı, hata fırlatma, çağrı aralıkları).

675 + 41 = **716** (F9-A tarihsel koşusu; listeden sayıldı). F10-B2.1 tam koşusu: **724/724**, 0 skip.

| Dosya | Test | Doğruladığı |
|---|---|---|
| `Business/SalesIntelligenceF9ServiceTests.cs` | 17 | S1: 20 satır sınırı (21 → hata), doğrulama DB'ye gitmeden · veri kaynağı hatası → `AnalyticsUnavailableException` · S3: ay ekseni, eksik (ay, kategori) gerçek 0, kısmi aylar, boş sonuç, 5'ten fazla kategori → hata · S6: D86 değişimleri, iki dönemin aralıkları ve iptal belirteci, kapsam dışı dönemde değişim yok, karşılaştırma 0 → `null`, yuvarlama teorisi, müşteri başına ciro 5,005 → 5,01, iki dönemin doğrulaması |
| `Api/SalesIntelligenceF9ApiTests.cs` | 13 | Gerçek HTTP, DB gerekmez: 3 ucun 200 gövdesi (camelCase, ISO tarih, enum sayı, **e-posta yok**) · boş sonuç 200 · ters / uzun / bozuk aralık → 400, **repository çağrılmaz** · karşılaştırma dönemi hatası `compareStartDate/compareEndDate` adlarıyla · 503/504 ayrıntı sızdırmaz · POST/PUT/DELETE 405 · Swagger'da 3 yol ve SP adları |
| `Integration/SalesIntelligenceF9IntegrationTests.cs` | 10 | Gerçek DB, yalnız okuma: S1 ve S3 365d + tüm veri **bağımsız referans hash'iyle** ([F9_verify.txt](perf/results/F9_verify.txt)) · seri toplamı = kategori cirosu, pay = KPI cirosuna oran · dönem karşılaştırması = KPI ve tekrar oranı uçlarının rakamları (2025: 671.898 · ₺7.515.908.889,11 · ₺12.575,41) · boş aralık · DTO ↔ SP sonuç kolonları · izin yalnız `app_salespulse_reader` |
| `DataAccess/DatabaseScriptTests.cs` | +1 | `11_sales_intelligence_procedures.sql`: tam 2 SP, her birinde TD15 ipucu, 50701–50703, R1 filtresi, bitiş günü dahil · `TOP (20)`, `CategoryRank <= 5` · dinamik SQL / indeks / şema / yazma komutu yok (dizgi sabitleri ayıklanarak) · 2 GRANT, yalnız EXECUTE, yalnız rol |

**Çalıştırılan (talimat: yalnız ilgili testler):** Business + API + Dashboard + mimari **217 / 217** · DB betikleri + entegrasyon (`DatabaseScriptTests`, `SalesIntelligenceF9IntegrationTests`, `DashboardF7IntegrationTests`, `StoredProcedureIntegrationTests`, `ApiHttpIntegrationTests`) **56 / 56**. Tam koşu bu fazda yapılmadı.

Koşunun yakaladığı test hatası: statik betik testi `PRINT` mesajındaki "EXECUTE (app_…" metnini dinamik SQL sandı → iddialar dizgi sabitleri ayıklanmış kodu ölçüyor (kural gevşetilmedi).

### F9-A SQL öz-sınaması

`database/11_sales_intelligence_procedures.sql` `-v SelfTest=1`: geçici `WITHOUT LOGIN` kullanıcıyla: 2 yeni SP'de EXECUTE (2) · ters aralık → 50702 (1) · > 1.100 gün → 50703 (1) · `dbo.Customers`'a doğrudan SELECT → 229 (1) — **5 / 5**. Kullanıcı sonunda silinir.

## F10-B1 eklemeleri (07.12.2026)

Case D11 için mevcut `usp_GetTopProducts` ve ciro sıralaması değiştirilmedi; bağımsız `usp_GetTopProductsByUnits` + API + Dashboard tablosu eklendi.

| Doğrulama | Sonuç |
|---|---|
| `database/12_top_products_by_units.sql` `SelfTest=1` | **3/3**: EXECUTE, ters tarih 50702, doğrudan tablo SELECT reddi 229 |
| İlgili DB'siz testler (`DashboardF7ServiceTests`, `DashboardF7ApiTests`, `DashboardPageTests`, `DashboardModelTests`, `DatabaseScriptTests`) | **116/116** |
| Gerçek DB `DashboardF7IntegrationTests` | **14/14**; bağımsız referans sorgusu ile adet sırası, R1 ciro ve ciro payı birebir |

F10-B1 sırasında F9 gerçek Chrome doğrulaması ve tam test paketi çalıştırılmadı; bu kapı F10-B2.1'de tamamlandı ve aşağıdaki kanıtla matrise işlendi.

## F10-B2.1 eklemeleri (07.12.2026)

| Doğrulama | Sonuç |
|---|---|
| Temiz build | **0 hata / 0 uyarı** |
| Tam otomatik regresyon | **724/724 geçti**, 0 skip |
| Gerçek Chrome / hareket ve responsive | **75/75**; 5 çözünürlük, 10/10 Dashboard bölümü, grafik, filtre, animasyon, klavye ve hareketi azaltma |
| Chrome güvenlik/ağ | CSP ihlali 0, konsol/JS hatası 0, başarısız ağ isteği 0, dış istek 0 |
| Sales Intelligence + D11 özel doğrulaması | S1–S6 içerik/Ready, D11 10 satır, filtreler ve 5 responsive görünüm: `docs/ui/f10-b2/` |
| D11 SQL ölçümü | 1 ısınma + 7 ölçüm; medyan 101,869 ms; `docs/perf/results/F10B2_d11_sql_*` |
| D4 | Arama/bildirim/profil üst barda; arama/bildirim açıkça pasif, profil “Yerel kullanıcı”; orijinal Case görsel şartı ✅ |
