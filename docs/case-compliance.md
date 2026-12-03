# Case Uyum Matrisi

Kaynak: *SalesPulse_Dapper_Case.pdf* (M&Y Yazılım Eğitim Akademi · 7. Proje — Dapper Case, 3 sayfa).
**Orijinal 62 madde değiştirilmez ve silinmez.** Bir madde yalnızca **çalışan kod ve kanıtla** ✅ olur.

İşaretler: ✅ kanıtla karşılandı · 🟡 kısmen (kanıtlı bölüm yazılı) · 🎨 yalnız tasarımda (Stitch), uygulanmadı · ❌ yok

**Beklenen çıktı:** 1 Dashboard + 2 işlevsel yönetim sayfası + en az 2 milyon sipariş + ölçülebilir SQL performans iyileştirmesi.

## Bölüm A — Orijinal case maddeleri (62)

### 0. Amaç ve iş senaryosu (§01 · §02)

| # | Case şartı | Durum | Faz | Kanıt (beklenen) |
|---|---|---|---|---|
| G1 | Verimli SQL, Dapper, sunucu taraflı filtreleme ve sorgu optimizasyonu sergilenmeli | 🟡 SQL tarafı tamam: A→F ölçülü optimizasyon, 5/5 hedef (F3–F4); Dapper ile tüketim F5 ✅; **REST API F5b ✅** (filtre ve sayfalama sunucuda, sonuçlar F3 ile birebir); ekranlar F7–F9 | F3–F5b, F10 | [performance.md](performance.md) §6–9 · [api.md](api.md) |
| G2 | Satış eğilimi · müşteri hareketleri · bölgesel performans · ürün/kategori tek panelde | ❌ | F7, F9 | Ekranlar + öğe–sorgu eşlemesi |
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
| V7 | Statik JSON yok; raporlar canlı sorgudan | 🟡 API katmanında ✅: dört uç her istekte SP çalıştırır, sonuçlar canlı DB ile doğrulandı (F5b); ekranlar F7–F9 | F5–F9 | [api.md](api.md) · entegrasyon testleri |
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
| D6 | KPI: toplam sipariş · ciro · müşteri · ortalama sepet | 🎨 | F7 | Ekran + SQL (R1) |
| D7 | Aylık satış eğilimi — son 12 ay satış + sipariş sayısı | 🎨 | F7 | Chart.js çift eksen |
| D8 | Kategori performansı — ciroya göre ilk 10 | 🎨 | F7 | Ekran + sorgu |
| D9 | Bölgesel dağılım — ilk 10 şehir | 🎨 | F7 | Ekran + sorgu |
| D10 | Sipariş durumları | 🎨 | F7 | Chart.js donut |
| D11 | En çok satan ürünler — adet ve ciroya göre ilk 10 | 🎨 | F7 | Ekran + sorgu |
| D12 | Tarih aralığı filtresi → KPI + grafikler DB'den güncellenir | ❌ | F7 | Manuel test: filtre değişince ağ isteği + farklı sonuç |
| D13 | Chart.js veya ApexCharts — karar: Chart.js | ❌ (Stitch grafikleri SVG/CSS) | F7 | `wwwroot/lib/chart.js` + sayfa kodu |

### 3. Order Explorer (§05)

| # | Case şartı | Durum | Faz | Kanıt (beklenen) |
|---|---|---|---|---|
| O1 | Kolonlar: sipariş no, müşteri, şehir, tarih, tutar, ödeme yöntemi, durum | 🎨 | F8 | Ekran |
| O2 | Sipariş no / müşteri araması | 🎨 | F8 | Manuel test |
| O3 | Filtreler: tarih, şehir, durum, tutar | 🎨 (Implementation Guide'da **tutar filtresi yok**; F8'de eklenecek) | F8 | Manuel test |
| O4 | Kolon sıralama | ❌ | F8 | Beyaz liste testi + manuel |
| O5 | Sunucu taraflı sayfalama | 🎨 | F4, F8 | `sp_SearchOrders` (OFFSET/FETCH) |
| O6 | Sipariş detay paneli veya modal | 🎨 | F8 | Çekmece ekranı |
| O7 | Filtrelenmiş sonuçlar için sınırlı CSV | 🎨 | F8 | CSV limiti + kaçış testi |

