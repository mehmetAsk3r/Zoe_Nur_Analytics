# Mimari

Kurallar için [AGENTS.md](../AGENTS.md) §3–§6, kararların gerekçeleri için [decisions.md](decisions.md).

## 1. Katmanlar ve bağımlılık yönü

```
ZoeNurAnalytics.Entity        (bağımlılık yok)
      ▲
ZoeNurAnalytics.DataAccess    → Entity                 [Dapper, Microsoft.Data.SqlClient]
      ▲
ZoeNurAnalytics.Business      → DataAccess, Entity
      ▲
ZoeNurAnalytics.API           → Business, Entity       [Swashbuckle.AspNetCore]

ZoeNurAnalytics.WebUI         → Entity                 (veri: HTTP → API)
ZoeNurAnalytics.Tests         → hepsi                  [xUnit]
```

DataAccess ve Business, `IServiceCollection`/`IConfiguration` için `FrameworkReference Microsoft.AspNetCore.App` kullanır (NuGet paketi değil).

## 2. İstek akışı

```
Tarayıcı → WebUI Controller → I<Ad>ApiClient (Typed HttpClient) ─HTTPS→ API Controller
        → Business servisi (doğrulama, kural) → DataAccess repository (Dapper, SQL/SP) → SQL Server
```

- WebUI istemcileri ağ hatalarında istisna fırlatmaz; durum nesnesi döner (bkz. `ApiPingResult`). Çağıranın iptali yukarı iletilir.
- API hataları `ProblemDetails` olarak döner; Production'da ayrıntı gösterilmez.

## 3. Klasör haritası

Mevcut (F0) ve planlanan (→ faz) öğeler:

```
Zoe_Nur_Analytics/                      kök (adı şimdilik korunuyor, R6)
├─ AGENTS.md · README.md · global.json · Directory.Build.props · .gitignore · .gitattributes
├─ ZoeNurAnalytics.sln
├─ docs/                                bu dokümanlar
├─ database/
│  ├─ 01_schema.sql … 08_app_login.sql  F1–F4 ✅ (şema, veri, ölçüm, indeks, SP, rol)
│  └─ queries/ · tests/
├─ src/
│  ├─ ZoeNurAnalytics.Entity/
│  │  ├─ Common/ DateRangeRequest · PagedResult<T>                          F5
│  │  ├─ Dashboard/ DashboardKpiDto                                          F5
│  │  ├─ Orders/ OrderSearchRequest · OrderListItemDto · OrderStatus · PaymentMethod   F5
│  │  ├─ SalesIntelligence/ TopCategoryDto · RepeatCustomerRateDto           F5
│  │  └─ Diagnostics/SystemPingResponse.cs
│  ├─ ZoeNurAnalytics.DataAccess/
│  │  ├─ Connection/ISqlConnectionFactory.cs · SqlConnectionFactory.cs
│  │  ├─ Repositories/ I+Dashboard · I+Order · I+SalesIntelligence Repository   F5 (Dapper, SP)
│  │  │                StoredProcedureRunner (bağlantı + CommandDefinition + hata çevirisi) · RowValue
│  │  ├─ Errors/StoredProcedureValidationException.cs (SQL 50701–50707)     F5
│  │  ├─ Options/DataAccessOptions.cs (CommandTimeoutSeconds)               F5
│  │  └─ Extensions/ServiceRegistrations.cs              AddDataAccessServices()
│  ├─ ZoeNurAnalytics.Business/
│  │  ├─ Services/ I+Dashboard · I+Order · I+SalesIntelligence Service      F5
│  │  ├─ Validation/ AnalyticsRequestValidator · ValidationLimits · ValidationErrorCodes
│  │  │              ValidationFailure · RequestValidationException · StoredProcedureErrorTranslator   F5
│  │  └─ Extensions/ServiceRegistrations.cs              AddBusinessServices()
│  ├─ ZoeNurAnalytics.API/
│  │  ├─ Controllers/SystemController.cs                 GET /api/system/ping
│  │  └─ Extensions/ServiceRegistrations.cs              AddApiServices()
│  └─ ZoeNurAnalytics.WebUI/
│     ├─ Services/Api/ ISystemApiClient · SystemApiClient · ApiOptions · ApiPingResult · ApiConnectionStatus
│     ├─ Extensions/ServiceRegistrations.cs              RegisterServices()
│     ├─ Models/HomeIndexViewModel.cs
│     └─ Views/ (şimdilik şablon + sistem durumu; F6'da Stitch kabuğu)
├─ tests/ZoeNurAnalytics.Tests/         Api/ · DataAccess/ · Business/ · WebUI/ · Architecture/ · Integration/ (gerçek DB)
├─ Zoe_Nur_Tech/ · Zoe_Nur_Analytics.sln   ESKİ şablon — git dışı, silinmedi (TD6)
```

