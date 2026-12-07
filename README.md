# Zonurix Analytics — E-Commerce Analytics Platform

> *Intelligence Through Data*
> Ürün adı: **Zonurix Analytics** (F7, D83) · case adı: **SalesPulse Dapper** · teknik ad: **ZoeNur Analytics** (solution, projeler, veritabanı — değişmedi)
> M&Y Yazılım Eğitim Akademi · 7. Proje — Dapper Case

## Vizyon

Zonurix Analytics, milyonlarca siparişlik e-ticaret verisini analiz ederek satış eğilimlerini, müşteri davranışlarını, ürün/kategori performansını ve bölgesel satışları tek panelde sunan bir analitik ve karar destek platformudur.

## Projenin amacı

Yalnızca listeleme değil; **verimli SQL, Dapper ile veri erişimi, sunucu taraflı filtreleme/sayfalama ve ölçülebilir sorgu optimizasyonu** becerilerini göstermek. Raporlar canlı veritabanı sorgularından üretilir.

## Case ve teşekkür

Bu proje, M&Y Yazılım Eğitim Akademisi kapsamında aldığım eğitim sırasında çalıştığım **SalesPulse Dapper Case** gereksinimleri temel alınarak hazırlanmıştır. Eğitim sürecindeki katkıları ve yönlendirmeleri için **Murat Yücedağ** ve **Erhan Gündüz**'e teşekkür ederim. Zonurix Analytics, case gereksinimlerini kendi mimari kararlarım, faz planım ve geliştirme sürecim doğrultusunda uyguladığım kişisel projedir.

## Mevcut durum

> ⚠️ Altyapı (F0), şema (F1), sentetik veri (F2), SQL performans çalışması (F3–F4), Dapper veri erişim + iş katmanı (F5), REST API (F5b), ön yüz temeli (F6), plan kararlılığı (F6.2), **Genel Bakış (F7)**, hareket sistemi (F7.1), **Sipariş Yönetimi / Order Explorer (F8)** ve **Sales Intelligence (F9)** tamamlandı. F10-B2.1 build/test/tarayıcı kanıtı ve F10-C closeout hazır; P6–P9 GitHub teslimatı doğrulandı. G3 AI kullanım kanıtı repository'de UNVERIFIED durumundadır.

| Hazır | Henüz yok |
|---|---|
| 6 projeli solution, katman referansları | — |
| Veritabanı şeması: 8 tablo, kısıtlar, 57 kısıt testi | Uygulama login'i `salespulse_app` (onay bekliyor) |
| **2.000.000 sipariş** · 3.614.558 kalem · 100.000 müşteri (sentetik) | — |
| Tablolar arası 19 tutarlılık kuralı + 22 dağılım testi | — |
| **16 stored procedure** + 1 satır içi filtre fonksiyonu (F7'de +5, F8'de +4, F9'da +2, D11'de +1) · 3 performans indeksi · en düşük yetkili rol · **plan kararlılığı** (F6.2: `OPTIMIZE FOR UNKNOWN`, `AUTO_CLOSE OFF`) | — |
| **Dapper repository'leri (3) + iş servisleri (3)** (F7'de dashboard repository/servisine 5 metot; F8'de sipariş listesi, özet, detay, CSV): doğrulama, SP hata çevirisi, iptal; sonuçlar F3 referansıyla birebir | — |
| Ölçülmüş optimizasyon: A → nihai, ×9–×111 (5/5 hedef) | — |
| Bağlantı fabrikası ve DI altyapısı | — |
| **REST API:** 16 yalnızca GET kullanan raporlama ucu + ping (F7'de +5, F8'de +3, F9'da +3, F10-B1'de D11), ProblemDetails hata zinciri (400/404/429/503/504), CSV ucunda hız sınırı, Swagger (Development) — [docs/api.md](docs/api.md) | — |
| **Ön yüz (F6):** Stitch D-B tasarım sistemi (Tailwind v3.4, yerel font ve ikonlar, CDN yok) · kenar çubuğu + üst bar + mobil çekmece · bileşenler · Chart.js — [docs/frontend.md](docs/frontend.md) | — |
| **Genel Bakış (F7/F10-B1):** 4 KPI (önceki döneme göre değişim yalnız gerçek önceki dönem varsa) · 12 aylık trend · ilk 10 kategori · ilk 10 il · durum dağılımı · ciroya göre ilk 10 ürün · satış adedine göre bağımsız ilk 10 ürün (D11) · verinin son gününe sabitlenmiş tarih filtresi · bölüm durumları (yükleniyor/hazır/boş/hata/erişilemiyor/zaman aşımı) | Harita detayı (pasif) · Genel Bakış'ta dışa aktarma yok (D116) |
| **Sipariş Yönetimi (F8):** tarih, il, durum, tutar filtreleri + çipler · sipariş no / müşteri no / müşteri adı araması · 4 kolonda iki yönlü sıralama · sunucu taraflı sayfalama (25/50/100) · özet kartları ve Başarılı Tamamlanma Oranı · tembel yüklenen detay çekmecesi · en fazla 10.000 satırlık güvenli CSV — [docs/frontend.md](docs/frontend.md) §10 · görüntüler [docs/ui/f8/](docs/ui/f8/) | PDF / Excel (kapsam dışı) |
| **724 otomatik test** (F10-B2.1 tam koşusu: 724/724, 0 skip) + gerçek tarayıcı doğrulaması (5 ekran boyutu; F10-B2.1: 75/75) | — |

