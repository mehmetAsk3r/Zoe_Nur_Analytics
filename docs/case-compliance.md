# Case Uyum Matrisi

Kaynak: *SalesPulse_Dapper_Case.pdf* (M&Y Yazılım Eğitim Akademi · 7. Proje — Dapper Case, 3 sayfa).
**Orijinal 62 madde değiştirilmez ve silinmez.** Bir madde yalnızca **çalışan kod ve kanıtla** ✅ olur.
Ürün adı F7'den beri **Zonurix Analytics** (D83); case adı SalesPulse Dapper olarak kalır, maddeler değişmez.

İşaretler: ✅ kanıtla karşılandı · 🟡 kısmen (kanıtlı bölüm yazılı) · 🎨 yalnız tasarımda (Stitch), uygulanmadı · ❌ yok

**Beklenen çıktı:** 1 Dashboard + 2 işlevsel yönetim sayfası + en az 2 milyon sipariş + ölçülebilir SQL performans iyileştirmesi.

## Bölüm A — Orijinal case maddeleri (62)

### 0. Amaç ve iş senaryosu (§01 · §02)

| # | Case şartı | Durum | Faz | Kanıt (beklenen) |
|---|---|---|---|---|
| G1 | Verimli SQL, Dapper, sunucu taraflı filtreleme ve sorgu optimizasyonu sergilenmeli | 🟡 SQL tarafı tamam: A→F ölçülü optimizasyon, 5/5 hedef (F3–F4); Dapper ile tüketim F5 ✅; **REST API F5b ✅** (filtre ve sayfalama sunucuda, sonuçlar F3 ile birebir); **Genel Bakış F7 ✅** (5 yeni SP, toplama SQL'de, tarih filtresi sunucuda, yeni sorgular hedef içinde); **Sipariş Yönetimi F8 ✅** (filtre, arama, sıralama, sayfalama ve toplam SQL'de; tek filtre tanımı `ufn_FilterOrders`, dinamik SQL yok); Sales Intelligence F9 | F3–F5b, F7, F8, F10 | [performance.md](performance.md) §6–9 · [api.md](api.md) |
| G2 | Satış eğilimi · müşteri hareketleri · bölgesel performans · ürün/kategori tek panelde | ✅ **F7:** Genel Bakış tek panelde 12 aylık satış eğilimi, müşteri sayısı + tekrar alışveriş oranı, ilk 10 il, ilk 10 kategori ve ilk 10 ürün — hepsi canlı SP'den (öğe–sorgu eşlemesi [api.md](api.md) §2). Ayrıntılı müşteri analizi F9 | F7, F9 | [ui/f7/](ui/f7/) · `DashboardPageTests` |
| G3 | Veri modeli ve üretim kodu AI araçlarıyla hazırlanır | ✅ Veri modeli (F1) ve üretim kodu (F2) AI destekli hazırlandı; yöntem README ve [data-generation.md](data-generation.md)'de, parametreler `SeedRuns`'ta | F1, F2, F10 | README "Veri üretim yöntemi" + `SeedRuns` |

### 1. Veri seti (§03)