## 4. Modeller

| Tür | Yer | Kural |
|---|---|---|
| DTO / sonuç / filtre / enum | Entity | API ile WebUI arasında ortak sözleşme |
| ViewModel | WebUI `Models/` | Sayfaya özel; DTO'yu sarar |
| Tablo entity'si | — | **Yok**: sistem salt okunur, sorgular projeksiyon döndürür |

Ortak modeller (F5): `DateRangeRequest` (`StartDate?`, `EndDate?`), `OrderSearchRequest : DateRangeRequest` (`CityId?`, `Status?`, `PageNumber`, `PageSize`), `PagedResult<T>` (toplam sayı F8'de). Kategori filtresi gibi ek alanlar ihtiyaç duyan ekranın fazında eklenir (D62).
İstek alanları nullable'dır ("gönderilmedi" ile geçerli değer ayrılır); doğrulama Business'tadır (D57). Tarihler `DateOnly`, iki uç dahil: SQL'de `OrderDate >= @StartDate AND OrderDate < @EndDate + 1 gün`.

### Veri erişim akışı (F5)

```
Servis: istek doğrula (ValidationLimits = SP sınırları) ── geçersiz → RequestValidationException (DB'ye gidilmez)
   │ geçerli, null olmayan değerler + CancellationToken
   ▼
Repository: DynamicParameters (açık DbType) → StoredProcedureRunner
   │ yeni bağlantı → OpenAsync(ct) → Dapper QuerySingleAsync/QueryAsync(CommandDefinition: StoredProcedure, timeout, ct) → await using kapat
   │ SqlException 50701–50707 → StoredProcedureValidationException · iptal → OperationCanceledException
   ▼
nullable satır sınıfı → DTO (boş toplam → 0, tanımsız oran → null, beklenmeyen NULL/kod → InvalidDataException)
```

Yaşam döngüleri (D56): bağlantı fabrikası ve çalıştırıcı Singleton; repository ve servisler Scoped.

## 5. Yapılandırma

| Anahtar | Proje | Kaynak |
|---|---|---|
| `ConnectionStrings:ZoeNurAnalyticsDb` | API (ve entegrasyon testleri, aynı User Secrets) | User Secrets (repoda yok); geliştirmede Windows kimlik doğrulaması |
| `DataAccess:CommandTimeoutSeconds` | API | `appsettings.json` (30; 1–300, `ValidateOnStart`) |
| `Api:BaseUrl`, `Api:TimeoutSeconds` | WebUI | `appsettings.json` — açılışta doğrulanır (`ValidateOnStart`) |
| `Urls`, `AllowedHosts: localhost` | API, WebUI | `appsettings.json` + `launchSettings.json` (portlar: [AGENTS.md](../AGENTS.md) §8) |

## 6. Tasarım kaynağı

- Ana kaynak: Stitch projesi **ZoeNur E-Commerce Analytics Dashboard** (`1465882974221226894`, 01.12.2026) ve içindeki *Frontend Implementation Guide*.
- Nihai ekranlar (R2): Dashboard **`ecab9132aa5946babfc2cf72623b9867`**, Sales Intelligence **`b65c7c423ab24a16ad7a98e14561406f`**; tek token seti Dashboard sürümünden (slate tabanı, emerald/blue/indigo/rose/amber rozetleri, Plus Jakarta Sans, Material Symbols).
- Uygulama F6'da başlar. Stitch grafikleri SVG/CSS'tir; case gereği **Chart.js** ile yeniden yazılır. Kenar çubuğu mobilde çekmeceye dönüşecektir.
- 15.10.2026 prototip token'ları (Hanken Grotesk, Lucide, `#5876E8`) **geçersizdir** (K6 → D2).
