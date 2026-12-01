# SalesPulse — E-Commerce Analytics Platform

> **SalesPulse Dapper** · teknik ad: **ZoeNur Analytics**
> M&Y Yazılım Eğitim Akademi · 7. Proje — Dapper Case

## Vizyon

SalesPulse, milyonlarca siparişi olan bir e-ticaret işletmesinin satış eğilimlerini, müşteri davranışlarını, ürün/kategori performansını ve bölgesel satışlarını tek panelden izlemesini sağlayan **salt okunur** bir analitik ve karar destek uygulamasıdır.

## Projenin amacı

Yalnızca listeleme değil; **verimli SQL, Dapper ile veri erişimi, sunucu taraflı filtreleme/sayfalama ve ölçülebilir sorgu optimizasyonu** becerilerini göstermek. Raporlar canlı veritabanı sorgularından üretilir.

## Mevcut durum

> ⚠️ Altyapı (F0), şema (F1) ve sentetik veri (F2) tamamlandı. Uygulama henüz veriyi **okumuyor** (F5); performans ölçümü yapılmadı (F3).

| Hazır | Henüz yok |
|---|---|
| 6 projeli solution, katman referansları | Performans ölçümleri (F3–F4) |
| Veritabanı şeması: 8 tablo, kısıtlar, 57 kısıt testi | Performans indeksleri ve stored procedure'ler (F4) |
| **2.000.000 sipariş** · 3.614.558 kalem · 100.000 müşteri (sentetik) | Veriyi okuyan repository ve API uçları (F5) |
| Tablolar arası 19 tutarlılık kuralı + 22 dağılım testi | — |
| Bağlantı fabrikası ve DI altyapısı | — |
| API `GET /api/system/ping`, Swagger (Development) | Dashboard, Order Explorer, Sales Intelligence (F7–F9) |
| WebUI → API Typed HttpClient bağlantısı | Tailwind / Stitch tasarımının uygulanması (F6) |
| 24 otomatik test | — |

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
# 3) Tutarlılık ve dağılım kontrolleri (salt okunur)
sqlcmd -S $S -E -I -C -b -f 65001 -d ZoeNurAnalyticsDb -i database\07_consistency_checks.sql
sqlcmd -S $S -E -I -C -b -f 65001 -d ZoeNurAnalyticsDb -v Fingerprint=0 -i database\tests\02_seed_integrity_tests.sql
```

Kısıt testleri (`tests/01`) yalnız **boş** şemada çalışır; bu yüzden ayrı test veritabanı `ZoeNurAnalyticsTestDb`'de koşar ([docs/testing.md](docs/testing.md)).

### Bağlantı cümlesi (User Secrets)

Gizli bilgi repoda tutulmaz. API projesinde tanımlayın:

```powershell
dotnet user-secrets set "ConnectionStrings:ZoeNurAnalyticsDb" "<bağlantı cümlesi>" --project src/ZoeNurAnalytics.API
```

> Veritabanı dolu (F2), ancak API henüz veritabanına bağlantı açmaz (repository'ler F5'te); bu anahtar şimdilik yalnızca açılış doğrulaması içindir. Uygulama bağlantısı her zaman `ZoeNurAnalyticsDb`'yi gösterir; test veritabanı yalnız SQL testleri içindir.

### Build ve test

```powershell
dotnet build ZoeNurAnalytics.sln
dotnet test  ZoeNurAnalytics.sln
```

### Çalıştırma

İki ayrı terminalde:

```powershell
dotnet run --project src/ZoeNurAnalytics.API   --launch-profile https   # https://localhost:7110/swagger
dotnet run --project src/ZoeNurAnalytics.WebUI --launch-profile https   # https://localhost:7120
```

WebUI ana sayfası API bağlantı durumunu gösterir. API kapalıysa kontrollü bir uyarı görünür.

## Yol haritası

F0 Altyapı → F1 Şema → F2 Veri üretimi → F3 İlk ölçüm → F4 İndeks + SP → F5 DataAccess/Business → F5b API → F6 UI kabuğu → F7 Dashboard → F8 Order Explorer → F9 Sales Intelligence → F10 Teslim.
Ayrıntı ve durum: [docs/roadmap.md](docs/roadmap.md)

## Teknik sınırlamalar

- .NET 8 ve SDK 9 desteği **10.11.2026'da sona erdi**; Akademi gereği korunuyor. Yayın öncesi .NET 10 LTS değerlendirilecek ([TD1–TD3](docs/decisions.md#teknik-borç)).
- Uygulama yalnızca **yerel geliştirme ortamında** çalışır (localhost); kimlik doğrulama yoktur.
- SQL Server Express sınırları (10 GB veri dosyası, ~1,4 GB tampon bellek) ölçüm sonuçlarını etkiler. Mevcut veri dosyası 712 MB (%6,95). Sunucu RTM sürümünde, güncelleme F3 öncesi bakım planıyla ele alınacak (TD10).
- Tüm müşteri ve sipariş verileri **sentetiktir**; gerçek kişi bilgisi kullanılmaz.

## Bu README'de sonradan doldurulacak bölümler

Case §08 gereği: performans bulguları (F4) · ekran görüntüleri (F10). (Tablo ilişkileri F1'de, veri üretim yöntemi F2'de eklendi.)