### 4. Sales Intelligence (§06)

| # | Case şartı | Durum | Faz | Kanıt (beklenen) |
|---|---|---|---|---|
| S1 | En yüksek ciro sağlayan 20 müşteri | 🎨 | F9 | Ekran + SP |
| S2 | En çok satış yapılan şehirler | 🎨 | F9 | Ekran + sorgu |
| S3 | Kategorilerin aylık performansı | 🎨 | F9 | Chart.js çoklu çizgi |
| S4 | En yüksek gelir sağlayan ürünler | 🎨 | F9 | Ekran + sorgu |
| S5 | Tekrar alışveriş yapan müşteri oranı | 🎨 | F9 | `HAVING COUNT(*) > 1` |
| S6 | Tarih aralığı karşılaştırması | 🎨 | F9 | Ekran + sorgu |

### 5. Zorunlu teknik gereksinimler (§07)

| # | Case şartı | Durum | Faz | Kanıt (beklenen / mevcut) |
|---|---|---|---|---|
| T1 | Dapper | ✅ 3 repository, `QuerySingleAsync`/`QueryAsync` + `CommandDefinition`; 4 SP gerçek DB'de çalıştırıldı, DTO eşlemesi ve F3 referansları 13/13 entegrasyon testiyle doğrulandı | F5 | `src/ZoeNurAnalytics.DataAccess/Repositories/` · `tests/.../Integration/` |
| T2 | async/await | ✅ Bağlantı açma (`OpenAsync`) dahil tüm DB erişimi async; `CancellationToken` controller'a kadar iletilir (iptal testi: hazır iptal + çalışan sorgunun yarıda kesilmesi) | F5 | `StoredProcedureRunner.cs` · entegrasyon testleri |
| T3 | Parametrik sorgular | ✅ `DynamicParameters` + açık `DbType` (Date/Byte/Int32, SP imzasıyla birebir); dinamik SQL yok; SP'ler `CommandType.StoredProcedure` | F5 | `OrderRepository.cs` · [security.md](security.md) S1 |
| T4 | JOIN | ✅ Uygulama yolunda: `usp_SearchOrders` (4 tablo) ve `usp_GetTopCategories` (4 tablo) Dapper ile çağrılıyor, sonuçlar F3 özetleriyle aynı (F5) | F3–F5 | [database/queries/baseline/](../database/queries/baseline/) |
| T5 | GROUP BY | ✅ Uygulama yolunda: `usp_GetDashboardKpis`, `usp_GetTopCategories`, `usp_GetRepeatCustomerRate` Dapper ile çağrılıyor; toplama SQL'de, C#'ta tekrarlanmıyor (F5) | F3–F5 | aynı |
| T6 | HAVING | 🟡 Q04 ve `usp_GetRepeatCustomerRate` (`HAVING`, F3–F4); Dapper ile tüketim F5 ✅; uygulama ekranı F9 | F9 (tekrar alışveriş) | `Q04_RepeatCustomerRate.sql` · `05_procedures.sql` |
| T7 | En az 3 anlamlı stored procedure | ✅ 4 SP (`usp_GetDashboardKpis`, `usp_SearchOrders`, `usp_GetTopCategories`, `usp_GetRepeatCustomerRate`); VERIFY 9/9, girdi doğrulaması 9/9, D aşaması ölçüldü | F4 | [`05_procedures.sql`](../database/05_procedures.sql) · [performance.md](performance.md) §6.4 |
| T8 | En az 3 sorgu ihtiyacına uygun indeks | ✅ 3 nihai indeks, her biri ölçülmüş bir sorguya hizmet eder (Q02 rowstore; Q01/Q03/Q04 columnstore ×2); 3 aday ölçülüp gerekçeyle reddedildi | F4 | [`04_indexes.sql`](../database/04_indexes.sql) · [performance.md](performance.md) §7 |
| T9 | SQL tarafında OFFSET/FETCH veya keyset | ✅ `usp_SearchOrders` OFFSET/FETCH + deterministik sıralama; sayfa 1.000 = 18 ms (A: 275 ms); uygulama ekranı F8 | F4, F8 | `05_procedures.sql` |
| T10 | Execution plan + sorgu süresi ölçümü | ✅ A–F aşamaları için gerçek planlar (`docs/perf/plans/`, 45 dosya) + her aşamada 5 vaka × 7 ölçüm (ham CSV) | F3, F4 | [performance.md](performance.md) §6 · [F4_comparison.csv](perf/results/F4_comparison.csv) |
| T11 | Katmanlı yapı ve servis ayrımı | ✅ Entity (DTO/istek/enum) · DataAccess (3 repository, yalnız SQL/Dapper) · Business (3 servis, doğrulama + hata çevirisi, HTTP/SQL bağımlılığı yok) · DI kayıtları; `LayerDependencyTests` + `AssemblyDependencyTests` | F0, F5 | [architecture.md](architecture.md) |
| T12 | 2M satır C#'a çekilip GroupBy ile raporlanmaz | 🟡 F5 kanıtı: repository'ler yalnız SP sonucunu okur (en fazla 100 satır / sayfa, 10 kategori, 1 KPI satırı); C#'ta `GroupBy`/`Where` yok. Ekran fazlarında tarama sürer | F5–F9 | Her faz kod taraması |

