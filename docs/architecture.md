# Mimari

**Zonurix Analytics** (ürün adı, D83) — teknik ad `ZoeNurAnalytics.*` değişmedi. Kurallar için [AGENTS.md](../AGENTS.md) §3–§6, kararların gerekçeleri için [decisions.md](decisions.md).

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
- API hataları `ProblemDetails` olarak döner; hiçbir ortamda ayrıntı (SQL, stack trace) gösterilmez. Hata zinciri: DataAccess sınıflar → Business kendi tipine çevirir → API 400/503/504/500'e eşler; API SQL istemcisini tanımaz (D64). Sözleşme: [api.md](api.md).

### 2.1 Genel Bakış sayfası (F7, D90)

```
GET /?range=365d → DashboardController.Index(range, start, end, ct)
  → IDashboardPageService.BuildAsync
      1. kapsam: IMemoryCache (10 dk, yalnız başarı) yoksa GET /api/dashboard/data-coverage
      2. DashboardDateFilter.Resolve(range, start, end, kapsam)   hazır aralık → verinin son gününe göre (D84); geçersiz → API'ye gidilmez
      3. DashboardDateFilter.PreviousPeriod                        aynı uzunlukta, hemen önceki, ikisi de kapsam içinde (D86)
       4. Task.WhenAll — 8 çağrı (+ önceki dönem KPI'sı varsa 9), hepsi aynı CancellationToken:
         kpis · repeat-customer-rate · sales-trend · top-categories · top-cities · order-status-distribution · top-products · top-products-by-units
  → DashboardViewModelFactory.Build   her bölüm kendi durumunu alır: Ready · Empty · Error · Unavailable · Timeout (D91)
  → Razor: Views/Dashboard/Index.cshtml (hesap yok; yalnız ViewModel alanları)
```