Ayrıntı: [docs/roadmap.md](docs/roadmap.md) · Case uyumu: [docs/case-compliance.md](docs/case-compliance.md)

## Teknoloji yığını

C# · .NET 8 (`net8.0`) · ASP.NET Core MVC + Web API · Dapper · Microsoft SQL Server (Express) · Razor Views, ViewComponents, Partial Views · Tailwind CSS · Chart.js · xUnit · Git/GitHub.
Paket sürümleri: [docs/decisions.md](docs/decisions.md#paket-sürümleri)

## Mimari

```
Entity ← DataAccess ← Business ← API        WebUI → Entity (+ Typed HttpClient → API)
```

WebUI veriye yalnızca API üzerinden ulaşır. Ayrıntı: [docs/architecture.md](docs/architecture.md)

## Tablo ilişkileri

```
Categories 1─* Products 1─* OrderDetails *─1 Orders 1─1 Payments
Cities 1─* Customers 1─* Orders          Cities 1─* Orders (ShipCityId)
```

- **Orders** sipariş anındaki teslimat adresini ve ilini saklar; müşterinin güncel adresi **Customers**'tadır.
- **OrderDetails** bileşik anahtarlıdır (`OrderId`, `LineNumber`); `LineTotal` ve `Orders.TotalAmount` hesaplanan kolonlardır.
- **Payments** sipariş başına tektir; durumu (Beklemede/Tahsil Edildi/İade Edildi/İptal) sipariş durumundan bağımsızdır.
- **SeedRuns** veri üretiminin kaydıdır.

ER diyagramı, kolonlar, kısıtlar ve finansal tanımlar: [docs/database-schema.md](docs/database-schema.md)

## Veri üretim yöntemi

> ⚠️ **Tüm müşteri, sipariş ve adres verileri sentetiktir.** Gerçek kişi bilgisi, gerçek telefon numarası veya gerçek e-posta alan adı kullanılmaz (yalnız `example.com` / `example.org`). Dağılımlar **model varsayımıdır**, gerçek pazar istatistiği değildir.

- Veri modeli ve üretim kodu yapay zekâ desteğiyle hazırlandı (case §03).
- **Set tabanlı T-SQL** ([database/02_seed.sql](database/02_seed.sql)): 36 ay (2023-12-01 → 2026-11-30), tohum `20261201`, `AnchorDate` 2026-12-01.
- **Deterministik:** aynı tohum + tarih + parametreler → bayt bayt aynı veri; `dbo.SeedRuns` her üretimi kaydeder.
- **Gerçekçilik:** nüfusla ağırlıklandırılmış iller, bireysel/kurumsal müşteriler, tek seferlik ve düzenli alıcılar, kategori fiyat bantları, ürün popülerliği, mevsimsellik (Kasım/Efsane Cuma, Aralık), haftanın günü, indirim, kargo, iptal ve iade, ödeme yöntemleri.
- **Doğrulama:** 19 tablolar arası tutarlılık kuralı + 22 dağılım testi.
- 2.000.000 siparişin üretimi bu makinede ~100 saniye sürdü.

Varsayımlar, sonuçlar ve tekrar üretilebilirlik kanıtı: [docs/data-generation.md](docs/data-generation.md)

## Performans bulguları

2.000.000 sipariş, SQL Server 2022 **Express** (paralel plan yok, DOP 1), sıcak önbellek, 1 ısınma + 7 ölçüm, medyan. Her aşamanın sonucu başlangıç sorgusuyla birebir aynı (doğrulandı).

| Sorgu | Başlangıç (A) | Nihai | Hızlanma | Mantıksal okuma |
|---|---|---|---|---|
| Dashboard KPI'ları | 2.246 ms | **34 ms** | ×65 | 3.669.966 → 4.287 |
| Order Explorer, sayfa 1 | 145 ms | **1,3 ms** | ×111 | 43.086 → 749 |
| Order Explorer, sayfa 1.000 | 275 ms | **18 ms** | ×15 | 520.734 → 861 |
| İlk 10 kategori | 2.185 ms | **235 ms** | ×9 | 3.256.666 → 6.388 |
| Tekrar alışveriş oranı | 402 ms | **25 ms** | ×16 | 85.052 → 3.307 |

**Ne işe yaradı:**
- Sorguyu yeniden yazmak: `COUNT(DISTINCT)` ve Table Spool kaldırıldı, sipariş düzeyinde ön toplama, Order Explorer'da önce sayfa anahtarları.
- 1 rowstore indeks: Order Explorer.
- 2 nonclustered columnstore indeks: batch mode, Express'te de çalışıyor.

**Ne işe yaramadı:**
- Özgün sorgulara indeks eklemek bazılarını yavaşlattı.
- İki aday indeks fayda sağlamadığı için alınmadı.
- Stored procedure'e taşımak tek başına hız kazandırmadı.

C# veri erişim katmanı (Dapper) ve HTTP katmanı bu sürelere kayda değer bir ek yük getirmedi: Dapper ile HTTP yanıtı aynı koşuda ölçüldüğünde fark ölçüm oynaklığı içinde (~0–1 ms en küçük değerlerde). Süreyi belirleyen SQL; en ağır uç ilk 10 kategori (~0,3 sn).

**Plan kararlılığı (F6.2):** stored procedure planı ilk çağrının tarih aralığına göre derleniyordu (parameter sniffing): boş bir aralık önce gelirse ilk 10 kategori **7,5 sn**, KPI ve tekrar oranı ~0,5 sn sürüyordu. Tarih alan üç rapora `OPTION (OPTIMIZE FOR UNKNOWN)` eklendi ve veritabanında `AUTO_CLOSE` kapatıldı; artık her sorgunun tek planı var ve hangi aralık önce gelirse gelsin 365 günlük rapor 26–231 ms (SQL, Dapper ve HTTP'de ölçüldü, sonuçlar birebir aynı). Bedeli: tüm veri aralığında en iyi plana göre %7–17 yavaş.

**Genel Bakış (F7):** beş yeni sorgunun her biri 365 günde ≤ 225 ms (SQL, en kötü derleme sırası); sayfa 8 paralel API çağrısıyla dolar, tek kullanıcıda 365 gün **0,33 sn**, tüm veri 0,78 sn. Sınır: SQL Express'in sorgu belleği (5,2 GB) nedeniyle **8 eşzamanlı** açılışta istekler kuyruğa giriyor (sayfa ~1,4 sn) — TD18, öneri aşamasında.

**Sipariş Yönetimi (F8):** yeni indeks olmadan, tek filtre fonksiyonu + `OPTION (RECOMPILE)` ile: ilk sayfa (365 gün) **10 ms**, sayfa 1000 **16 ms** (hedef ≤ 50 / ≤ 100); 10.000 satırlık CSV ~0,2 sn. Tarih dışı sıralamalar daha yavaş ve açıkça yazılı: sipariş no sıralaması ilk sayfada ~0,26 sn (TD20).

Ayrıntı: [docs/performance.md](docs/performance.md)

## Yerel kurulum

### Gereksinimler

- .NET SDK **9.0.313** (`global.json` ile sabit) ve .NET **8** runtime
- Visual Studio 2022 17.14+ (isteğe bağlı)
- SQL Server 2022 Express ve `sqlcmd`
- Güvenilir HTTPS geliştirme sertifikası: `dotnet dev-certs https --trust`

### Veritabanı

```powershell
$S = "MEHMET\SQLEXPRESS"   # kendi sunucunuz
# 1) Şema (güvenli, tekrar çalıştırılabilir)
sqlcmd -S $S -E -I -C -b -f 65001 -v DatabaseName=ZoeNurAnalyticsDb -i database\01_schema.sql
# 2) Veri üretimi (~100 sn; tamamlanmışsa no-op, yarım kalmışsa kaldığı yerden devam eder)
sqlcmd -S $S -E -I -C -b -f 65001 -i database\02_seed.sql -v DatabaseName=ZoeNurAnalyticsDb AnchorDate=2026-12-01 SeedValue=20261201 MonthsCovered=36 CustomerCount=100000 ProductCount=5000 OrderCount=2000000 BatchSize=250000 StopAfterBatches=0
# 3) Tutarlılık ve dağılım kontrolleri (veri değiştirmeden)
sqlcmd -S $S -E -I -C -b -f 65001 -d ZoeNurAnalyticsDb -i database\07_consistency_checks.sql
sqlcmd -S $S -E -I -C -b -f 65001 -d ZoeNurAnalyticsDb -v Fingerprint=0 -i database\tests\02_seed_integrity_tests.sql
# 4) Performans indeksleri, stored procedure'ler, uygulama rolü (repo kökünden)
sqlcmd -S $S -E -I -C -b -f 65001 -d ZoeNurAnalyticsDb -i database\04_indexes.sql -v Profile=FINAL
sqlcmd -S $S -E -I -C -b -f 65001 -d ZoeNurAnalyticsDb -i database\05_procedures.sql
$env:SALESPULSE_APP_PASSWORD = 'unused'   # CreateLogin=0 iken kullanılmaz
sqlcmd -S $S -E -I -C -b -f 65001 -d ZoeNurAnalyticsDb -i database\08_app_login.sql -v CreateLogin=0 SelfTest=1
# 5) F7 Genel Bakış prosedürleri (rolden sonra; izin yalnız app_salespulse_reader'a)
sqlcmd -S $S -E -I -C -b -f 65001 -d ZoeNurAnalyticsDb -v SelfTest=1 -i database\09_dashboard_procedures.sql
# 6) F8 Sipariş Yönetimi prosedürleri (rolden sonra; SelfTest=0 yalnız kurar)
sqlcmd -S $S -E -I -C -b -f 65001 -d ZoeNurAnalyticsDb -v SelfTest=1 -i database\10_order_explorer_procedures.sql
# 7) F9 ve F10-B1 rapor prosedürleri (rolden sonra)
sqlcmd -S $S -E -I -C -b -f 65001 -d ZoeNurAnalyticsDb -v SelfTest=1 -i database\11_sales_intelligence_procedures.sql
sqlcmd -S $S -E -I -C -b -f 65001 -d ZoeNurAnalyticsDb -v SelfTest=1 -i database\12_top_products_by_units.sql
```

Login oluşturma (`CreateLogin=1`) güçlü bir şifreyi yalnız `SALESPULSE_APP_PASSWORD` ortam değişkeninden okur; şifre hiçbir dosyaya yazılmaz.

Kısıt testleri (`tests/01`) yalnız **boş** şemada çalışır; bu yüzden ayrı test veritabanı `ZoeNurAnalyticsTestDb`'de koşar ([docs/testing.md](docs/testing.md)).

İlk kurulumda SQL şema testleri için ayrı ve boş test veritabanı hazırlayın; mevcut pilot test veritabanını silmeyin veya boşaltmayın:

```powershell
sqlcmd -S $S -E -I -C -b -f 65001 -v DatabaseName=ZoeNurAnalyticsTestDb -i database\01_schema.sql
sqlcmd -S $S -E -I -C -b -f 65001 -d ZoeNurAnalyticsTestDb -i database\tests\01_schema_integrity_tests.sql
```

Test veritabanı kapsamı ve pilot veri uyarısı: [docs/database-schema.md](docs/database-schema.md) §7.

### Bağlantı cümlesi (User Secrets)

Gizli bilgi repoda tutulmaz. API projesinde tanımlayın:

```powershell
dotnet user-secrets set "ConnectionStrings:ZoeNurAnalyticsDb" "<bağlantı cümlesi>" --project src/ZoeNurAnalytics.API
```

> Geliştirmede Windows kimlik doğrulaması kullanılır (`Integrated Security=True`); şifre gerekmez. Repository'ler bu bağlantıyı kullanır; veritabanı testleri de aynı User Secrets kaydını okur. Uygulama bağlantısı her zaman `ZoeNurAnalyticsDb`'yi gösterir; test veritabanı yalnız SQL testleri içindir.

### Build ve test

```powershell
dotnet build ZoeNurAnalytics.sln
dotnet test  ZoeNurAnalytics.sln                                                        # F10-B2.1: 724/724, 0 skip
dotnet test  ZoeNurAnalytics.sln --filter "Category!=Integration&Category!=Performance"  # DB gerektirmeyen testler
dotnet test  ZoeNurAnalytics.sln --filter "Category=Integration"                         # gerçek DB, veri değiştirmeden
dotnet test  ZoeNurAnalytics.sln --filter "Category=Performance"                         # ölçüm; tek başına çalıştırın
```

Veritabanı testleri bağlantı bulamazsa **başarısız** olur (atlanmış görünmez). Ayrıntı: [docs/testing.md](docs/testing.md).

### Çalıştırma

İki ayrı terminalde:

```powershell
dotnet run --project src/ZoeNurAnalytics.API   --launch-profile https   # https://localhost:7110/swagger
dotnet run --project src/ZoeNurAnalytics.WebUI --launch-profile https   # https://localhost:7120
```

API uçları (yalnız GET, tarihler `yyyy-MM-dd`, iki uç dahil). Ayrıntılı sözleşme ve hata kodları: [docs/api.md](docs/api.md)

```
GET /api/dashboard/kpis?startDate=2025-01-01&endDate=2025-12-31
GET /api/orders?startDate=2025-01-01&endDate=2025-12-31&cityId=34&status=3&pageNumber=1&pageSize=50
GET /api/sales-intelligence/top-categories?startDate=2025-01-01&endDate=2025-12-31
GET /api/sales-intelligence/repeat-customer-rate?startDate=2025-01-01&endDate=2025-12-31
GET /api/dashboard/data-coverage
GET /api/dashboard/sales-trend?startDate=2025-01-01&endDate=2025-12-31
GET /api/dashboard/top-cities?startDate=2025-01-01&endDate=2025-12-31
GET /api/dashboard/order-status-distribution?startDate=2025-01-01&endDate=2025-12-31
GET /api/dashboard/top-products?startDate=2025-01-01&endDate=2025-12-31
GET /api/dashboard/top-products-by-units?startDate=2025-01-01&endDate=2025-12-31
```

WebUI açılış sayfası **Genel Bakış**'tır (varsayılan aralık: yılbaşından verinin son gününe, 01.01–30.11.2026; adres parametreleri `?range=today|7d|30d|90d|365d|ytd|all|custom&start=&end=`). Her sayfanın kenar çubuğunda API bağlantı durumu görünür (ayrıntı: **Sistem Durumu**, `/Home`); API kapalıysa sayfalar yine açılır, rozet "Bağlı değil" der.

**Ön yüz CSS'i** (Tailwind CSS v3.4 Standalone CLI, Node.js gerekmez). Derlenmiş `app.css` depoda olduğu için yalnız stil değiştirirken gerekir:

```powershell
./tools/tailwind/tailwind.ps1 -Install   # CLI'ı indir + SHA-256 doğrula (bir kez)
./tools/tailwind/tailwind.ps1 -Watch     # geliştirme sırasında
```

**Hareket sistemi (F7.1).** Bütün ekranlar ortak token'lı animasyon ve etkileşim dilini kullanır (sayfa geçişleri, KPI sayaçları, grafik geçişleri, kompakt kenar çubuğu, yükleniyor geri bildirimi, çekmece/modal). Üst çubuktaki düğme ya da işletim sistemi tercihi **hareketi azaltır**; içerik animasyona bağlı değildir. Kurallar: [docs/design/MOTION_SYSTEM.md](docs/design/MOTION_SYSTEM.md). Gerçek tarayıcı doğrulaması (uygulamalar çalışırken, Python + Playwright + yüklü Chrome; proje bağımlılığı değildir):

```powershell
python tools/browser-validation/f71_motion_validation.py live      # 5 çözünürlük + etkileşimler → docs/ui/f7.1/
python tools/browser-validation/f71_motion_validation.py apidown   # yalnız WebUI çalışırken
```

## Yol haritası

F0 Altyapı → F1 Şema → F2 Veri üretimi → F3 İlk ölçüm → F4 İndeks + SP → F5 DataAccess/Business → F5b API → F6 UI kabuğu → F7 Dashboard ✅ → F7.1 Hareket sistemi ✅ → F8 Order Explorer ✅ → F9 Sales Intelligence → F10 Teslim.
Ayrıntı ve durum: [docs/roadmap.md](docs/roadmap.md)

## Teknik sınırlamalar

- .NET 8 ve SDK 9 desteği **10.11.2026'da sona erdi**; Akademi gereği korunuyor. Yayın öncesi .NET 10 LTS değerlendirilecek ([TD1–TD3](docs/decisions.md#teknik-borç)).
- Uygulama yalnızca **yerel geliştirme ortamında** çalışır (localhost); kimlik doğrulama yoktur.
- SQL Server Express sınırları (10 GB veri dosyası, ~1,4 GB tampon bellek) ölçüm sonuçlarını etkiler. Mevcut veri dosyası 712 MB (%6,95). Sunucu RTM sürümünde, güncelleme F3 öncesi bakım planıyla ele alınacak (TD10).
- Tüm müşteri ve sipariş verileri **sentetiktir**; gerçek kişi bilgisi kullanılmaz.

## Teslim kanıtları ve GitHub paketi

F10-B2.1 gerçek Chrome sonuçları (Dashboard + Sales Intelligence, 5 görünüm): [docs/ui/f10-b2/](docs/ui/f10-b2/). Önceki faz kanıtları: [docs/ui/f7/](docs/ui/f7/), [docs/ui/f7.1/](docs/ui/f7.1/) ve [docs/ui/f8/](docs/ui/f8/).

P2 kurulum adımları bu README'dedir. P6–P9 GitHub teslim kanıtı ve manifest: [docs/delivery/F10-C_GITHUB_DELIVERY.md](docs/delivery/F10-C_GITHUB_DELIVERY.md). Bağımsız audit: [docs/delivery/FINAL_INDEPENDENT_AUDIT.md](docs/delivery/FINAL_INDEPENDENT_AUDIT.md). Mevcut teslim commit’i `HEAD == origin/main`; closeout doküman güncellemeleri ajan tarafından commit edilmemiştir.