### 6. Performans çalışması ve teslim (§08)

| # | Case şartı | Durum | Faz | Kanıt (beklenen) |
|---|---|---|---|---|
| P1 | ≥3 kritik sorgu öncesi/sonrası; koşullar ve indeksler açıklanmış | ✅ 4 sorgu (5 vaka) A→F; koşullar (§4), indeksler ve alınmayanlar (§7), hızlanma ×9,3–×111 | F3, F4 | [performance.md](performance.md) §4, §6.4, §7 |
| P2 | README: kurulum adımları | 🟡 Uygulama ve veritabanı kurulumu (şema, veri üretimi, kontroller, test kategorileri) yazılı; API uçları F5b | F10 | README |
| P3 | README: tablo ilişkileri | ✅ README "Tablo ilişkileri" bölümü + ER diyagramı bağlantısı | F1, F10 | README |
| P4 | README: veri üretim yöntemi | ✅ README "Veri üretim yöntemi" + [data-generation.md](data-generation.md) | F2, F10 | README |
| P5 | README: performans bulguları | ✅ README "Performans bulguları" + performance.md | F4, F10 | README |
| P6 | GitHub: çalışır uygulama kodu | ❌ (henüz commit yok) | F10 | Repo |
| P7 | GitHub: veri üretim scripti | ❌ | F10 | Repo |
| P8 | GitHub: SQL nesneleri | ❌ | F10 | Repo |
| P9 | GitHub: dashboard ekran görüntüleri | ❌ | F10 | Repo |

**Özet (03.12.2026, F6):** 62 madde · ✅ 30 (G3, V1, V2, V3, V4, V5, V6, V8, V9, V10, V11, V12, D1, D2, D3, D5, T1, T2, T3, T4, T5, T7, T8, T9, T10, T11, P1, P3, P4, P5) · 🟡 6 (G1, V7, D4, T6, T12, P2) · 🎨 18 · ❌ 8

Önceki: F5b ✅ 26 · 🟡 5 · 🎨 23 · ❌ 8 · F5 ✅ 26 · 🟡 4 · ❌ 9 · F4 ✅ 20 · 🟡 6 · ❌ 13.

## Bölüm B — Genişletilmiş gereksinimler (case dışı)