- `IDashboardApiClient` (Typed HttpClient) istisna fırlatmaz: `ApiResult<T>` döner (`Success` · `BadRequest` · `Unavailable` · `Timeout` · `Error`). Bir bölümün hatası diğerlerini düşürmez; API tamamen kapalıysa sayfa yine açılır.
- Hesaplamalar (yüzde değişim, pay, ₺ biçimi, grafik JSON'u) `Models/Dashboard/` içinde, C#'ta ve test edilir; Razor ve JavaScript yalnız gösterir (`chart-setup.js` grafik yapılandırmasını `data-zn-chart` niteliğinden okur).
- Toplama SQL'de (D87): WebUI'da sıralama/gruplama/toplama yapılmaz; ilk 10 ve paylar SP'den gelir.

### 2.2 Tarayıcı çalışma zamanı (F7.1)

Veri akışı değişmedi (sunucu çizer; tarayıcı API'yi görmez, D90). Tarayıcıda yalnız **sunum** katmanı çalışır:

```
<head> satır içi betik ── zn-motion · zn-same-page (sessionStorage) · pagereveal (hareketi azaltta geçişi atla)
_Layout (sunucu) ──────── ShellPreferences: çerez → <html class> · düğmelerin aria-expanded / aria-pressed
CSS ───────────────────── motion-tokens → utilities → components → accessibility (app.css içinde)
JS ────────────────────── motion-engine (ZN.motion) → navigation → counters → loading → interactions → app.js (M.init)
                          grafikli sayfa: chart.umd.min.js → chart-setup.js (M.register('charts') + M.init)
Gezinme ───────────────── tam sayfa (SPA yok) + @view-transition; filtre = GET ?range=… (D84 sözleşmesi aynı)
```

Ayrıntı: [design/MOTION_SYSTEM.md](design/MOTION_SYSTEM.md). Katman kuralı korunur: WebUI derlemesi Business/DataAccess/Dapper'a bağlı değil (testli).

### 2.3 Sipariş Yönetimi (F8, D105–D116)

```
Tarayıcı GET /Orders?… ─→ OrdersController.Index → OrdersQuery.Parse (bozuk → API çağrılmaz)
   → OrdersPageService → OrdersApiClient GET /api/orders/explore
       → OrderService.ExploreAsync: OrderExploreValidator → OrderExploreCriteria
           → paralel: usp_ExploreOrders (sayfa) ∥ usp_ExploreOrdersSummary (toplam + durum sayıları)  → ortalama + R11
Satır → GET /Orders/Detail/{id} (X-ZN-Fragment: 1 → parça, yoksa tam sayfa) → /api/orders/{id} → usp_GetOrderDetail
CSV  → GET /Orders/Export?… → /api/orders/export (hız sınırı) → usp_ExportOrders → OrderCsvExport akışı → WebUI akıtarak iletir
```

Tarayıcı API'ye doğrudan gitmez (CORS yok); bütün filtre, sıralama, sayfalama ve toplama SQL'dedir.
## 3. Klasör haritası

Mevcut (F0) ve planlanan (→ faz) öğeler:

```
Zoe_Nur_Analytics/                      kök (adı şimdilik korunuyor, R6)
├─ AGENTS.md · README.md · global.json · Directory.Build.props · .gitignore · .gitattributes
├─ ZoeNurAnalytics.sln
├─ docs/                                bu dokümanlar · API sözleşmesi: api.md
├─ database/
│  ├─ 01_schema.sql … 08_app_login.sql  F1–F4 ✅ (şema, veri, ölçüm, indeks, SP, rol)
│  ├─ 09_dashboard_procedures.sql       F7 ✅ (5 SP, izin yalnız app_salespulse_reader, SelfTest)
│  ├─ 10_order_explorer_procedures.sql  F8 ✅ (ufn_FilterOrders + 4 SP, yeni indeks yok, SelfTest 7/7)
│  ├─ 11_sales_intelligence_procedures.sql F9 ✅ (2 SP, SelfTest 5/5)
│  ├─ 12_top_products_by_units.sql     F10-B1 ✅ (D11, 1 SP, SelfTest 3/3)
│  ├─ rollback/                         F6.2 geri dönüş betikleri
│  └─ queries/ · tests/
├─ src/
│  ├─ ZoeNurAnalytics.Entity/
│  │  ├─ Common/ DateRangeRequest · PagedResult<T>                          F5
│  │  ├─ Dashboard/ DashboardKpiDto                                          F5
│  │  │             DataCoverageDto · MonthlySalesDto · MonthlySalesPointDto · MonthlySalesTrendDto · TopCityDto · OrderStatusShareDto · TopProductDto   F7
│  │  ├─ Orders/ OrderSearchRequest · OrderListItemDto · OrderStatus · PaymentMethod   F5
│  │  │          OrderExploreRequest · OrderExploreFilter · OrderExplorePage · OrderExploreItemDto · OrderExploreSummaryDto
│  │  │          OrderDetailDto · OrderExportRowDto · OrderSortField · SortDirection · PaymentStatus · CustomerSegment   F8
│  │  ├─ SalesIntelligence/ TopCategoryDto · RepeatCustomerRateDto           F5
│  │  └─ Diagnostics/SystemPingResponse.cs
│  ├─ ZoeNurAnalytics.DataAccess/
│  │  ├─ Connection/ISqlConnectionFactory.cs · SqlConnectionFactory.cs
│  │  ├─ Repositories/ I+Dashboard · I+Order · I+SalesIntelligence Repository   F5 (Dapper, SP)
│  │  │                StoredProcedureRunner (bağlantı + CommandDefinition + hata çevirisi) · RowValue
│  │  │                OrderExploreCriteria (arama türü → SP parametresi)   F8
│  │  ├─ Errors/ StoredProcedureValidationException (50701–50707, F8: 50713, 50720–50725) · DataSourceUnavailable · DataSourceTimeout   F5–F5b
│  │  ├─ Options/DataAccessOptions.cs (CommandTimeoutSeconds)               F5
│  │  └─ Extensions/ServiceRegistrations.cs              AddDataAccessServices()
│  ├─ ZoeNurAnalytics.Business/
│  │  ├─ Services/ I+Dashboard · I+Order · I+SalesIntelligence Service      F5 (Dashboard F7'de +5 metot)
│  │  │            SalesTrendWindow (12 aylık pencere + ay işaretleri, D85)   F7
│  │  ├─ Export/ OrderCsvExport (akış) · OrderCsvFormat (kaçış, biçim) · OrderLabels (Türkçe adlar)   F8
│  │  ├─ Errors/ AnalyticsUnavailableException (→503) · AnalyticsTimeoutException (→504)   F5b
│  │  ├─ Validation/ AnalyticsRequestValidator · ValidationLimits · ValidationErrorCodes
│  │  │              ValidationFailure · RequestValidationException · StoredProcedureErrorTranslator   F5
│  │  │              OrderExploreValidator   F8
│  │  └─ Extensions/ServiceRegistrations.cs              AddBusinessServices()
│  ├─ ZoeNurAnalytics.API/
│  │  ├─ Controllers/ System (ping) · Dashboard · Orders · SalesIntelligence     F5b — yalnız GET, yalnız Business arayüzleri
│  │  ├─ Errors/ApiExceptionFilter.cs (bilinen hata → 400/503/504, InvalidFormat)   F5b
│  │  ├─ RateLimiting/CsvExportRateLimit (IP başına sabit pencere, 429) · Results/CsvExportResult (akış)   F8
│  │  └─ Extensions/ ServiceRegistrations → AddApiServices() · PipelineExtensions → UseApiPipeline()
│  └─ ZoeNurAnalytics.WebUI/
│     ├─ Controllers/ Dashboard (F7/F10-B1 canlı veri) · Orders (F8 canlı: liste, detay, CSV vekili) · SalesIntelligence (F9-B canlı veri) · Home (Sistem Durumu, hata) · Components (yalnız Dev)
│     ├─ Branding/ProductBrand.cs         görünen marka — tek merkez (D83)                    F7
│     ├─ Models/Dashboard/ DashboardDateFilter · DashboardViewModels · DashboardViewModelFactory · TrFormat   F7
│     ├─ Services/Dashboard/DashboardPageService.cs   kapsam önbelleği + paralel çağrılar     F7
│     ├─ Models/Orders/ OrdersQuery · OrdersViewModels · OrdersViewModelFactory · OrderText · TurkishCities   F8
│     ├─ Services/Orders/OrdersPageService.cs · Services/Api/OrdersApiClient · ApiCall   F8
│     ├─ Views/Orders/ Index · _OrdersFilter · _OrdersTable · _OrderDetail · _OrderDetailSkeleton · Detail   F8
│     ├─ ViewComponents/ SidebarNavigation · ApiStatus · UserProfileHeader · GlobalFilterBar   F6
│     ├─ Navigation/AppNavigation.cs      tek menü tanımı + aktif sayfa                         F6
│     │            ShellPreferences.cs   çerez → <html> sınıfı (kompakt kenar çubuğu, hareketi azalt)   F7.1
│     ├─ Models/Components/ bileşen modelleri · ComponentStyles (sınıf eşlemeleri)              F6
│     ├─ Models/ViewModels/ sayfa modelleri · PageSkeletons (veri yok, faz bilgisi)             F6
│     ├─ Views/Shared/_Layout · Views/Partials/ (_Sidebar, _TopNav, _PageHeader, _KpiCard, _Badge, _FilterBar,
│     │        _Pagination, _ChartContainer, _TableContainer, _Drawer, _Loading/_Empty/_ErrorState) · Views/Shared/Components/
│     │        F7: _DataNotice · _SectionLoading · _RankingList · _CityGrid · _StatusDonut · _TopProductRows
│     ├─ Styles/app.css · tailwind.config.js (token'lar) → wwwroot/css/app.css (derlenmiş)       F6
│     │  Styles/motion/ motion-tokens · motion-utilities · motion-components · motion-accessibility   F7.1
│     ├─ wwwroot/js/motion/ motion-engine (ZN.motion) · navigation · counters · loading · interactions   F7.1
│     │  wwwroot/js/orders/orders-explorer.js (F8) · wwwroot/js/app.js (başlatıcı) · js/charts/chart-setup.js · lib/ (Chart.js, fontlar, THIRD-PARTY.md)
│     ├─ Services/Api/ ISystemApiClient · SystemApiClient · ApiOptions · ApiPingResult · ApiConnectionStatus
│     │               IDashboardApiClient · DashboardApiClient · ApiResult<T>                   F7
│     ├─ Extensions/ServiceRegistrations.cs              RegisterServices()
├─ tests/ZoeNurAnalytics.Tests/         Api/ · DataAccess/ · Business/ · WebUI/ · Architecture/ · Integration/ (gerçek DB)
├─ tools/browser-validation/            F7.1 + F8 gerçek Chrome doğrulaması + ön yüz ölçüm betikleri (proje bağımlılığı değil)
├─ docs/design/                        DESIGN_SYSTEM · MOTION_SYSTEM · COMPONENT_STANDARDS · ACCESSIBILITY_GUIDE   F7.1
├─ Zoe_Nur_Tech/ · Zoe_Nur_Analytics.sln   ESKİ şablon — git dışı, silinmedi (TD6)
```

## 4. Modeller

| Tür | Yer | Kural |
|---|---|---|
| DTO / sonuç / filtre / enum | Entity | API ile WebUI arasında ortak sözleşme |
| ViewModel | WebUI `Models/` | Sayfaya özel; DTO'yu sarar |
| Tablo entity'si | — | **Yok**: sistem yalnızca raporlama yapar, sorgular projeksiyon döndürür |

Ortak modeller (F5): `DateRangeRequest` (`StartDate?`, `EndDate?`), `OrderSearchRequest : DateRangeRequest` (`CityId?`, `Status?`, `PageNumber`, `PageSize`), `PagedResult<T>` (toplam sayı yok; F8 sayfası `OrderExplorePage` toplam, sayfa sayısı ve özet taşır). Kategori filtresi gibi ek alanlar ihtiyaç duyan ekranın fazında eklenir (D62).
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

**Uygulandı (F6):** token'lar, kabuk, bileşenler, derleme ve tasarımdan bilinçli farklar → [frontend.md](frontend.md).

- Ana kaynak: Stitch projesi **ZoeNur E-Commerce Analytics Dashboard** (`1465882974221226894`, 01.12.2026) ve içindeki *Frontend Implementation Guide*.
- Nihai ekranlar (R2): Dashboard **`ecab9132aa5946babfc2cf72623b9867`**, Sales Intelligence **`b65c7c423ab24a16ad7a98e14561406f`**; tek token seti Dashboard sürümünden (slate tabanı, emerald/blue/indigo/rose/amber rozetleri, Plus Jakarta Sans, Material Symbols).
- Uygulama F6'da başladı; Dashboard ekranı F7'de canlı veriyle bağlandı. Stitch grafikleri SVG/CSS'tir; case gereği **Chart.js** ile yeniden yazıldı (trend ve durum halkası). Kenar çubuğu mobilde çekmeceye dönüşür. Tasarımdan farklar: [frontend.md](frontend.md) §8.6.
- 15.10.2026 prototip token'ları (Hanken Grotesk, Lucide, `#5876E8`) **geçersizdir** (K6 → D2).