| # | Case şartı | Durum | Faz | Kanıt (beklenen) |
|---|---|---|---|---|
| V1 | Orders ≥ 2.000.000 | ✅ 2.000.000 (`07` C19) | F2 | `COUNT(*)` (`07_consistency_checks.sql`) |
| V2 | OrderDetails ~3.500.000 | ✅ 3.614.558 (kabul aralığı 3,2M–3,8M) | F2 | aynı |
| V3 | Customers ~100.000 (profil + şehir) | ✅ 100.000; il, segment, güncel adres | F2 | aynı |
| V4 | Products 5.000 / Categories 30 | ✅ 5.000 / 30 | F2 | aynı |
| V5 | Payments ~2.000.000 / Cities 81 | ✅ 2.000.000 / 81 | F2 | aynı |
| V6 | Toplu üretim scripti (C#/Python/SQL) — karar: T-SQL | ✅ Set tabanlı, deterministik T-SQL | F2 | [`database/02_seed.sql`](../database/02_seed.sql) |
| V7 | Statik JSON yok; raporlar canlı sorgudan | 🟡 API katmanında ✅ (9 uç her istekte SP çalıştırır); **Genel Bakış F7 ✅**: her bölüm istek anında API → SP'den, statik/önbellekli rapor yok (yalnız veri kapsamı 10 dk önbellekte); 2025 değerleri tarayıcıda bağımsız referansla birebir. **F8 ✅:** liste, özet, detay ve CSV her istekte SP'den (önbellek yok). Sales Intelligence F9 | F5–F9 | [api.md](api.md) · entegrasyon testleri |
| V8 | Şehir ve sezon yoğunluğu farklı | ✅ İstanbul %22,5 · Ankara %7,2 · Kasım günlük ortalaması genel ortalamanın 1,77 katı (dağılım D06, D17) | F2 | [data-generation.md](data-generation.md) §5 |
| V9 | Tekrar alışveriş yapan müşteriler | ✅ Sipariş verenlerin %73,2'si tekrar eden (D03) | F2 | aynı |
| V10 | Çeşitli sipariş durumları | ✅ 5 durum: Teslim %88,1 · İade %6,4 · İptal %4,5 · Yolda %0,6 · Hazırlanıyor %0,4 | F2 | aynı |
| V11 | Değişken ürün satışları | ✅ Kategori fiyat bantları + Zipf popülerlik; ilk 10 ürün eşit payın 34 katı (D18) | F2 | aynı |
| V12 | Uygun PK/FK ilişkileri | ✅ 8 PK, 7 FK, 8 UNIQUE; script içi şema doğrulaması + 57 kısıt testi (FK ihlali ve silme koruması dahil) | F1 | [`01_schema.sql`](../database/01_schema.sql) · [ER diyagramı](database-schema.md#2-er-diyagramı) · [testler](../database/tests/01_schema_integrity_tests.sql) |

### 2. Admin dashboard (§04)

| # | Case şartı | Durum | Faz | Kanıt (beklenen) |
|---|---|---|---|---|
| D1 | Açık zemin, beyaz kartlar | ✅ `surface #f8fafc` zemin + `surface-container-lowest #ffffff` kartlar (D-B token'ları); 1920/1440/1024/768/390 ekran görüntüleri | F6 | [frontend.md](frontend.md) §2 · [ui/f6/](ui/f6/) |
| D2 | Pastel mavi, lavanta, mint, yumuşak turuncu | ✅ D-B'nin dört pastel vurgusu KPI kartlarında (`KpiAccent` → `ComponentStyles`), derlenmiş CSS'te testle | F6 | `ComponentStyles.cs` · `FrontendAssetTests` |
| D3 | Solda sabit sidebar | ✅ ≥ 1024 px sabit kenar çubuğu, aktif sayfa işaretli (`aria-current`); < 1024 px aynı menü çekmecede | F6 | Ekran görüntüleri · tarayıcı raporu |
| D4 | Üstte arama, bildirim, profil | 🟡 Üç öğe de üst barda; **arama ve bildirim pasif** ("Yakında", devre dışı); profil kimlik doğrulama olmadığı için "Yerel kullanıcı" | F6, F8 | Ekran (pasif öğeler işaretli) |
| D5 | Yapay zekâ teması / chatbot yok | ✅ Kabukta ve sayfalarda yapay zekâ teması/sohbet öğesi yok | F6 | Ekran görüntüleri |
| D6 | KPI: toplam sipariş · ciro · müşteri · ortalama sepet | ✅ **F7:** 4 KPI `usp_GetDashboardKpis`'ten (ciro R1); önceki döneme göre değişim yalnız gerçek önceki dönemle (D86); 2025: 671.898 · ₺7.515.908.889,11 · 69.837 · ₺12.575,41 = F3 referansı | F7 | [ui/f7/08-ozel-aralik-2025.png](ui/f7/08-ozel-aralik-2025.png) · `DashboardPageTests` · `StoredProcedureIntegrationTests` |
| D7 | Aylık satış eğilimi — son 12 ay satış + sipariş sayısı | ✅ **F7:** `usp_GetMonthlySalesTrend`, seçimin bitiş ayı dahil 12 ay (D85); Chart.js çift eksen (ciro çubuk + sipariş çizgi); Σ 12 ay = KPI (testle) | F7 | `DashboardF7IntegrationTests` · [ui/f7/](ui/f7/) |
| D8 | Kategori performansı — ciroya göre ilk 10 | ✅ **F7:** `usp_GetTopCategories` (F4) ekranda sıralı çubuk listesi, pay ve ciro; seçili aralığa göre | F7 | [ui/f7/](ui/f7/) · `ApiHttpIntegrationTests` (SHA-256) |
| D9 | Bölgesel dağılım — ilk 10 şehir | ✅ **F7:** `usp_GetTopCities` (teslimat ili, pay paydası 81 il); 2025 sonucu bağımsız referansla SHA-256 birebir | F7 | `DashboardF7IntegrationTests` · [F7_verify.txt](perf/results/F7_verify.txt) |
| D10 | Sipariş durumları | ✅ **F7:** `usp_GetOrderStatusDistribution` (her zaman 5 durum, Σ = toplam sipariş); Chart.js halka + adet/pay listesi | F7 | `DashboardF7IntegrationTests` · [ui/f7/](ui/f7/) |
| D11 | En çok satan ürünler — adet ve ciroya göre ilk 10 | 🟡 **F7:** `usp_GetTopProducts` ilk 10 ürünü **ciroya göre** sıralar; satış adedi ve ciro payı aynı tabloda gösterilir (D89). **Adede göre ayrı bir sıralama yok** — case "adet ve ciroya göre" iki ayrı sıralama istiyorsa eksik; karar kullanıcıda | F7 | `DashboardF7IntegrationTests` (SHA-256) |
| D12 | Tarih aralığı filtresi → KPI + grafikler DB'den güncellenir | ✅ **F7:** hazır aralıklar (veri son gününe göre, D84) + özel aralık; gerçek Chrome'da "Son 30 Gün" → yeni istek, 9 bölüm yenilendi, KPI 628.973 → 106.246; özel 2025 → referans değerleri. Her uç aynı aralıkla bir kez çağrılır (testle) | F7 | [testing.md](testing.md) F7 tarayıcı kaydı · `DashboardPageTests` |
| D13 | Chart.js veya ApexCharts — karar: Chart.js | ✅ **F7:** yerel Chart.js 4.6.2 ile trend (çift eksen) ve durum halkası; 5 ekran boyutunda 2/2 grafik çiziliyor, konsol hatası 0 | F7 | `wwwroot/js/charts/chart-setup.js` · [ui/f7/](ui/f7/) |

### 3. Order Explorer (§05)

| # | Case şartı | Durum | Faz | Kanıt (beklenen) |
|---|---|---|---|---|
| O1 | Kolonlar: sipariş no, müşteri, şehir, tarih, tutar, ödeme yöntemi, durum | ✅ **F8:** yedi kolon + müşteri no/e-posta; mobilde kart görünümü; durum ve ödeme adları ekranla CSV'de aynı (test) | F8 | [ui/f8/](ui/f8/) · `OrdersPageTests` · `OrdersModelTests` |
| O2 | Sipariş no / müşteri araması | ✅ **F8:** tek kutu, tür metinden (`ZN-` sipariş no öneki · `CUST-` müşteri no öneki · diğer ad içerir, `% _` kaçışlı; D106); parametreli, dinamik SQL yok; Enter ile gönderilir (D111) | F8 | `OrderExplorerIntegrationTests` · tarayıcı B4 |
| O3 | Filtreler: tarih, şehir, durum, tutar | ✅ **F8:** dört filtre + çipler ve sıfırlama; tutar `TotalAmount` üzerinden, iki ondalık, iki uç dahil (D112); seçimler 300 ms gecikmeyle gönderilir | F8 | tarayıcı B1–B5 · `OrderExplorerIntegrationTests` |
| O4 | Kolon sıralama | ✅ **F8:** tarih · tutar · sipariş no · müşteri, iki yön; beyaz liste (C# + SP, 50720); `aria-sort`; 4 × 2 × 2 sayfa bağımsız referansla birebir | F8 | `OrderExplorerIntegrationTests.SortMatrix` · tarayıcı B6 |
| O5 | Sunucu taraflı sayfalama | ✅ **F8:** `usp_ExploreOrders` OFFSET/FETCH, sayfa boyutu 25/50/100, toplam kayıt ayrı SP'de paralel (D106); son sayfa ve ötesi testli | F4, F8 | `10_order_explorer_procedures.sql` · [performance.md](performance.md) §14 |
| O6 | Sipariş detay paneli veya modal | ✅ **F8:** tembel yüklenen çekmece (yükleniyor · hazır · bulunamadı · erişilemiyor · zaman aşımı); odak tuzağı, Esc, önbellek; JS yokken tam sayfa (D115) | F8 | [ui/f8/](ui/f8/) · tarayıcı B8–B12 |
| O7 | Filtrelenmiş sonuçlar için sınırlı CSV | ✅ **F8:** ekrandaki filtre ve sıralamayla, en fazla 10.000 satır; UTF-8 BOM, formül enjeksiyonu koruması, IP başına 60 sn'de 10 istek (429); PDF/Excel yok | F8 | CSV birim testleri · `OrderExplorerIntegrationTests` · tarayıcı B13 |

### 4. Sales Intelligence (§06)

| # | Case şartı | Durum | Faz | Kanıt (beklenen) |
|---|---|---|---|---|
| S1 | En yüksek ciro sağlayan 20 müşteri | 🎨 | F9 | **Backend ✅ F9-A:** `usp_GetTopCustomers` → `GET /api/sales-intelligence/top-customers` (D117); bağımsız referansla hash 365d / tüm veri / Ocak 2025 eşleşti ([F9_verify.txt](perf/results/F9_verify.txt)); ekran F9-B |
| S2 | En çok satış yapılan şehirler | 🎨 | F9 | **Backend mevcut (F7):** `usp_GetTopCities` → `GET /api/dashboard/top-cities`; F9-A'da yeni SQL gerekmedi; ekran F9-B |
| S3 | Kategorilerin aylık performansı | 🎨 | F9 | **Backend ✅ F9-A:** `usp_GetCategoryMonthlySales` → `GET /api/sales-intelligence/category-trend` (ilk 5 kategori × verili aylar, D118); hash eşleşti, seri toplamı = kategori cirosu (test); ekran F9-B (Chart.js çoklu çizgi) |
| S4 | En yüksek gelir sağlayan ürünler | 🎨 | F9 | **Backend mevcut (F7):** `usp_GetTopProducts` → `GET /api/dashboard/top-products`; ekran F9-B |
| S5 | Tekrar alışveriş yapan müşteri oranı | 🎨 | F9 | **Backend mevcut (F4–F5):** `usp_GetRepeatCustomerRate` (`HAVING COUNT(*) > 1`) → `GET /api/sales-intelligence/repeat-customer-rate`; ekran F9-B |
| S6 | Tarih aralığı karşılaştırması | 🎨 | F9 | **Backend ✅ F9-A:** `GET /api/sales-intelligence/period-comparison` — mevcut KPI + tekrar oranı SP'leri iki dönem için, değişim D86 kuralıyla, kapsam dışı dönemde değişim yazılmaz (D119); 2025 değerleri F3 referansıyla aynı (test); ekran F9-B |

### 5. Zorunlu teknik gereksinimler (§07)

| # | Case şartı | Durum | Faz | Kanıt (beklenen / mevcut) |
|---|---|---|---|---|
| T1 | Dapper | ✅ 3 repository, `QuerySingleAsync`/`QueryAsync` + `CommandDefinition`; 4 SP gerçek DB'de çalıştırıldı, DTO eşlemesi ve F3 referansları 13/13 entegrasyon testiyle doğrulandı | F5 | `src/ZoeNurAnalytics.DataAccess/Repositories/` · `tests/.../Integration/` |
| T2 | async/await | ✅ Bağlantı açma (`OpenAsync`) dahil tüm DB erişimi async; `CancellationToken` controller'a kadar iletilir (iptal testi: hazır iptal + çalışan sorgunun yarıda kesilmesi) | F5 | `StoredProcedureRunner.cs` · entegrasyon testleri |
| T3 | Parametrik sorgular | ✅ `DynamicParameters` + açık `DbType` (Date/Byte/Int32, SP imzasıyla birebir); dinamik SQL yok; SP'ler `CommandType.StoredProcedure` | F5 | `OrderRepository.cs` · [security.md](security.md) S1 |
| T4 | JOIN | ✅ Uygulama yolunda: `usp_SearchOrders` (4 tablo) ve `usp_GetTopCategories` (4 tablo) Dapper ile çağrılıyor, sonuçlar F3 özetleriyle aynı (F5); F7: `usp_GetTopProducts` (4 tablo), `usp_GetTopCities` (2 tablo) | F3–F5, F7 | [database/queries/baseline/](../database/queries/baseline/) |
| T5 | GROUP BY | ✅ Uygulama yolunda: `usp_GetDashboardKpis`, `usp_GetTopCategories`, `usp_GetRepeatCustomerRate` Dapper ile çağrılıyor; toplama SQL'de, C#'ta tekrarlanmıyor (F5); F7: ay, il, durum, ürün gruplamaları SQL'de | F3–F5, F7 | aynı |
| T6 | HAVING | 🟡 Q04 ve `usp_GetRepeatCustomerRate` (`HAVING`, F3–F4); Dapper ile tüketim F5 ✅; **F9-A:** dönem karşılaştırması aynı SP'yi iki dönem için kullanır (API ✅); uygulama ekranı F9-B | F9 (tekrar alışveriş) | `Q04_RepeatCustomerRate.sql` · `05_procedures.sql` |
| T7 | En az 3 anlamlı stored procedure | ✅ 4 SP (`usp_GetDashboardKpis`, `usp_SearchOrders`, `usp_GetTopCategories`, `usp_GetRepeatCustomerRate`); VERIFY 9/9, girdi doğrulaması 9/9, D aşaması ölçüldü · **F7: +5 SP** (toplam 9; [09_dashboard_procedures.sql](../database/09_dashboard_procedures.sql)), bağımsız referansla 49/49 · **F9-A: +2 SP** (toplam 15; [11_sales_intelligence_procedures.sql](../database/11_sales_intelligence_procedures.sql)), bağımsız referansla 6/6 hash | F4, F7, F9 | [`05_procedures.sql`](../database/05_procedures.sql) · [performance.md](performance.md) §6.4 |
| T8 | En az 3 sorgu ihtiyacına uygun indeks | ✅ 3 nihai indeks, her biri ölçülmüş bir sorguya hizmet eder (Q02 rowstore; Q01/Q03/Q04 columnstore ×2); 3 aday ölçülüp gerekçeyle reddedildi | F4 | [`04_indexes.sql`](../database/04_indexes.sql) · [performance.md](performance.md) §7 |
| T9 | SQL tarafında OFFSET/FETCH veya keyset | ✅ `usp_SearchOrders` OFFSET/FETCH + deterministik sıralama; sayfa 1.000 = 18 ms (A: 275 ms); **F8:** `usp_ExploreOrders` aynı yöntemle, ekranda kullanılıyor | F4, F8 | `05_procedures.sql` |
| T10 | Execution plan + sorgu süresi ölçümü | ✅ A–F aşamaları için gerçek planlar (`docs/perf/plans/`, 45 dosya) + her aşamada 5 vaka × 7 ölçüm (ham CSV) | F3, F4 | [performance.md](performance.md) §6 · [F4_comparison.csv](perf/results/F4_comparison.csv) |
| T11 | Katmanlı yapı ve servis ayrımı | ✅ Entity (DTO/istek/enum) · DataAccess (3 repository, yalnız SQL/Dapper) · Business (3 servis, doğrulama + hata çevirisi, HTTP/SQL bağımlılığı yok) · DI kayıtları; `LayerDependencyTests` + `AssemblyDependencyTests` | F0, F5 | [architecture.md](architecture.md) |
| T12 | 2M satır C#'a çekilip GroupBy ile raporlanmaz | 🟡 F5 kanıtı: repository'ler yalnız SP sonucunu okur (en fazla 100 satır / sayfa, 10 kategori, 1 KPI satırı); C#'ta `GroupBy`/`Where` yok. **F7:** yeni uçlar en fazla 12 ay / 10 il / 5 durum / 10 ürün satırı okur; WebUI'da toplama yok (D87, D90). **F8:** liste en fazla 100 satır, özet 1 satır, CSV satırları belleğe toplanmadan akıtılır. **F9-A:** yeni uçlar en fazla 20 müşteri / 5 kategori × ay satırı okur; dönem karşılaştırması 5 tek satırlık SP sonucunu birleştirir; C#'ta `GroupBy` yok (kategori serisi yalnız SQL'in verdiği satırları hizalar). F9-B'de tarama sürer | F5–F9 | Her faz kod taraması |

### 6. Performans çalışması ve teslim (§08)

| # | Case şartı | Durum | Faz | Kanıt (beklenen) |
|---|---|---|---|---|
| P1 | ≥3 kritik sorgu öncesi/sonrası; koşullar ve indeksler açıklanmış | ✅ 4 sorgu (5 vaka) A→F; koşullar (§4), indeksler ve alınmayanlar (§7), hızlanma ×9,3–×111 · **F6.2:** plan kararlılığı (TD15 parameter sniffing + TD16 AUTO_CLOSE) öncesi/sonrası gerçek SP, Dapper ve HTTP'de ölçüldü — boş aralık önce gelince Q03 7.547 → 231 ms | F3, F4, F6.2 | [performance.md](performance.md) §4, §6.4, §7, §11 |
| P2 | README: kurulum adımları | 🟡 Uygulama ve veritabanı kurulumu (şema, veri üretimi, kontroller, test kategorileri) yazılı; API uçları F5b | F10 | README |
| P3 | README: tablo ilişkileri | ✅ README "Tablo ilişkileri" bölümü + ER diyagramı bağlantısı | F1, F10 | README |
| P4 | README: veri üretim yöntemi | ✅ README "Veri üretim yöntemi" + [data-generation.md](data-generation.md) | F2, F10 | README |
| P5 | README: performans bulguları | ✅ README "Performans bulguları" + performance.md | F4, F10 | README |
| P6 | GitHub: çalışır uygulama kodu | ❌ (henüz commit yok) | F10 | Repo |
| P7 | GitHub: veri üretim scripti | ❌ | F10 | Repo |
| P8 | GitHub: SQL nesneleri | ❌ | F10 | Repo |
| P9 | GitHub: dashboard ekran görüntüleri | ❌ | F10 | Repo |

**F6.2 (04.12.2026):** madde durumları değişmedi (performans kararlılığı P1'in kanıtını güçlendirdi; yeni ekran yok).

**F7 (04.12.2026):** G2, D6–D10, D12, D13 → ✅ · D11 → 🟡 (yalnız ciroya göre sıralama) · G1, V7, T4, T5, T7, T12 kanıtı genişledi (durum aynı).

**F9-A (05.12.2026):** S1–S6'nın veri kaynakları ve API uçları hazır; durumları 🎨 kalır (ekran F9-B'de). T6, T7, T12, X-KPI1 kanıtı genişledi (durum aynı) → özet sayıları değişmedi.

**Özet (04.12.2026, F8):** 62 madde · ✅ 45 (G2, G3, V1, V2, V3, V4, V5, V6, V8, V9, V10, V11, V12, D1, D2, D3, D5, D6, D7, D8, D9, D10, D12, D13, O1, O2, O3, O4, O5, O6, O7, T1, T2, T3, T4, T5, T7, T8, T9, T10, T11, P1, P3, P4, P5) · 🟡 7 (G1, V7, D4, D11, T6, T12, P2) · 🎨 6 · ❌ 4

Önceki: F7 ✅ 38 · 🟡 7 · 🎨 12 · ❌ 5 · F6 ✅ 30 · 🟡 6 · 🎨 18 · ❌ 8 · F5b ✅ 26 · 🟡 5 · 🎨 23 · ❌ 8 · F5 ✅ 26 · 🟡 4 · ❌ 9 · F4 ✅ 20 · 🟡 6 · ❌ 13.

## Bölüm B — Genişletilmiş gereksinimler (case dışı)

| # | Gereksinim | Durum | Faz | Kanıt |
|---|---|---|---|---|
| X-API1 | API iş kuralı içermez | ✅ 3 controller yalnız Business servis arayüzlerini kullanır (kurucu parametreleri mimari testiyle); doğrulama ve hata çevirisi Business'ta; API derlemesi Dapper/SqlClient referans etmez | F0.3 → F5b | `AssemblyDependencyTests` |
| X-API2 | WebUI yalnız Typed HttpClient ile API'ye erişir; CORS yok | ✅ | F0.3 | `LayerDependencyTests` + manuel WebUI→API testi |
| X-API3 | ProblemDetails + Swagger yalnız Development | ✅ Bütün hata yanıtları ProblemDetails (400/404/500/503/504); Swagger açıklama, parametre, örnek ve hata yanıtlarıyla; Dev 200 / Prod 404 (test + gerçek süreç) | F0.3, F5b | [api.md](api.md) |
| X-SEC | [security.md](security.md) S1–S12 | 🟡 S1, S2, S4–S12 ✅ (S2, S5, S10 F8'de; **S6 CSP + clickjacking ve S9 günlük sızıntısı F8.2-B'de, S12 canlı kanıtla F8.2-C'de**); S3 rolü ✅, login onay bekliyor → X-SEC'in tek açık maddesi. Kabul edilen borç: TD21–TD23 | F0–F10 | security.md · `SecurityHeadersTests` · `SensitiveLoggingTests` · `CsvStreamFailureTests` |
| X-PERF1 | A–E aşamalı ölçüm | ✅ A, B, C1, C2, D, E + nihai F (+ 2 aday koşusu); her aşamada sonuç doğrulaması | F3–F4 | performance.md §6.4 |
| X-PERF2 | Uygulama seviyesi yanıt süresi (medyan, p95) | 🟡 HTTP yanıt süresi ölçüldü (F5b, 5 senaryo × 7 ölçüm, min/medyan/maks, durum, boyut). 7 ölçümle p95 anlamlı değil → maks verildi. **F7:** sayfa düzeyi (tek kullanıcı 365 gün 331 ms) ve eşzamanlılık N = 1/2/4/8 ölçüldü (8'de bellek kuyruğu, TD18); p95 için yük testi yapılmadı | F5b, F7 | [performance.md](performance.md) §9 |
| X-PERF3 | Kapasite tahmini ile gerçek boyut karşılaştırması | ✅ Tahmin ~675 MB · gerçek 668,5 MB; veri dosyası 712 MB (%6,95) | F2, F4 | [performance.md](performance.md) §5 |
| X-DATA1 | Tekrar üretilebilir seed (tohum + anchor) | ✅ Parmak izi 7/7 + sıralı tam döküm (348.589 satır, fark 0) + kesintiden devam = kesintisiz + farklı tohum farklı | F2 | [data-generation.md](data-generation.md) §5 |
| X-DATA2 | D4 alanları + tutarlılık (hesaplanan `TotalAmount`) | ✅ Şema kuralları (F1, 57 test) + tablolar arası 19/19 kural (2M veride) | F1, F2 | `01_schema.sql` · `07_consistency_checks.sql` |
| X-DATA4 | Ciro ile Net Tahsilat ayrımı; iptal/iade tahsilat sayılmaz (D26) | 🟡 Şemada modellendi (`Payments.Status` + CHECK'ler, testli); sorgular F5 | F1, F5 | [database-schema.md](database-schema.md) §4 |
| X-DATA5 | Şema script'i güvenli ve tekrar çalıştırılabilir; farklı yapıda durur | ✅ | F1 | 2. çalıştırma + 2 bozulma senaryosu |
| X-DATA3 | Sentetik kişisel veri kuralı | ✅ E-posta CHECK + dağılım testi D22 (ihlal 0); telefon yok | F2 | `CK_Customers_Email_Synthetic` · tests/02 |
| X-KPI1 | Ciro tanımı (R1) her ekranda tutarlı | 🟡 SQL düzeyinde kanıtlandı: Σ 30 kategori cirosu = Q01 cirosu (F3 VERIFY); **F7:** Σ 12 aylık trend cirosu = KPI cirosu (testle), il ve ürün payları aynı tanımla; **F8:** Sipariş Yönetimi tutarı `TotalAmount`'tur ve ekranda "Filtrelenen Hacim" olarak ciro değil diye etiketlenir (D116); **F9-A:** kategori ve müşteri payları aynı ciro tanımından (seri toplamı = kategori cirosu, pay = KPI cirosuna oran — entegrasyon testi), dönem karşılaştırması KPI ucunun rakamlarını kullanır; F9-B ekranı | F3, F7–F9 | perf/results/F3_A_verify.txt |
| X-KPI2 | Başarılı Tamamlanma Oranı (R11) | ✅ **F8:** Teslim ÷ (Teslim + İade + İptal), payda 0 → boş; SQL özeti bağımsız referansla aynı | F8 | `OrderExplorerIntegrationTests` · `OrdersPageTests` |
| X-DES1 | Tek token seti; Sales Intelligence yeniden boyanır | 🟡 Tek token seti ✅ (`tailwind.config.js` = D-B); Satış Analitiği iskeleti D-B bileşenleriyle; nihai ekran F9 | F6, F9 | [frontend.md](frontend.md) |
| X-DES2 | Mobil: < 1024 px'te çekmece sidebar | ✅ 390 / 768 px'te çekmece, 1024 / 1440 / 1920 px'te sabit kenar çubuğu; yatay taşma 0 (gerçek Chrome); Esc, arka plan, odak tuzağı | F6 | [ui/f6/](ui/f6/) · tarayıcı raporu |
| X-DES3 | Her UI öğesi çalışıyor ya da açıkça pasif | 🟡 F6 kabuğunda: menü, mobil çekmece, API rozeti, Sistem Durumu çalışıyor; arama, bildirim **pasif ve "Yakında" işaretli** ([frontend.md](frontend.md) §7). **F7 Genel Bakış:** tarih sekmeleri, özel aralık ve "Verileri Yenile" çalışıyor; "Raporu Dışa Aktar" ve "Harita Detayı" pasif ve etiketli ([frontend.md](frontend.md) §8.6; dışa aktarma Sipariş Yönetimi'nde, D116). **F8:** ekrandaki bütün öğeler çalışıyor; F9'da sürer | F6–F9 | Pasif öğe listesi |
| X-GOV1 | 9 proje dokümanı mevcut ve kodla uyumlu | ✅ | F0.4 | Bu dosyalar |
| X-GOV2 | Nullable uyarısı = hata | ✅ | F0.2 | `Directory.Build.props` + build 0/0 |