| # | Gereksinim | Durum | Faz | Kanıt |
|---|---|---|---|---|
| X-API1 | API iş kuralı içermez | ✅ 3 controller yalnız Business servis arayüzlerini kullanır (kurucu parametreleri mimari testiyle); doğrulama ve hata çevirisi Business'ta; API derlemesi Dapper/SqlClient referans etmez | F0.3 → F5b | `AssemblyDependencyTests` |
| X-API2 | WebUI yalnız Typed HttpClient ile API'ye erişir; CORS yok | ✅ | F0.3 | `LayerDependencyTests` + manuel WebUI→API testi |
| X-API3 | ProblemDetails + Swagger yalnız Development | ✅ Bütün hata yanıtları ProblemDetails (400/404/500/503/504); Swagger açıklama, parametre, örnek ve hata yanıtlarıyla; Dev 200 / Prod 404 (test + gerçek süreç) | F0.3, F5b | [api.md](api.md) |
| X-SEC | [security.md](security.md) S1–S12 | 🟡 S1, S4, S7, S8, S9, S11 ✅; S3 rolü ✅ (login onay bekliyor); S2/S6/S10/S12 kısmen | F0–F10 | security.md |
| X-PERF1 | A–E aşamalı ölçüm | ✅ A, B, C1, C2, D, E + nihai F (+ 2 aday koşusu); her aşamada sonuç doğrulaması | F3–F4 | performance.md §6.4 |
| X-PERF2 | Uygulama seviyesi yanıt süresi (medyan, p95) | 🟡 HTTP yanıt süresi ölçüldü (F5b, 5 senaryo × 7 ölçüm, min/medyan/maks, durum, boyut). 7 ölçümle p95 anlamlı değil → maks verildi; yük altında p95 ölçümü yapılmadı | F5b | [performance.md](performance.md) §9 |
| X-PERF3 | Kapasite tahmini ile gerçek boyut karşılaştırması | ✅ Tahmin ~675 MB · gerçek 668,5 MB; veri dosyası 712 MB (%6,95) | F2, F4 | [performance.md](performance.md) §5 |
| X-DATA1 | Tekrar üretilebilir seed (tohum + anchor) | ✅ Parmak izi 7/7 + sıralı tam döküm (348.589 satır, fark 0) + kesintiden devam = kesintisiz + farklı tohum farklı | F2 | [data-generation.md](data-generation.md) §5 |
| X-DATA2 | D4 alanları + tutarlılık (hesaplanan `TotalAmount`) | ✅ Şema kuralları (F1, 57 test) + tablolar arası 19/19 kural (2M veride) | F1, F2 | `01_schema.sql` · `07_consistency_checks.sql` |
| X-DATA4 | Ciro ile Net Tahsilat ayrımı; iptal/iade tahsilat sayılmaz (D26) | 🟡 Şemada modellendi (`Payments.Status` + CHECK'ler, testli); sorgular F5 | F1, F5 | [database-schema.md](database-schema.md) §4 |
| X-DATA5 | Şema script'i güvenli ve tekrar çalıştırılabilir; farklı yapıda durur | ✅ | F1 | 2. çalıştırma + 2 bozulma senaryosu |
| X-DATA3 | Sentetik kişisel veri kuralı | ✅ E-posta CHECK + dağılım testi D22 (ihlal 0); telefon yok | F2 | `CK_Customers_Email_Synthetic` · tests/02 |
| X-KPI1 | Ciro tanımı (R1) her ekranda tutarlı | 🟡 SQL düzeyinde kanıtlandı: Σ 30 kategori cirosu = Q01 cirosu (F3 VERIFY); ekranlar F7–F9 | F3, F7–F9 | perf/results/F3_A_verify.txt |
| X-KPI2 | Başarılı Tamamlanma Oranı (R11) | ❌ | F8 | Birim + SQL testi |
| X-DES1 | Tek token seti; Sales Intelligence yeniden boyanır | 🟡 Tek token seti ✅ (`tailwind.config.js` = D-B); Satış Analitiği iskeleti D-B bileşenleriyle; nihai ekran F9 | F6, F9 | [frontend.md](frontend.md) |
| X-DES2 | Mobil: < 1024 px'te çekmece sidebar | ✅ 390 / 768 px'te çekmece, 1024 / 1440 / 1920 px'te sabit kenar çubuğu; yatay taşma 0 (gerçek Chrome); Esc, arka plan, odak tuzağı | F6 | [ui/f6/](ui/f6/) · tarayıcı raporu |
| X-DES3 | Her UI öğesi çalışıyor ya da açıkça pasif | 🟡 F6 kabuğunda: menü, mobil çekmece, API rozeti, Sistem Durumu çalışıyor; arama, bildirim, filtreler, sayfalama, dışa aktar, yenile **pasif ve "Yakında" işaretli** ([frontend.md](frontend.md) §7); ekranlar F7–F9 | F6–F9 | Pasif öğe listesi |
| X-GOV1 | 9 proje dokümanı mevcut ve kodla uyumlu | ✅ | F0.4 | Bu dosyalar |
| X-GOV2 | Nullable uyarısı = hata | ✅ | F0.2 | `Directory.Build.props` + build 0/0 |
