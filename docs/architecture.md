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
│  ├─ 01_schema.sql                     F1 ✅ (şema: database-schema.md)
│  └─ tests/01_schema_integrity_tests.sql
├─ src/
│  ├─ ZoeNurAnalytics.Entity/
│  │  └─ Diagnostics/SystemPingResponse.cs
│  ├─ ZoeNurAnalytics.DataAccess/
│  │  ├─ Connection/ISqlConnectionFactory.cs · SqlConnectionFactory.cs
│  │  └─ Extensions/ServiceRegistrations.cs              AddDataAccessServices()
│  ├─ ZoeNurAnalytics.Business/
│  │  └─ Extensions/ServiceRegistrations.cs              AddBusinessServices()
│  ├─ ZoeNurAnalytics.API/
│  │  ├─ Controllers/SystemController.cs                 GET /api/system/ping
│  │  └─ Extensions/ServiceRegistrations.cs              AddApiServices()
│  └─ ZoeNurAnalytics.WebUI/
│     ├─ Services/Api/ ISystemApiClient · SystemApiClient · ApiOptions · ApiPingResult · ApiConnectionStatus
│     ├─ Extensions/ServiceRegistrations.cs              RegisterServices()
│     ├─ Models/HomeIndexViewModel.cs
│     └─ Views/ (şimdilik şablon + sistem durumu; F6'da Stitch kabuğu)
├─ tests/ZoeNurAnalytics.Tests/         Api/ · DataAccess/ · WebUI/ · Architecture/
├─ Zoe_Nur_Tech/ · Zoe_Nur_Analytics.sln   ESKİ şablon — git dışı, silinmedi (TD6)
```

## 4. Modeller

| Tür | Yer | Kural |
|---|---|---|
| DTO / sonuç / filtre / enum | Entity | API ile WebUI arasında ortak sözleşme |
| ViewModel | WebUI `Models/` | Sayfaya özel; DTO'yu sarar |
| Tablo entity'si | — | **Yok**: sistem salt okunur, sorgular projeksiyon döndürür |

Planlanan ortak modeller (F5): `AnalyticsFilter` (`StartDate`, `EndDate`, `CityId?`, `CategoryId?`, `Status?`), `PagedResult<T>`.
Global filtre URL query string'inde taşınır; bitiş tarihi SQL'de `< @EndDate + 1 gün`.

## 5. Yapılandırma

| Anahtar | Proje | Kaynak |
|---|---|---|
| `ConnectionStrings:ZoeNurAnalyticsDb` | API | User Secrets (repoda yok) |
| `Api:BaseUrl`, `Api:TimeoutSeconds` | WebUI | `appsettings.json` — açılışta doğrulanır (`ValidateOnStart`) |
| `Urls`, `AllowedHosts: localhost` | API, WebUI | `appsettings.json` + `launchSettings.json` (portlar: [AGENTS.md](../AGENTS.md) §8) |

## 6. Tasarım kaynağı

- Ana kaynak: Stitch projesi **ZoeNur E-Commerce Analytics Dashboard** (`1465882974221226894`, 01.12.2026) ve içindeki *Frontend Implementation Guide*.
- Nihai ekranlar (R2): Dashboard **`ecab9132aa5946babfc2cf72623b9867`**, Sales Intelligence **`b65c7c423ab24a16ad7a98e14561406f`**; tek token seti Dashboard sürümünden (slate tabanı, emerald/blue/indigo/rose/amber rozetleri, Plus Jakarta Sans, Material Symbols).
- Uygulama F6'da başlar. Stitch grafikleri SVG/CSS'tir; case gereği **Chart.js** ile yeniden yazılır. Kenar çubuğu mobilde çekmeceye dönüşecektir.
- 15.10.2026 prototip token'ları (Hanken Grotesk, Lucide, `#5876E8`) **geçersizdir** (K6 → D2).
