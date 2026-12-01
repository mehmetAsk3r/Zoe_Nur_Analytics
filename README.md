# SalesPulse — E-Commerce Analytics Platform

> **SalesPulse Dapper** · teknik ad: **ZoeNur Analytics**
> M&Y Yazılım Eğitim Akademi · 7. Proje — Dapper Case

## Vizyon

SalesPulse, milyonlarca siparişi olan bir e-ticaret işletmesinin satış eğilimlerini, müşteri davranışlarını, ürün/kategori performansını ve bölgesel satışlarını tek panelden izlemesini sağlayan **salt okunur** bir analitik ve karar destek uygulamasıdır.

## Projenin amacı

Yalnızca listeleme değil; **verimli SQL, Dapper ile veri erişimi, sunucu taraflı filtreleme/sayfalama ve ölçülebilir sorgu optimizasyonu** becerilerini göstermek. Raporlar canlı veritabanı sorgularından üretilir.

## Mevcut durum

> ⚠️ Altyapı (F0) ve veritabanı şeması (F1) tamamlandı. **Veritabanı boştur**; veri üretimi F2'dedir.

| Hazır | Henüz yok |
|---|---|
| 6 projeli solution, katman referansları | 2M+ sipariş verisi (F2) |
| Veritabanı şeması: 8 tablo, kısıtlar, 57 kısıt testi | Tablolar arası tutarlılık kontrolleri (F2) |
| Ortak derleme standartları, sabit paket sürümleri | Performans indeksleri ve stored procedure'ler (F4) |
| Bağlantı fabrikası ve DI altyapısı | Performans ölçümleri (F3–F4) |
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

## Yerel kurulum

### Gereksinimler

- .NET SDK **9.0.313** (`global.json` ile sabit) ve .NET **8** runtime
- Visual Studio 2022 17.14+ (isteğe bağlı)
- SQL Server 2022 Express ve `sqlcmd`
- Güvenilir HTTPS geliştirme sertifikası: `dotnet dev-certs https --trust`

### Veritabanı

```powershell
# Şema (güvenli, tekrar çalıştırılabilir; yalnız ZoeNurAnalyticsDb'ye dokunur)
sqlcmd -S "MEHMET\SQLEXPRESS" -E -I -C -b -f 65001 -i database\01_schema.sql
# Kısıt testleri (yalnız boş tablolarda; transaction + ROLLBACK, kalıcı veri bırakmaz)
sqlcmd -S "MEHMET\SQLEXPRESS" -E -I -C -b -f 65001 -d ZoeNurAnalyticsDb -i database\tests\01_schema_integrity_tests.sql
```

Sunucu adını kendi ortamınıza göre değiştirin. Veri üretimi F2'de eklenecek.

### Bağlantı cümlesi (User Secrets)

Gizli bilgi repoda tutulmaz. API projesinde tanımlayın:

```powershell
dotnet user-secrets set "ConnectionStrings:ZoeNurAnalyticsDb" "<bağlantı cümlesi>" --project src/ZoeNurAnalytics.API
```

> Veritabanı şeması F1'de oluşturuldu ancak boştur. API henüz veritabanına bağlantı açmaz (repository'ler F5'te); bu anahtar şimdilik yalnızca açılış doğrulaması içindir.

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
- SQL Server Express sınırları (10 GB veri dosyası, ~1,4 GB tampon bellek) ölçüm sonuçlarını etkiler.
- Tüm müşteri ve sipariş verileri **sentetiktir**; gerçek kişi bilgisi kullanılmaz.

## Bu README'de sonradan doldurulacak bölümler

Case §08 gereği: veri üretim yöntemi (F2) · performans bulguları (F4) · ekran görüntüleri (F10). (Tablo ilişkileri F1'de eklendi.)
