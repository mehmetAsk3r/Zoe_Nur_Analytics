# Performans

> F3 (01.12.2026): aşama A ölçüldü. **F4 (02.12.2026): B, C1, C2, D, E ve nihai yapılandırma (F) ölçüldü; beş hedefin beşi karşılandı** (§6.4). §5 kapasite değerleri veri boyutu ölçümüdür, benchmark değildir.
> **F5 (02.12.2026): C# veri erişim (Dapper) süresi ayrı metrik olarak ölçüldü** (§8) ve **parameter sniffing riski** bulundu (§8.3, TD15).
> **F5b (03.12.2026): HTTP yanıt süresi ayrı metrik olarak ölçüldü** (§9).
> **F6.1 (04.12.2026): TD15 ve TD16 yalnız okumayla ölçüldü** (§10). ⚠️ Pil gücünde ölçüldü — mutlak süreler F4 ile doğrudan karşılaştırılamaz.
> **F6.2 (04.12.2026): TD15 (`OPTIMIZE FOR UNKNOWN`, Q01/Q03/Q04) ve TD16 (`AUTO_CLOSE OFF`) uygulandı; öncesi/sonrası şarjda, gerçek prosedürlerle SQL + Dapper + HTTP katmanında ölçüldü — ikisi de çözüldü** (§11).
> **F7.1 (04.12.2026): ön yüz (tarayıcı) öncesi/sonrası ölçüldü** — backend, FCP, LCP, kullanılabilir, animasyon bitişi, CLS, uzun görev ve kare süresi ayrı ayrı (§13). CLS 0,34 → 0; LCP Genel Bakış'ta ~+200 ms (giriş animasyonunun bedeli).

Ölçüm: [03_baseline_measure.sql](../database/03_baseline_measure.sql) (A) · [06_after_measure.sql](../database/06_after_measure.sql) (B–F) · Sorgular: [baseline/](../database/queries/baseline/) · [optimized/](../database/queries/optimized/) · İndeksler: [04_indexes.sql](../database/04_indexes.sql) · Prosedürler: [05_procedures.sql](../database/05_procedures.sql) · Ham sonuçlar: [perf/results/](perf/results/) · Planlar: [perf/plans/](perf/plans/)

## 1. Sorgular ve sabit parametreler

| # | Sorgu | Dosya | Parametreler |
|---|---|---|---|
| Q01 | Dashboard KPI'ları (sipariş, ciro, müşteri, ortalama sepet) | `Q01_DashboardKpis.sql` | 2025-01-01 – 2025-12-31 (bitiş dahil) |
| Q02 | Order Explorer sayfası | `Q02_OrderExplorer.sql` | aynı aralık · teslimat ili İstanbul (34) · Teslim Edildi (3) · `OrderDate DESC, OrderId DESC` · 50/sayfa · **sayfa 1 ve 1.000** |
| Q03 | Ciroya göre ilk 10 kategori | `Q03_TopCategories.sql` | aynı aralık |
| Q04 | Tekrar alışveriş oranı (`GROUP BY … HAVING`) | `Q04_RepeatCustomerRate.sql` | aynı aralık |

KPI tanımları: [decisions.md](decisions.md) R1, D39–D41. Bütün sorgular uygulamadaki gibi (Dapper) `sp_executesql` ile, aynı parametre imzasıyla çağrılır.

## 2. Aşamalar

Sorgu ve indeks etkileri **ayrı** ölçülür (2×2):

| | Ek indeks yok | Ek indeks var (`Profile=C`) |
|---|---|---|
| Özgün sorgu | **A** (F3 ✅) | **C1** (F4 ✅) |
| Optimize sorgu | **B** (F4 ✅) | **C2** (F4 ✅) |

| Aşama | Sorgu kümesi | İndeks düzeni (`04_indexes.sql Profile`) |
|---|---|---|
| A | özgün | yalnız PK + UNIQUE |
| B | optimize | yalnız PK + UNIQUE |
| C1 / C2 | özgün / optimize | `C`: IX_Orders_OrderDate + IX_Orders_ShipCity_Status_OrderDate |
| C1cand / C2cand | özgün / optimize | `C_CANDIDATES`: C + IX_OrderDetails_ProductId + IX_Orders_CustomerId_OrderDate (adaylar; Q03 bu koşuda D47 öncesi `LineTotal` sürümüydü) |
| E | optimize | `E`: C + NCCI_Orders + NCCI_OrderDetails |
| **F (nihai)** | optimize | `FINAL`: IX_Orders_ShipCity_Status_OrderDate + NCCI_Orders + NCCI_OrderDetails |
| D | stored procedure (`dbo.usp_*`) | `FINAL` |

SP'ye taşımak tek başına optimizasyon değildir; D, F ile aynı indeks düzeninde karşılaştırılır. Her aşamanın sonucu, §6.3 referanslarıyla ve aynı anda çalıştırılan özgün sorguyla **birebir** karşılaştırılır (`06_after_measure.sql Mode=VERIFY`).

Bir aşamayı yeniden kurmak: `04_indexes_drop.sql Scope=ALL` → `04_indexes.sql Profile=<aşama>` → `06_after_measure.sql Set=<BASELINE|OPTIMIZED|PROC>`.

## 3. Metrikler ve yöntem

| Metrik | Kaynak |
|---|---|
| Süre, CPU, mantıksal/fiziksel okuma, dönen satır, DOP | Her çalıştırmadan hemen sonra `sys.dm_exec_query_stats` → `last_elapsed_time`, `last_worker_time`, `last_logical_reads`, `last_physical_reads`, `last_rows`, `last_dop` (sunucu tarafı, µs) |
| Gerçek execution plan + tablo bazında okuma | **Ayrı oturumda** `SET STATISTICS XML ON` + `SET STATISTICS IO ON` (Mode=PLAN) → zaman ölçümünü etkilemez |
| Sonuç doğruluğu | Mode=VERIFY: her sorgunun sonucu bağımsız bir sorguyla karşılaştırılır |

## 4. Protokol (F3–F4 için bağlayıcı)

1. **Sıcak önbellek.** Sunucu genelinde önbellek **temizlenmez**: `DBCC DROPCLEANBUFFERS` ve `DBCC FREEPROCCACHE` kullanılmaz, servis yeniden başlatılmaz. **Soğuk önbellek ölçümü kapsam dışıdır** (fiziksel I/O etkisi ölçülmez; veri seti ~670 MB ile Express tamponuna sığar).
2. Aşama başında yalnız `ZoeNurAnalyticsDb` için `UPDATE STATISTICS … WITH FULLSCAN` (A için 01.12.2026'da yapıldı).
3. Her vaka: **1 ısınma** (kaydedilmez) + **7 ölçüm**; rapor: min / medyan / maks süre, medyan CPU, mantıksal ve fiziksel okuma, satır, DOP.
4. Karşılaştırmada asıl ölçüt **mantıksal okuma** ve **CPU**'dur (makine yükünden az etkilenir); süre medyanla verilir.
5. Ortam her oturumda kaydedilir ([perf/results/F3_A_environment.txt](perf/results/F3_A_environment.txt)).
6. SQL Server sürümü F3–F4 boyunca **değişmez** (16.0.1000.6 RTM; TD10).
7. **Express paralel plan üretmez** (`NonParallelPlanReason = NoParallelPlansInDesktopOrExpressEdition`): tüm ölçümler DOP 1'dir; MAXDOP ayarının etkisi yoktur.
8. C# veri erişim süresi F5'te ayrı ölçüldü (§8); HTTP uç noktası seviyesi F5b'dedir.

Çalıştırma (repo kökünden):

```powershell
sqlcmd -S "MEHMET\SQLEXPRESS" -E -I -C -b -f 65001 -d ZoeNurAnalyticsDb -i database\03_baseline_measure.sql -v Mode=VERIFY  QueryDir="database\queries\baseline" UpdateStats=1 Runs=7 CaseFilter=ALL
sqlcmd -S "MEHMET\SQLEXPRESS" -E -I -C -b -f 65001 -d ZoeNurAnalyticsDb -i database\03_baseline_measure.sql -v Mode=MEASURE QueryDir="database\queries\baseline" UpdateStats=0 Runs=7 CaseFilter=ALL
sqlcmd -S "MEHMET\SQLEXPRESS" -E -I -C -b -f 65001 -y 0 -d ZoeNurAnalyticsDb -i database\03_baseline_measure.sql -v Mode=PLAN QueryDir="database\queries\baseline" UpdateStats=0 Runs=7 CaseFilter=Q01
```

## 5. Kapasite

### 5.1 Gerçek ölçüm — F2 sonrası (01.12.2026, `sys.dm_db_partition_stats`)

| Tablo | Satır | Veri (MB) | UNIQUE indeks (MB) | Toplam (MB) | Bayt/satır |
|---|---|---|---|---|---|
| Orders | 2.000.000 | 332,2 | 56,4 | 388,7 | 174 |
| OrderDetails | 3.614.558 | 133,1 | 0 | 133,1 | 39 |
| Payments | 2.000.000 | 87,5 | 30,0 | 117,5 | 46 |
| Customers | 100.000 | 15,9 | 8,7 | 24,6 | 167 |
| Products | 5.000 | 0,6 | 0,2 | 0,9 | 133 |
| Cities / Categories / SeedRuns | 81 / 30 / 1 | < 0,1 | < 0,1 | < 0,1 | — |
| **Toplam (kullanılan sayfa)** | | | | **668,5** | |

"Veri" = clustered PK (tablonun kendisi); "UNIQUE indeks" = UNIQUE kısıtlarının nonclustered indeksleri. Performans indeksi yok.

| Dosya | Boyut | Kullanılan |
|---|---|---|
| Veri dosyası (ROWS) | 712 MB | 673,9 MB |
| Log dosyası | **584 MB** (üretimdeki tepe büyüme; SIMPLE recovery, sonrası %10,6 dolu) | 62 MB |

**SQL Server Express kullanım oranı:** veri dosyası 712 MB / 10.240 MB = **%6,95**. Log dosyası bu sınıra dahil değildir.

### 5.2 Tahmin ↔ gerçek

Veri toplamı tahmini ~675 MB, gerçek 668,5 MB. Orders satırı tahminden küçük çıktı (174 B / ~215 B; adres ortalaması kısa). F4'te eklenecek nonclustered indeksler için tahmin ~250–300 MB, columnstore ~30–60 MB.

## 6. Sonuçlar

### 6.1 Aşama A — başlangıç (yalnız PK + UNIQUE) · 01.12.2026

Ortam: SQL Server 2022 Express 16.0.1000.6 RTM · AMD Ryzen AI 9 365 · şarjda, Dengeli güç planı · DOP 1 (Express) · sıcak önbellek. Ham veriler: [F3_A_baseline_runs.csv](perf/results/F3_A_baseline_runs.csv) · [F3_A_baseline_summary.csv](perf/results/F3_A_baseline_summary.csv)

| Vaka | Min (ms) | **Medyan (ms)** | Maks (ms) | Medyan CPU (ms) | Mantıksal okuma | Fiziksel | Satır | DOP | Plan |
|---|---|---|---|---|---|---|---|---|---|
| Q01 | 2.215,9 | **2.246,5** | 2.284,5 | 2.246,4 | 3.669.956 | 0 | 1 | 1 | [Q01-A](perf/plans/Q01-A.sqlplan) |
| Q02 sayfa 1 | 142,9 | **144,8** | 148,0 | 144,8 | 43.086 | 0 | 50 | 1 | [Q02-P1-A](perf/plans/Q02-P1-A.sqlplan) |
| Q02 sayfa 1.000 | 256,9 | **274,5** | 297,5 | 274,5 | 520.734 | 0 | 50 | 1 | [Q02-P1000-A](perf/plans/Q02-P1000-A.sqlplan) |
| Q03 | 2.103,2 | **2.184,8** | 2.281,8 | 2.184,7 | 3.256.656 | 0 | 10 | 1 | [Q03-A](perf/plans/Q03-A.sqlplan) |
| Q04 | 386,6 | **401,9** | 418,5 | 401,8 | 85.052 | 0 | 1 | 1 | [Q04-A](perf/plans/Q04-A.sqlplan) |

Süre ≈ CPU (DOP 1, bekleme yok); fiziksel okuma 0 (sıcak önbellek). Mantıksal okuma 7 çalıştırmada sabit (Q01 ve Q03'te ±10 sayfa).

### 6.2 Plan analizi (aşama A)

| Vaka | Plan maliyeti | Bellek (verilen / kullanılan) | Tablo okumaları (`STATISTICS IO`) | Ana operatörler |
|---|---|---|---|---|
| Q01 | 88,2 | 53 MB / 26 MB | Orders 42.526 · OrderDetails 11.690 · **Worktable 3.604.121** | Merge Join · **Table Spool ×4** · Hash Match ×2 · Stream Aggregate ×5 |
| Q02-P1 | 58,7 | 29 MB / 12 MB | Orders 42.526 · Customers 472 · Payments 637 | **Clustered Index Scan** (Orders) · Sort (Top-N) · Nested Loops ×4 |
| Q02-P1000 | 58,7 | 29 MB / 12 MB | Orders 42.526 · **Customers 160.478 · Payments 316.347** | aynı plan; arama 50.000 satır için yapılır |
| Q03 | 109,2 | 104 MB / 48 MB | Orders 42.526 · OrderDetails 11.690 · **Worktable 3.191.508** | Merge Join · **Table Spool ×3** · Hash Match ×4 · Sort |
| Q04 | 81,1 | 8 MB / 4 MB | **Orders ×2 tarama: 85.052** | Clustered Index Scan ×2 · Hash Match ×2 |

### 6.3 Referans sonuçlar (F4'te birebir aynı çıkmalı)

| Vaka | Değer |
|---|---|
| Q01 | Toplam sipariş **671.898** · Ciro **7.515.908.889,11 ₺** · Müşteri **69.837** · Ciroya giren sipariş **597.667** · Ortalama sepet **12.575,41 ₺** |
| Q02 | Filtrelenmiş küme **134.185** sipariş (2.684 sayfa) · sayfa 1 OrderId 1371026 → 1370809 · sayfa 1.000 OrderId 1121535 → 1121220 · SHA-256: P1 `4607C3DA…C00D643A`, P1000 `3F69CC33…29CD86638` |
| Q03 | Telefon & Aksesuar 1.808.349.035,77 · Bilgisayar & Tablet 1.393.311.044,27 · Beyaz Eşya 537.785.966,53 · Elektronik 507.493.135,62 · Mobilya 418.241.030,58 · Foto & Kamera 356.474.570,42 · Spor & Outdoor 266.759.848,39 · Küçük Ev Aletleri 222.332.754,25 · Kadın Giyim 205.721.103,29 · Oyun & Konsol 181.178.192,60 · SHA-256 `31EF1ED5…7F023B2D` |
| Q04 | Satın alan müşteri **67.406** · tekrar eden **46.269** · oran **%68,64** |

Tam değerler ve 17 doğrulama kontrolü: [F3_A_verify.txt](perf/results/F3_A_verify.txt).

### 6.4 F4 — aşama karşılaştırması (medyan ms · mantıksal okuma) · 02.12.2026

Aynı ortam, veri ve parametreler; 1 ısınma + 7 ölçüm; her ölçümde `execution_count` tam 1 artışıyla çalıştırmaya bağlandı. Hızlanma ve azalma A'ya göre. Ham: [F4_comparison.csv](perf/results/F4_comparison.csv) ve `F4_<aşama>_runs.csv` / `_summary.csv`.

| Vaka (hedef) | A | B | C1 | C2 | D | E | **F (nihai)** | F: hızlanma · süre ↓ · okuma ↓ |
|---|---|---|---|---|---|---|---|---|
| **Q01** (≤ 500) | 2.246,5 · 3.669.966 | 283,2 · 42.526 | 2.849,0 · 3.635.295 | 233,5 · 2.507 | 32,2 · 4.287 | 29,1 · 4.287 | **34,3 · 4.287** ✅ | **×65,5** · %98,5 · %99,9 |
| **Q02 s.1** (≤ 50) | 144,8 · 43.086 | 137,0 · 43.370 | 0,3 · 647 | 0,4 · 751 | 1,2 · 749 | 1,1 · 749 | **1,3 · 749** ✅ | **×111** · %99,1 · %98,3 |
| **Q02 s.1000** (≤ 100) | 274,5 · 520.734 | 140,0 · 43.370 | 162,5 · 637.617 | 15,7 · 863 | 17,6 · 861 | 17,4 · 861 | **18,3 · 861** ✅ | **×15,0** · %93,3 · %99,8 |
| **Q03** (≤ 500) | 2.184,8 · 3.256.666 | 1.041,2 · 54.317 | 2.657,1 · 3.221.995 | 1.863,8 · 19.646 | 262,1 · 6.388 | 222,9 · 6.388 | **235,4 · 6.388** ✅ | **×9,3** · %89,2 · %99,8 |
| **Q04** (≤ 150) | 401,9 · 85.052 | 208,9 · 42.526 | 195,0 · 5.014 | 139,8 · 2.507 | 26,0 · 3.307 | 22,0 · 3.307 | **25,1 · 3.307** ✅ | **×16,0** · %93,8 · %96,1 |

Min/maks dahil tam tablo ve aday indeks koşuları (C1cand, C2cand) CSV'dedir. CPU süresi her vakada süreye eşittir (DOP 1, bekleme yok).

### 6.5 Bulgular

1. **Sorgu yazımı ilk ve en ucuz kazanç (A→B):** Q01 ×7,9 (3,67M → 42.526 okuma), Q03 ×2,1, Q04 ×1,9, Q02 derin sayfa ×2,0. İndeks gerektirmedi.
2. **İndeks tek başına çözüm değil (A→C1):** özgün Q01 ve Q03 indeksle **yavaşladı** (2.246 → 2.849 ms; 2.185 → 2.657 ms): Table Spool'lar kalırken plan iç içe döngülere döndü. Özgün Q02 derin sayfada okuma %22 arttı (aramalar 50.000 satır için hâlâ yapılıyor).
3. **Sorgu + indeks birlikte (C2):** Q02 her iki sayfada hedefin çok altına indi; Q01 ve Q04 rowstore indeksle hedefte.
4. **Rowstore tarih indeksi Q03'ü yavaşlattı (B→C2: 1.041 → 1.864 ms):** sıralı iki taramanın merge join'i yerine 3,6M kalemle hash join. Aday `IX_OrderDetails_ProductId` da Q03'ü yavaşlattı (C2cand 1.765 ms).
5. **Columnstore (E) analitik sorgularda belirleyici:** batch mode Express'te de çalışıyor (DOP 1). Q01 ×8, Q03 ×8,4, Q04 ×6,4 (C2'ye göre). Q02 sayfa 1'de plan değişti (0,4 → 1,1 ms, `MemoryGrantWarning`), mutlak etki ihmal edilebilir.
6. **Stored procedure (D) kendiliğinden hızlandırmadı:** D ile F aynı planları kullanır; farklar ölçüm gürültüsü içinde (Q03 262 / 235 ms, Q01 32 / 34 ms). SP'nin değeri güvenlik (yalnız EXECUTE yetkisi), doğrulama ve sözleşmedir.
7. **Ölçüm gürültüsü:** dizüstü bilgisayarda bazı koşularda maksimum süre yükseldi (ör. C2 Q03 maks 2.486 ms); karşılaştırmada medyan ve mantıksal okuma esas alındı. Mantıksal okuma her koşuda sabit.

### 6.6 Plan özeti (nihai F)

| Vaka | Kullanılan erişim | Mod | Not |
|---|---|---|---|
| Q01 | `NCCI_Orders` Index Scan → Hash Match ×2 | **Batch** | Spool yok, DISTINCT yok |
| Q02 | `IX_Orders_ShipCity_Status_OrderDate` seek (sayfa anahtarları) → 50 satır için PK/UQ seek | Row + Batch (sort) | Sort yalnız 50 satırda; `MemoryGrantWarning` (fazla bellek tahsisi, küçük) |
| Q03 | `NCCI_Orders` + `NCCI_OrderDetails` Index Scan → Hash Match ×4 | **Batch** | Spool yok |
| Q04 | `NCCI_Orders` Index Scan → Hash Match ×2 + Filter (HAVING) | **Batch** | Tek geçiş |

Plan dosyaları: `perf/plans/<vaka>-<aşama>.sqlplan` (A, B, C1, C2, C1cand, C2cand, D, E, F).

## 7. İndeksler

### 7.1 Nihai mimari (`Profile=FINAL`)

| İndeks | Tür | Anahtar / kolonlar | Hizmet ettiği sorgu | Boyut |
|---|---|---|---|---|
| `IX_Orders_ShipCity_Status_OrderDate` | Nonclustered rowstore | `(ShipCityId, Status, OrderDate DESC, OrderId DESC)` | Q02 Order Explorer (filtre + sıralama + OFFSET) | 34,9 MB |
| `NCCI_Orders` | Nonclustered columnstore | `OrderId, OrderDate, Status, CustomerId, Subtotal` | Q01 KPI, Q04 tekrar alışveriş, Q03 sipariş filtresi | 33,8 MB |
| `NCCI_OrderDetails` | Nonclustered columnstore | `OrderId, ProductId, Quantity, UnitPrice` | Q03 kategori cirosu | 28,2 MB |
| **Toplam** | | | | **96,9 MB** (veri dosyası 712 MB'ın ~%14'ü) |

### 7.2 Değerlendirilip alınmayanlar

| İndeks | Boyut | Neden alınmadı |
|---|---|---|
| `IX_Orders_OrderDate` INCLUDE `(Status, CustomerId, Subtotal)` | 58,2 MB | C aşamasında Q01/Q04'ü hedefe indirdi ama columnstore varken **hiçbir planda kullanılmadı**; Q03'ü yavaşlattı |
| `IX_OrderDetails_ProductId` INCLUDE `(Quantity, LineTotal)` | 91,0 MB | Q03'ü **yavaşlattı** (optimizer seçti; merge join yerine hash join) |
| `IX_Orders_CustomerId_OrderDate` INCLUDE `(Status)` | 40,7 MB | **Hiçbir planda kullanılmadı** (Q04 tarih/columnstore erişimini seçti) |

Depolama karşılaştırması: nihai üç indeks 96,9 MB; C düzeninin iki rowstore indeksi 93,1 MB idi — benzer maliyetle Q01/Q03/Q04'te ~×7–8 daha hızlı.

### 7.3 Columnstore notları (SQL Server Express)

- Express'te nonclustered columnstore ve **batch mode** çalışır (DOP 1). Express'in columnstore segment önbelleği sınırı (~352 MB) bu veri için yeterli (iki indeks 62 MB).
- **Hesaplanan kolon** (`LineTotal`) columnstore'a alınamaz (hata 35307) → Q03 tutarı tanımıyla hesaplar (D47).
- Sistem yalnızca raporlama yapar; columnstore'un yazma maliyeti (delta store, yeniden sıkıştırma) bu proje için risk değildir. Veri yeniden üretilirse indeksler 04 ile yeniden kurulur.

Ortak: Express'te paralellik olmadığından, okuma sayısını düşüren her değişiklik doğrudan süreye yansır.

## 8. F5 — C# veri erişim (Dapper) süresi · 02.12.2026

> **Bu tablo SQL benchmark'ı DEĞİLDİR** ve §6.4 ile aynı tabloda karıştırılmaz (D61). §6 sunucu tarafı süreyi (`dm_exec_query_stats`) ölçer; burada ölçülen, istemcideki repository çağrısının **duvar saati** süresidir: havuzdan bağlantı + SP çalıştırma + ağ (yerel) + Dapper eşlemesi.

### 8.1 Yöntem

- Test: `tests/ZoeNurAnalytics.Tests/Integration/DataAccessPerformanceTests.cs` (`Category=Performance`), çalıştırma `dotnet test --filter "Category=Performance"`; ham CSV için `ZOENUR_PERF_OUTPUT` ortam değişkeni.
- Protokol §4 ile aynı: sıcak önbellek, **1 ısınma + 7 ölçüm**, min / medyan / maks. Parametreler §1. Debug derlemesi, aynı makine, aynı SQL Server (RTM).
- Ölçülen yalnız repository çağrısıdır; her ölçümden sonra sonuç F3 referansıyla (değer / SHA-256) doğrulanır, doğrulama süreye dahil değildir.
- Süre için eşik iddiası yoktur (makineye bağlı).

### 8.2 Sonuç (plan referans parametreleriyle derlenmiş — izole koşu)

| Vaka | Dapper min | **Dapper medyan** | Dapper maks | Bilgi: F4 nihai SQL medyanı (§6.4, farklı metrik) |
|---|---|---|---|---|
| Q01 Dashboard KPI | 27,67 | **28,37 ms** | 31,64 | 34,3 ms |
| Q02 sayfa 1 | 0,96 | **1,30 ms** | 2,39 | 1,3 ms |
| Q02 sayfa 1.000 | 17,62 | **18,03 ms** | 18,95 | 18,3 ms |
| Q03 ilk 10 kategori | 205,48 | **220,83 ms** | 250,98 | 235,4 ms |
| Q04 tekrar alışveriş | 22,67 | **24,21 ms** | 27,04 | 25,1 ms |

Ham: [F5_dataaccess_runs.csv](perf/results/F5_dataaccess_runs.csv) · özet: [F5_dataaccess_summary.csv](perf/results/F5_dataaccess_summary.csv). Aynı gün ilk izole koşu: Q01 31,8 · Q02 1,3 / 17,6 · Q03 268,5 · Q04 31,8 ms (medyan) — oynaklık bu düzeyde.

**Yorum:** Dapper + bağlantı havuzu katmanının eklediği süre, SQL süresinin ölçüm oynaklığı içinde kalıyor; uygulama tarafında SQL'in kazandırdığını yiyen bir maliyet gözlenmedi. (İki metrik farklı yerde ölçüldüğü için "Dapper SQL'den hızlı" çıkarımı **yapılmaz**.)

### 8.3 Bulgu: parameter sniffing (TD15) ve `AUTO_CLOSE` (TD16)

Tam test paketinde aynı ölçüm çok farklı çıktı:

| Vaka | İzole (doğru plan) | Tam paket (başka parametreyle derlenmiş plan) |
|---|---|---|
| Q01 | 28,37 ms | **543,02 ms** |
| Q02 sayfa 1 | 1,30 ms | 10,20 ms |
| Q02 sayfa 1.000 | 18,03 ms | 24,78 ms |
| Q03 | 220,83 ms | **7.540,47 ms** |
| Q04 | 24,21 ms | 24,25 ms |

Neden: SP planı önbelleğe ilk giren çağrının parametreleriyle derlenir. Paket içinde boş aralık (2021) ve ters aralık testleri bazen referans çağrısından önce koşar. Kanıt ([F5_sniffing_probe.txt](perf/results/F5_sniffing_probe.txt), yalnız okuma): önbellek boşken önce 2021 → plan `ParameterCompiledValue='2021-01-01'`, Nested Loops; ardından 2025 aralığı **8.112 / 7.515 ms**. Ters aralıklı çağrı 50702 ile reddedilse de planı önbelleğe alır (Business doğrulaması bu yolu kapatır; dar ama geçerli aralık kapatmaz).

`AUTO_CLOSE = ON` (TD16) her boşta kalmada önbelleği sıfırladığı için planı fiilen "o anki ilk kullanıcı" belirler. F3/F4 ölçümleri bundan etkilenmedi: her vaka aynı oturumda ısınma çalıştırmasıyla başladı ve aynı parametreleri kullandı.

Düzeltme SP/DB değişikliği gerektirir; F5 kapsamında **yapılmadı**, karar bekliyor ([decisions.md](decisions.md) TD15, TD16). Ham: [F5_dataaccess_runs_sniffed_plan.csv](perf/results/F5_dataaccess_runs_sniffed_plan.csv).

## 9. F5b — HTTP yanıt süresi · 03.12.2026

> Üç ayrı metrik, üç ayrı yer (D61, D68): **SQL** = sunucu `dm_exec_query_stats` (§6) · **Dapper** = repository çağrısı (§8) · **HTTP** = istemcinin isteği göndermesinden yanıt gövdesinin tamamı okunana kadar (Kestrel + MVC + model bağlama + Business + Dapper + SQL + JSON). Aynı tabloda karıştırılmaz.

### 9.1 Yöntem

- Test: `Integration/ApiPerformanceTests.cs` (`Category=Performance`); API test içinde gerçek Kestrel ile, **Production** ortamı, yerel geri döngü **HTTP** (`127.0.0.1`, keep-alive; TLS yok).
- 1 ısınma + 7 ölçüm; her yanıtın gövdesi F3 referansıyla doğrulandı (doğrulama süreye dahil değil). Eşik iddiası yok.
- Dapper ölçümü **aynı koşuda** tekrarlandı (ikisi aynı koşullarda karşılaştırılabilsin). Koşu öncesi plan önbelleği boştu (TD16); ilk çağrılar referans parametreleriyle → doğru plan.
- ⚠️ **Makine yüklüydü** (Visual Studio açık; boşta ~2,5 GB RAM, CPU %21). Mutlak süreler F5'in izole ölçümünden yüksek (ör. Dapper Q01 28 → 40–47 ms); karşılaştırma aynı koşudaki Dapper ile yapılmalı.

### 9.2 Sonuç (iki koşu, medyan ms; ham: [F5b_api_runs.csv](perf/results/F5b_api_runs.csv), [F5b_api_runs_2.csv](perf/results/F5b_api_runs_2.csv) · özet: [F5b_summary.csv](perf/results/F5b_summary.csv))

| Vaka | HTTP min | **HTTP medyan** | HTTP maks | Durum | Yanıt (bayt) | Aynı koşuda Dapper medyan |
|---|---|---|---|---|---|---|
| Q01 Dashboard KPI | 37,8 · 37,9 | **49,9 · 48,5** | 63,4 · 81,0 | 200 | 116 | 40,0 · 47,1 |
| Q02 sayfa 1 | 2,4 · 1,9 | **3,6 · 2,5** | 5,8 · 6,1 | 200 | 9.382 | 3,2 · 2,1 |
| Q02 sayfa 1.000 | 20,7 · 23,2 | **23,8 · 26,0** | 27,5 · 62,2 | 200 | 9.455 | 23,7 · 26,3 |
| Q03 ilk 10 kategori | 264,4 · 269,9 | **324,5 · 288,0** | 373,8 · 398,9 | 200 | 1.100 | 272,3 · 320,0 |
| Q04 tekrar alışveriş | 28,3 · 26,5 | **29,3 · 29,9** | 35,9 · 36,9 | 200 | 75 | 28,3 · 29,3 |

**Yorum:** HTTP katmanının (Kestrel + MVC + JSON) eklediği süre, aynı koşudaki Dapper süresinin oynaklığı içinde kalıyor; en küçük değerler arasındaki fark ~0–1 ms. Süreyi belirleyen SQL'dir; en ağır uç ilk 10 kategori (~0,3 sn). Yanıtlar küçük (en büyüğü 50 satırlık sayfa, ~9,4 KB).

**Ölçülmeyenler:** HTTPS (TLS) maliyeti, eşzamanlı yük, p95/p99, soğuk başlangıç (TD16) ve sniffing'li plan (TD15; tam pakette Q03 ~8–9 sn gözlendi, §8.3).

## 10. F6.1 — TD15 parameter sniffing ve TD16 `AUTO_CLOSE` incelemesi · 04.12.2026

> **Yalnız okuma.** SP, indeks, DB ve sunucu ayarı değişmedi; önbellek temizleme komutu çalıştırılmadı. Öneriler **onay bekliyor**: [proposals/](perf/proposals/). Ortam, yöntem, sıra: [F61_environment.txt](perf/results/F61_environment.txt).
>
> ⚠️ **Ölçümler pil gücündeydi** (F3/F4 şarjda). Aynı plan ve aynı mantıksal okumayla süreler F4'ün **~2,1–2,4 katı** (Q03 en iyi plan 555 ms ↔ F4 235 ms). Varyantlar aynı koşullarda arka arkaya ölçüldüğü için **aralarındaki karşılaştırma geçerli**; mutlak değerlerin §6 hedefleriyle karşılaştırılması için şarjda yeniden ölçüm gerekir (§10.7).

### 10.1 Yöntem (özet)

- SP gövdesindeki SELECT, `sp_executesql` ile **benzersiz etiketli** metin olarak çalıştırıldı → her senaryo ilk çağrının parametreleriyle taze derlenir (SP'deki sniffing'in aynısı). Satır = planın derlendiği aralık (C), sütun = çalıştırılan aralık (E); her hücre **1 ısınma + 7 ölçüm**, medyan. Ham: [F61_td15_runs.csv](perf/results/F61_td15_runs.csv) (3.060 satır) · özet: [F61_td15_summary.csv](perf/results/F61_td15_summary.csv).
- Aralıklar (iki uç dahil): 1d · 7d · 30d · 90d · 365d (F3/F4 referansı) · ALL (1.095 gün) · **EMPTY** (2026-12, verinin bittiği tarihten sonra — ek senaryo; bugün 04.12.2026 olduğundan "son N gün" filtresi bunu üretir).
- **Doğruluk:** 35 (sorgu, aralık) grubunun hepsinde tüm varyant/derleme/koşularda **tek sonuç** (SHA-256). 365d sonuçları F3 referansıyla birebir.
- Gerçek SP'lerde (önbellek AUTO_CLOSE ile boşken) kontrol: [F61_realsp_probe.txt](perf/results/F61_realsp_probe.txt). Önerinin prosedür biçimi geçici (`#`) prosedürlerle doğrulandı: [F61_tempproc_validation.txt](perf/results/F61_tempproc_validation.txt).

### 10.2 Kök neden

Plan, önbelleğe **ilk giren çağrının** tarih aralığına göre derlenir; sonraki bütün çağrılar o planı kullanır. AUTO_CLOSE (TD16) her boşta kalmada önbelleği boşalttığı için planı fiilen "o an gelen ilk istek" belirler.

| Sorgu | Dar/boş aralıkla derlenen plan | Geniş aralıkta olan |
|---|---|---|
| Q01, Q04 | Aynı batch planı ama tahmin ~2.000 satır → **4,6 MB** bellek tahsisi | 672 bin satır gelir → hash tablosu **tempdb'ye taşar** (`SpillToTempDb`, `HashSpillDetails`), fiziksel okuma, CPU ≪ süre |
| Q03 | 1d: farklı birleştirme sırası, tahmin 3.470 ↔ gerçek 1,08 M. **EMPTY: Nested Loops + 1 milyon tekil arama** | 1d planı ×1,0–1,2 (zararsız). **EMPTY planı: 6 M mantıksal okuma, 10,6 sn / 25,3 sn** + taşma |
| Q02 | Sayfa 1000 dar planda 50.000 satırı Nested Loops ile atlar | 10 → 35–39 ms (hedef 100 ms içinde) |

Planlar: [perf/plans/F61-*.sqlplan](perf/plans/) · **PSP (SQL 2022) devreye girmedi**: matristeki 50 önbellek planının ve gerçek SP'lerin 8 planının hiçbirinde `Dispatcher` yok — PSP yalnız **eşitlik** koşullarında çalışır, buradaki koşul tarih **aralığı**.

### 10.3 Ölçüm matrisi — bugünkü gövde (BASE), medyan ms

**Q01 Dashboard KPI**

| derleme ↓ / çalıştırma → | 1d | 7d | 30d | 90d | 365d | ALL | EMPTY |
|---|---|---|---|---|---|---|---|
| 1d | 6,0 | 17,1 | **502,7** | **533,2** | **531,5** | **908,6** | — |
| 7d | 4,9 | 10,8 | 20,9 | **519,8** | **558,7** | **684,6** | — |
| 30d | 4,1 | 11,0 | 24,7 | 40,8 | 80,3 | 269,9 | — |
| 365d | 6,0 | 12,5 | 19,6 | 39,5 | 73,1 | 219,6 | — |
| ALL | 6,0 | 10,4 | 18,8 | 43,5 | 75,2 | 205,8 | — |
| EMPTY | 7,0 | 13,8 | **441,3** | **490,1** | **537,1** | **878,4** | 1,3 |

**Q03 İlk 10 kategori**

| derleme ↓ / çalıştırma → | 1d | 7d | 30d | 90d | 365d | ALL | EMPTY |
|---|---|---|---|---|---|---|---|
| 1d | 141,5 | 166,9 | 216,1 | 343,7 | 648,9 | 1.415,9 | — |
| 30d | 125,0 | 140,8 | 182,7 | 294,0 | 529,7 | 1.492,0 | — |
| 365d | 107,7 | 131,5 | 163,8 | 274,6 | 555,0 | 1.475,8 | — |
| ALL | 182,2 | 218,9 | 254,1 | 338,3 | 581,9 | 1.464,1 | — |
| EMPTY | 35,6 | **585,3** | **1.034,3** | **2.695,5** | **10.622,9** | **25.251,1** | 2,0 |

**Q04 Tekrar alışveriş**

| derleme ↓ / çalıştırma → | 1d | 7d | 30d | 90d | 365d | ALL | EMPTY |
|---|---|---|---|---|---|---|---|
| 1d | 4,0 | 10,0 | 19,1 | **468,1** | **532,5** | **660,9** | — |
| 7d | 6,0 | 8,0 | 19,6 | 36,6 | 66,9 | 168,8 | — |
| 365d | 4,0 | 9,1 | 16,9 | 31,2 | 56,8 | 137,2 | — |
| EMPTY | 4,0 | 11,1 | 21,1 | **459,7** | **502,0** | **677,1** | 1,0 |

**Q02** (sayfa 1 her senaryoda 2–5 ms) · sayfa 1000: 30d+ derlemede 7–12 ms, 1d/7d/EMPTY derlemesinde geniş aralıkta **30–39 ms**. Tam tablo: özet CSV.

Gerçek SP'lerde aynı tablo: önce 1 gün → ardından 2025 yılı Q01 588–622 ms, Q03 582–597 ms, Q04 543–569 ms; önce 2025 → Q01 197 ms (ilk, soğuk) sonra doğru plan.

### 10.4 Çözüm seçenekleri — medyan ms

| Sorgu · aralık | Taze derleme (C = E) | **BASE en kötü** | `RECOMPILE` | `OPTIMIZE FOR UNKNOWN` |
|---|---|---|---|---|
| Q01 · 1d | 6,0 | 7,0 | 16,0–16,6 | 4,7–7,8 |
| Q01 · 365d | 73,1 | **558,7** | 78,1–83,8 | 78,0–82,6 |
| Q01 · ALL | 205,8 | **908,6** | 219,7–240,9 | 209,1–265,8 |
| Q03 · 1d | 141,5 | 182,2 | 150,2–151,4 | 123,4–127,2 |
| Q03 · 365d | 555,0 (en iyi derleme 529,7) | **10.622,9** | 558,3–567,8 | 537,4–605,4 |
| Q03 · ALL | 1.464,1 (en iyi 1.415,9) | **25.251,1** | 1.422,1–1.464,0 | 1.489,9–1.568,3 |
| Q03 · EMPTY | 2,0 | 2,0 | 21,0 | 5,5 |
| Q04 · 365d | 56,8 | **532,5** | 66,4–72,2 | 58,2–62,5 |
| Q04 · ALL | 140,8 (en iyi 137,2) | **677,1** | 141,0–152,7 | 137,0–145,0 |
| Q02 s.1 · 365d | 2,8 | 4,0 | 19,1–19,9 | 3,0–4,0 |
| Q02 s.1000 · 365d | 10,4 (en iyi 9,6) | 38,6 | 23,4–23,5 | **35,7–37,5** |

Aralıklar: RECOMPILE derleme çağrısı 1d ve EMPTY · UNKNOWN derleme çağrısı 1d, ALL ve EMPTY · BASE en kötü = 7 derleme aralığının en yavaşı.

| Seçenek | SQL 2022 Express + uyumluluk 160'ta | Sonuç |
|---|---|---|
| `OPTION (RECOMPILE)` | Destekleniyor | Sniffing yok; her çağrıda derleme: Q01/Q04 +8–10 ms, Q02 +15–20 ms, Q03 +25–45 ms. Plan önbelleğe girmez → **bellek tahsisi geri bildirimi çalışmaz**, Q03 her çağrıda tam tahsis ister (365d: 667 MB, ALL: 1,2 GB — Express'in ~1,4 GB tampon havuzundan). Plan Query Store'da izlenir ama DMV'de görünmez |
| `OPTIMIZE FOR UNKNOWN` | Destekleniyor | Plan parametre değerinden **bağımsız**: Q01/Q04'te en geniş aralığın planıyla **aynı plan hash'i**, Q03'te 90d planı. Derleme maliyeti yok (önbellek). Q03 bellek tahsisi sabit 410 MB (bugünkü 365d planı 667 MB, ALL planı 1,2 GB). Q02 sayfa 1000'i kötüleştiriyor (35 ms) |
| Parameter Sensitive Plan Optimization | Ayar açık (`PARAMETER_SENSITIVE_PLAN_OPTIMIZATION = 1`), uyumluluk 160 | **Bu sorgularda uygulanmıyor** — yalnız eşitlik koşulu; 58 planda `Dispatcher` yok |
| Query Store hints | `sp_query_store_set_hints` mevcut, Query Store READ_WRITE | Teknik olarak mümkün (SP'ye dokunmadan aynı `OPTION`'ı ekler) ama ipucu **kodda değil DB'de** yaşar: `05_procedures.sql` yeniden çalıştırılınca query_id değişebilir, DB yeniden kurulunca kaybolur, repoda görünmez. Etki, ilgili `OPTION` ile aynı olur (ayrı ölçülmedi) |
| Sorgu yapısını iyileştirmek | — | Kök neden yapı değil tahmindir (tek tablo aralık taraması). Aralık uzunluğuna göre iki alt SP'ye ayırmak dar/geniş kovaları ayırır ama kova içindeki sniffing (ör. Q01 7d→90d = 520 ms) sürer ve bakım iki katına çıkar. Ölçülmedi, önerilmiyor |

### 10.5 Önerilen TD15 çözümü (onay bekliyor)

**Q01, Q03, Q04 → `OPTION (OPTIMIZE FOR UNKNOWN)`; Q02 değişmez.** Dosya: [F61_TD15_optimize_for_unknown.sql](perf/proposals/F61_TD15_optimize_for_unknown.sql).

Prosedür biçiminde doğrulama (geçici `#` prosedür, derleme önce EMPTY / 1d / ALL ile yapıldı, 365d medyan ms):

| | Bugünkü gövde (en kötü) | Öneri (en kötü) | Sonuç F3 ile |
|---|---|---|---|
| Q01 | 531,9 · 576,8 | **74,8 · 95,6 · 77,5** | birebir |
| Q03 | **10.624,1** · 552,5 | **556,6 · 572,2 · 577,1** | SHA-256 birebir |
| Q04 | 528,4 · 545,9 | **68,1 · 64,3 · 65,9** | birebir |

Neden RECOMPILE değil: aynı korumayı derleme maliyeti olmadan veriyor, plan önbellekte kalıyor (DMV ile izlenebilir, bellek geri bildirimi çalışır) ve Q03'ün bellek tahsisi sabit ve daha küçük. Bedeli: Q03 ALL'da en iyi plana göre +%2–7; Q01 1d'de fark yok.

### 10.6 TD16 — `AUTO_CLOSE` ölçümü

Ham: [F61_td16_autoclose.txt](perf/results/F61_td16_autoclose.txt) (Q04 SP'si, 2025; her soğuk açılış hata günlüğüne bir "Starting up database" ekledi).

| Durum | Bağlantı açma | İlk SP çağrısı | İkinci çağrı |
|---|---|---|---|
| **Soğuk** (DB kapalı, 5 tekrar) | 116,6–173,2 ms | 116,0–206,9 ms | 58,7–79,1 ms |
| **Sıcak** (DB açık, 5 tekrar) | 5,9–7,7 ms | 59,1–81,7 ms | 62,9–89,1 ms |
| Havuz, 60 sn boşta | 0,2 ms | 63,2 ms | 66,7 ms |
| **Havuz, 9 dk boşta** | **160,4 ms** (soğuk) | **128,9 ms** | 64,6 ms |

- Bağlantı havuzu DB'yi yalnız boşta bağlantılar duruyorken açık tutar; havuz boştaki bağlantıları birkaç dakika sonra kapatınca DB kapanır, sonraki istek **soğuk** başlar (+~150 ms açılış, +~60–130 ms ilk sorgu) ve **plan önbelleği sıfırlanır** → TD15'in ilk istek ruleti her seferinde yeniden oynanır.
- `AUTO_CLOSE OFF`: veri/şema değişmez; DB açık kalır (birkaç MB bellek), planlar ve sayfalar korunur. Sunucu yeniden başlarsa önbellek yine boşalır (TD15 çözümü bu yüzden ayrıca gerekli). Komut ve geri dönüş: [F61_TD16_auto_close_off.sql](perf/proposals/F61_TD16_auto_close_off.sql).

### 10.7 Hedefler ve açık nokta

| Hedef (F3/F4 medyan, 365d) | F4 (şarjda) | F6.1 pil — en iyi plan | F6.1 pil — öneri, en kötü sıra | Değerlendirme |
|---|---|---|---|---|
| Q01 ≤ 500 ms | 34,3 | 73,1 | 95,6 | ✅ pilde bile |
| Q02 s.1 ≤ 50 ms | 1,3 | 2,8 | 4,0 (değişmiyor) | ✅ |
| Q02 s.1000 ≤ 100 ms | 18,3 | 9,6–11,5 | 38,6 (değişmiyor) | ✅ |
| Q03 ≤ 500 ms | 235,4 | 529,7–555,0 | 577,1 | ⚠️ **pilde hiçbir varyant hedefin altında değil**; en iyi plan bile 530 ms. Şarjda yeniden ölçülmeli |
| Q04 ≤ 150 ms | 25,1 | 56,8 | 68,1 | ✅ pilde bile |

**Ölçülmeyenler:** şarjda yeniden ölçüm (öneri onaylanırsa uygulama sonrası 06 protokolüyle yapılmalı), eşzamanlı yük, Query Store hint'in kendisi, HTTP katmanında sniffing.

## 11. F6.2 — TD15 ve TD16 uygulaması, öncesi/sonrası doğrulama · 04.12.2026

Ortam ve yöntem: [F62_environment.txt](perf/results/F62_environment.txt). **Şarjda** (BatteryStatus=2, ölçüm boyunca dört kez okundu), Balanced güç planı, sıcak önbellek. Kontrol: öncesi taze planla Q03 365 gün 226 ms (F4: 235), Q01 27,7 (F4: 34), Q04 22,2 (F4: 25) → F6.1'deki pil yavaşlığı yok; sayılar F3/F4 hedefleriyle karşılaştırılabilir.

Ham ve özet: SQL [F62_sql_runs.csv](perf/results/F62_sql_runs.csv) (3.990 satır) · [F62_sql_summary.csv](perf/results/F62_sql_summary.csv) · derlenen planlar [F62_sql_plans.csv](perf/results/F62_sql_plans.csv) · Dapper/HTTP [F62_app_runs.csv](perf/results/F62_app_runs.csv) · [F62_app_summary.csv](perf/results/F62_app_summary.csv) · gerçek planlar `perf/plans/F62-{BEFORE,AFTER}-*.sqlplan` (24) · AUTO_CLOSE [F62_td16_autoclose.txt](perf/results/F62_td16_autoclose.txt) · uygulama doğrulaması [F62_td15_apply_verify.txt](perf/results/F62_td15_apply_verify.txt) · yedek [F62_pre_change_backup.txt](perf/results/F62_pre_change_backup.txt) · durum fotoğrafı [F62_db_snapshot.txt](perf/results/F62_db_snapshot.txt).

### 11.1 Ne değişti

| | Değişiklik | Kanıt |
|---|---|---|
| TD15 (D78) | `usp_GetDashboardKpis`, `usp_GetTopCategories`, `usp_GetRepeatCustomerRate` ana SELECT'ine `OPTION (OPTIMIZE FOR UNKNOWN)`; `usp_SearchOrders` aynı | Canlı tanım farkı her prosedürde yalnız bu satır; `usp_SearchOrders` SHA-256 öncesiyle aynı · parametreler, sonuç kolonları, `app_salespulse_reader` EXECUTE izinleri aynı · 13 doğrulama hatası denemesi 50701–50707 ile 13/13 |
| TD16 (D79) | `ALTER DATABASE [ZoeNurAnalyticsDb] SET AUTO_CLOSE OFF` (ROLLBACK IMMEDIATE yok; açık oturum 0'dı; servis yeniden başlatılmadı) | `is_auto_close_on` 1 → 0; test DB'si 1 (dokunulmadı) |
| Geri dönüş (D80) | `database/rollback/F62_rollback_procedures.sql` (canlıdan okunmuş 4 tanım + SHA-256) · `F62_rollback_auto_close.sql` | `VERIFY` iki kez: değişiklikten önce (4/4 aynı) ve sonra (3 farklı tanımı transaction içinde birebir geri yükledi, sonra geri aldı) |

### 11.2 SQL — gerçek prosedür, en kötü derleme sırası (medyan ms, 1 ısınma + 7 ölçüm)

Her hücre: 7 derleme aralığının (EMPTY, 1d … ALL) **en kötüsü** · parantezde taze plan (aynı aralıkla derlenmiş). Tam matrisler: özet CSV.

| Çalıştırılan aralık | Q01 öncesi | Q01 sonrası | Q03 öncesi | Q03 sonrası | Q04 öncesi | Q04 sonrası |
|---|---|---|---|---|---|---|
| EMPTY | 1,0 (0,0) | 1,0 (1,0) | 2,0 (0,0) | 3,0 (2,0) | 1,0 (1,0) | 1,0 (1,0) |
| 1d | 2,0 (2,0) | 3,0 (2,0) | 69,0 (45,1) | 60,6 (46,3) | 2,0 (2,0) | 3,0 (2,0) |
| 7d | 5,5 (4,0) | 5,0 (5,0) | **542,9** (53,0) | 59,5 (53,5) | 5,0 (5,0) | 4,0 (4,0) |
| 30d | **495,0** (8,0) | 9,0 (8,0) | **679,0** (67,8) | 75,5 (72,5) | 8,0 (6,1) | 7,0 (6,0) |
| 90d | **511,8** (15,0) | 18,0 (17,1) | **1.153,5** (113,6) | 117,7 (117,7) | **508,1** (11,5) | 15,6 (14,0) |
| **365d** | **528,2** (27,7) | **33,1** (30,0) | **7.546,8** (226,0) | **231,1** (224,1) | **513,6** (22,2) | **25,6** (24,0) |
| ALL | **577,7** (78,0) | 90,1 (90,1) | **13.296,2** (576,0) | 633,1 (605,4) | **570,0** (52,5) | 56,0 (53,5) |

- **Sonrası her sorgunun tek planı var:** 7 derleme aralığının hepsinde aynı plan hash'i (Q01 `0x5E7D…25B6`, Q03 `0x0175…2AB9`, Q04 `0xF9C5…69A2`); planın `ParameterCompiledValue`'su boş — plan hiçbir çağrının parametresiyle derlenmiyor. Öncesi: Q01/Q04 2, Q03 **6** farklı plan.
- **En kötü / en iyi oranı (365 gün):** öncesi Q01 ×19 · Q03 **×35** · Q04 ×23 → sonrası ×1,1 · ×1,1 · ×1,1.
- **Mantıksal okuma (365 gün, en kötü):** Q03 6.056.496 → **6.440** · Q01 4.890 → 4.310 · Q04 3.394 → 3.330. CPU (en kötü): Q03 2.471 → 231 ms · Q01 95 → 33 ms.
- **Bedel:** tüm veri (ALL) aralığında, öncesinin en iyi planına göre Q01 77,0 → 85,5–90,1 (+%11–17), Q03 544,1 → 584,2–633,1 (+%7–16). 1d–365d aralığında fark ölçüm oynaklığı içinde.
- **Q02 (değişmedi):** sayfa 1 her senaryoda 0–2 ms; sayfa 1000 en kötü 17 ms (dar planla), öncesi/sonrası aynı.
- **Doğruluk:** 35 (sorgu, aralık) grubunun hepsinde iki fazın × 7 derlemenin × 8 koşunun sonuç özeti **tek**; 35/35 F6.1 özetleriyle (F3 referansıyla doğrulanmış) aynı.

### 11.3 Gerçek plan karşılaştırması (365 gün çalıştırıldı)

| Sorgu · derleme | Öncesi | Sonrası |
|---|---|---|
| Q01 · EMPTY/1d | tahmin 1–2.034 satır / gerçek 671.898 · tahsis 5,1–5,5 MB · **`SpillToTempDb`, `HashSpillDetails`** | tahmin 328.634 · tahsis 28,6 MB (8,8 MB kullanıldı) · uyarı yok |
| Q03 · EMPTY | **3 Nested Loops**, 597.667 + 1.080.208 tek tek arama · tahsis 72 MB · **tempdb'ye taşma** | 1 Nested Loops (kategori), columnstore hash join · tahsis **400 MB sabit** (öncesi taze 365d: 651 MB) · uyarı yok |
| Q04 · EMPTY/1d | tahmin 1–2.034 · tahsis 5,1–5,3 MB · **taşma** | tahmin 328.634 · tahsis 15,4 MB · uyarı yok |
| Q02 s.1000 | `MemoryGrantWarning` (68 MB ayrılıp 1,5 MB kullanılıyor) | aynı — Q02 değişmedi (TD13) |

Not: `dm_exec_query_stats.last_spills` batch-mode hash taşmasını göstermedi (0); taşma kanıtı gerçek plandaki uyarıdır. Taşan planlarda süre ≫ CPU (Q01 528 ms / 95 ms CPU) — bekleme tempdb'de.

### 11.4 Dapper (repository çağrısı) — medyan ms, 365 gün

| | Öncesi · taze | Öncesi · **önce boş aralık** | Sonrası · taze | Sonrası · önce boş aralık |
|---|---|---|---|---|
| Q01 | 37,2 | **530,9** | 31,1 | **30,8** |
| Q02 s.1 | 2,2 | 1,0 | 1,0 | 1,1 |
| Q02 s.1000 | 19,3 | 18,3 | 17,7 | 17,9 |
| Q03 | 243,2 | **7.742,2** | 235,5 | **236,2** |
| Q04 | 26,1 | **516,6** | 24,7 | **24,2** |

### 11.5 HTTP (istek → gövdenin tamamı) — medyan ms, 365 gün

| | Öncesi · taze | Öncesi · **önce boş aralık** | Sonrası · taze | Sonrası · önce boş aralık |
|---|---|---|---|---|
| Q01 | 42,5 | **532,5** | 32,7 | **34,1** |
| Q02 s.1 | 3,3 | 2,7 | 2,3 | 2,7 |
| Q02 s.1000 | 20,3 | 19,0 | 18,5 | 19,7 |
| Q03 | 250,8 | **7.602,6** | 233,4 | **225,0** |
| Q04 | 27,2 | **512,7** | 24,9 | **25,4** |

Her ölçülen yanıt F3 referansıyla doğrulandı (HTTP 200, aynı gövde boyutu). SQL, Dapper ve HTTP süreleri **ayrı metriklerdir** (§8, §9); toplanmaz.

### 11.6 TD16 — `AUTO_CLOSE` öncesi/sonrası (Q04 SP'si; ms)

| Durum | Öncesi (ON) | Sonrası (OFF) |
|---|---|---|
| Bütün bağlantılar kapandıktan sonra (×5) | DB **kapandı** (sayfa 0, plan 0) · açılış **51–62** · ilk SP **52–72** · her seferinde +1 "Starting up database" | DB **açık** (1.282 sayfa, 4 plan) · açılış **2,8–3,5** · ilk SP 23–43 · günlük +0 |
| DB açıkken (×5) | açılış 2,8–3,2 · SP 22–25 | açılış 2,7–3,4 · SP 24–25 |
| Havuz, 60 sn boşta | açılış 0,1 · SP 24,7 | açılış 0,1 · SP 31,7 |
| **Havuz, 9 dk boşta** | havuz bağlantıyı bırakmış, **DB kapanmış** · açılış **52,6** · SP **52,2** · +1 başlatma | DB açık, plan önbellekte · açılış **2,9** · SP **26,8** · +0 |
| Hata günlüğü "Starting up database" | 46 → 53 (ölçüm boyunca **7** açılış) | 58 → 58 (**0**) |

Sunucu yeniden başlarsa önbellek yine boşalır; TD15 sayesinde ilk çağrının aralığı artık planı bozmaz.

### 11.7 Hedefler (F3/F4 referans SQL medyanı, 365 gün, şarjda)

| Hedef | F4 | Sonrası · taze | Sonrası · **en kötü derleme sırası** | Öncesi · en kötü | Sonuç |
|---|---|---|---|---|---|
| Q01 ≤ 500 ms | 34,3 | 30,0 | **33,1** | 528,2 ❌ | ✅ |
| Q02 s.1 ≤ 50 ms | 1,3 | 2,0 | **2,0** | 2,0 | ✅ |
| Q02 s.1000 ≤ 100 ms | 18,3 | 4,0 | **17,0** | 16,0 | ✅ |
| Q03 ≤ 500 ms | 235,4 | 224,1 | **231,1** | 7.546,8 ❌ | ✅ |
| Q04 ≤ 150 ms | 25,1 | 24,0 | **25,6** | 513,6 ❌ | ✅ |

**Beş hedefin beşi, derleme sırasından bağımsız olarak karşılandı** (öncesinde en kötü sırada üçü aşılıyordu). Diğer aralıklar §11.2'de; hedef dışı kalan tek bölge yok, ama "ALL" aralığı hedef kapsamında değil (Q03 ALL ~585–633 ms; TD17).

**Ölçülmeyenler:** eşzamanlı yük · sunucu yeniden başlatma sonrası ilk istek (servis yeniden başlatılmadı) · Query Store hint'i (seçilmedi). Kalan borç: TD13 (Q02 bellek tahsisi), TD17.

---

## 12. F7 — Genel Bakış sayfası: yeni sorgular, katman süreleri, eşzamanlılık · 04.12.2026

F7'de beş yeni stored procedure (Q05–Q09) ve sekiz paralel çağrıyla dolan Genel Bakış sayfası eklendi. **Yeni indeks yok, sunucu ayarı değişmedi** (D87). Ölçüm ortamı ve yöntem: [F7_environment.txt](perf/results/F7_environment.txt) · ham veri: [F7_sql_runs.csv](perf/results/F7_sql_runs.csv) (1.720 ölçüm), [F7_sql_summary.csv](perf/results/F7_sql_summary.csv), [F7_sql_plans.csv](perf/results/F7_sql_plans.csv), [F7_app_runs.csv](perf/results/F7_app_runs.csv), [F7_concurrency.csv](perf/results/F7_concurrency.csv) · doğruluk: [F7_verify.txt](perf/results/F7_verify.txt) (49/49) · veritabanı öncesi/sonrası: [F7_db_snapshot.txt](perf/results/F7_db_snapshot.txt). Hepsi **şarjda** (D82), sunucu önbelleği temizlenmeden.

| Kod | Prosedür | Uç |
|---|---|---|
| Q05 | `usp_GetDataCoverage` | `GET /api/dashboard/data-coverage` |
| Q06 | `usp_GetMonthlySalesTrend` | `GET /api/dashboard/sales-trend` |
| Q07 | `usp_GetTopCities` | `GET /api/dashboard/top-cities` |
| Q08 | `usp_GetOrderStatusDistribution` | `GET /api/dashboard/order-status-distribution` |
| Q09 | `usp_GetTopProducts` | `GET /api/dashboard/top-products` |

### 12.1 SQL — en kötü derleme sırası (medyan ms; her hücre 4 derleme × 5 ölçümün en kötü medyanı)

Derleme sırası EMPTY → 1d → 365d → ALL; her derlemeden önce yalnız o prosedüre `sp_recompile`. Q01–Q04 F6.2 gövdeleriyle **yeniden** ölçüldü (regresyon kontrolü).

| Sorgu | 1d | 7d | 30d | 90d | **365d** | ALL | EMPTY | Okuma (365d) | Bellek tahsisi (365d) |
|---|---|---|---|---|---|---|---|---|---|
| Q01 | 4,0 | 4,0 | 8,0 | 15,7 | **28,0** | 86,6 | 1,0 | 4.310 | 28,6 MB |
| Q02 s.1 | 2,0 | 2,0 | 1,0 | 1,5 | **1,0** | 1,0 | 1,0 | 922 | 66,7 MB |
| Q02 s.1000 | 1,0 | 2,0 | 6,0 | 16,7 | **16,7** | 21,5 | 0,5 | 1.034 | 66,7 MB |
| Q03 | 45,6 | 51,5 | 73,5 | 111,6 | **227,6** | 606,6 | 3,0 | 6.440 | 400,1 MB |
| Q04 | 3,0 | 3,5 | 8,0 | 12,0 | **23,1** | 51,6 | 1,0 | 3.330 | 15,4 MB |
| Q05 | 11,0 | 12,0 | 10,7 | 9,1 | **9,0** | 9,5 | 9,0 | 2.670 | 4,5 MB |
| Q06 | 3,0 | 4,0 | 10,0 | 31,0 | **84,0** | 234,3 | 1,0 | 3.691 | 69,5 MB |
| Q07 | 97,3 | 97,1 | 118,3 | 132,3 | **225,2** | 449,8 | 1,0 | 8.174 | 104,2 MB |
| Q08 | 2,5 | 3,0 | 3,0 | 4,0 | **5,0** | 7,5 | 2,0 | 2.690 | 70,5 MB |
| Q09 | 43,6 | 49,6 | 53,2 | 75,0 | **102,1** | 212,5 | 1,0 | 6.389 | 288,1 MB |

- **Parameter sniffing:** yeni beş prosedürün her biri `OPTION (OPTIMIZE FOR UNKNOWN)` taşıyor; dört derleme sırasının hepsinde **tek plan özeti** ([F7_sql_plans.csv](perf/results/F7_sql_plans.csv)), en iyi/en kötü sıra farkı gürültü düzeyinde. TD15'in kalıbı yeni sorgulara taşınmadı.
- **Sonuç tutarlılığı:** 70 (sorgu, aralık) grubunun hepsinde **tek sonuç özeti**; hiçbir ölçümde **spill yok**.
- Q05 parametresizdir (aralık sütunu yalnız tekrar). Q06 matriste aralıkla doğrudan çağrıldı; uygulama onu hep **12 aylık pencereyle** çağırır (D85), bu yüzden uygulamadaki süresi seçilen aralıktan bağımsız ~77 ms'dir (§12.3).
- Q07 (`Orders.Subtotal`, `ShipCityId`'ye göre gruplama) 1 günde bile ~91–97 ms sürüyor: o koşuda 6.271 mantıksal okuma ve ~91 ms CPU ölçüldü (EMPTY'de 72 okuma). Dar aralıktaki bu sabit maliyetin kök nedeni **incelenmedi**; hedef karşılandığı için indeks önerisi **yapılmadı** (D87). F8'de plan incelemesi için aday.

### 12.2 Hedefler

| Hedef | Ölçülen (365d, en kötü sıra) | Sonuç |
|---|---|---|
| **F6.2 hedefleri (değişmedi)** | | |
| Q01 ≤ 500 ms | 28,0 | ✅ |
| Q02 s.1 ≤ 50 ms | 1,0 (aralıklar boyunca en kötü 2,0) | ✅ |
| Q02 s.1000 ≤ 100 ms | 16,7 | ✅ |
| Q03 ≤ 500 ms | 227,6 | ✅ |
| Q04 ≤ 150 ms | 23,1 | ✅ |
| **F7'de konan hedefler** | | |
| Q06 · Q07 · Q09 ≤ 500 ms (SQL, 365d) | 84,0 · 225,2 · 102,1 | ✅ |
| Q05 · Q08 ≤ 150 ms (SQL, 365d) | 9,0 · 5,0 | ✅ |
| Sayfa (tek kullanıcı, 365d, HTML'nin tamamı) ≤ 1.000 ms | 331,0 | ✅ |

F7 hedefleri F6.2'nin mantığıyla kondu: toplama yapan sorgu 500 ms, sabit boyutlu/küçük sorgu 150 ms; sayfa için bir saniye (kullanıcının "anlık" algısının üst sınırı). **ALL aralığı hedef kapsamında değil** (TD17); ölçüldü ve raporlandı: en ağır Q03 606,6 ms.

### 12.3 Dapper (repository çağrısı) ve HTTP (istek → gövdenin tamamı) — medyan ms (1 ısınma + 7 ölçüm)

| Uç | Dapper 1d | 30d | **365d** | ALL | EMPTY | HTTP 1d | 30d | **365d** | ALL | EMPTY | Gövde (365d) |
|---|---|---|---|---|---|---|---|---|---|---|---|
| data-coverage | 9,4 | | | | | 10,8 | | | | | 82 B |
| kpis | 2,7 | 7,8 | **31,6** | 82,5 | 0,8 | 3,1 | 9,1 | **30,3** | 81,8 | 1,1 | 116 B |
| sales-trend | 76,7 | 77,2 | **77,1** | 80,3 | 71,3 | 77,7 | 78,8 | **76,8** | 95,3 | 73,1 | 1.757 B |
| top-cities | 92,9 | 104,7 | **202,1** | 421,7 | 0,7 | 97,2 | 107,9 | **206,8** | 460,7 | 0,9 | 1.001 B |
| order-status-distribution | 1,8 | 2,1 | **3,9** | 6,8 | 0,7 | 2,9 | 3,0 | **4,2** | 7,4 | 1,0 | 235 B |
| top-products | 43,4 | 52,9 | **103,8** | 210,3 | 0,7 | 46,0 | 53,6 | **104,4** | 212,1 | 0,9 | 1.774 B |
| top-categories (F5) | | | | | | 48,9 | 75,1 | **217,8** | 584,1 | 3,1 | 1.100 B |
| repeat-customer-rate (F5) | | | | | | 2,8 | 7,3 | **24,5** | 50,4 | 0,8 | 75 B |

- Dapper ile HTTP arasındaki fark (serileştirme + Kestrel + istemci) çoğu hücrede **0–5 ms**; istisnalar ALL'de il ucu (~39 ms) ve trend (~15 ms). Nedeni ayrıca ölçülmedi (iki ayrı ölçüm grubu, aynı anda koşmadılar).
- `sales-trend` EMPTY'de bile ~71 ms: pencere (Oca–Ara 2026) Ocak–Kasım verisini içerir; boş olan yalnız seçilen ay.

### 12.4 Sayfa — WebUI veri toplama ve tam sayfa (medyan ms)

"Veri" = `DashboardPageService.BuildAsync` (8 paralel API çağrısı, kapsam 10 dk önbellekte), "Sayfa" = `GET /` → HTML'nin tamamı (Razor dahil).

| Aralık | Veri | Sayfa | Sayfa − Veri (Razor) | HTML |
|---|---|---|---|---|
| Bugün (30.11.2026) | 124,9 | 130,8 | ~6 | 74,2 KB |
| Son 30 gün | 144,5 | 155,2 | ~11 | 74,2 KB |
| Yılbaşından bugüne (varsayılan) | 303,5 | 310,6 | ~7 | 74,3 KB |
| **Son 365 gün** | **330,6** | **331,0** | ~0 | 74,3 KB |
| Tüm veri | 766,5 | 782,1 | ~16 | 72,2 KB |
| Özel: 2025 | 316,5 | 327,1 | ~11 | 74,3 KB |
| Özel: Aralık 2026 (boş) | 80,5 | 76,7 | ~0 | 41,9 KB |

- Sayfa süresi en yavaş paralel çağrıya eşit (365d'de `top-categories` 218 + `top-cities` 207 ms aynı anda) — çağrılar sıralı olsaydı ~670 ms olurdu.
- Razor çizimi ölçüm gürültüsü düzeyinde (≤ ~16 ms). Tarayıcıdaki grafik çizimi (Chart.js) bu ölçüme dahil **değil**; ayrı ölçülmedi.
- Gerçek uygulamada (ayrı süreçler, `dotnet run`) tek elle açılış: 0,33 sn — test içi ölçümle uyumlu.

### 12.5 Eşzamanlılık ve SQL Express bellek sınırı (Son 365 gün, 3 tur)

| Eşzamanlı sayfa | Sayfa medyanı | En kötü | Tepe tahsis (verilen) | Tepe istek | Bekleyen tahsis | `RESOURCE_SEMAPHORE` beklemesi |
|---|---|---|---|---|---|---|
| 1 | 306,7 | 319,6 | 934,5 MB | 934,5 MB | 0 | 0 |
| 2 | 569,5 | 599,3 | 1.824,9 MB | 1.824,9 MB | 0 | 0 |
| 4 | 811,4 | 952,8 | 3.548,6 MB | 3.548,6 MB | 0 | 0 |
| 8 | 1.382,4 | 1.624,7 | 5.038,9 MB | **6.583,2 MB** | **8** | **35 / 5.496 ms** |

**Değerlendirme**
- Bir sayfa açılışı ~935 MB sorgu belleği **ister**; bunun büyük kısmı Q03 (400 MB), Q09 (288 MB), Q07 (104 MB). Gerçekte kullanılan çok daha az (365d: Q03 49 · Q09 22 · Q07 26 MB) — `OPTIMIZE FOR UNKNOWN` ortalama yoğunluğa göre tahmin yaptığı için tahsis **büyük ve sabit**. Bu, TD15'in bilinçli bedeli (F6.1 §10.5).
- Sorgu belleği semaforu **5.220 MB**. Dört eşzamanlı sayfaya kadar bekleme yok; **sekizde** istek 6,6 GB'a çıkıyor, 8 tahsis kuyruğa giriyor ve sayfa süresi 1,4–1,6 sn'ye uzuyor. Yani bu makinede pratik tavan **~5 eşzamanlı Genel Bakış açılışı**; sonrasında süre CPU değil **bellek kuyruğu** yüzünden artıyor.
- N=1→2'de bekleme yokken bile süre ~1,9 katına çıkıyor. SQL Express 8 zamanlayıcı görüyor ve her plan DOP 1; bir sayfa 8 çağrı açıyor. Bunun CPU kuyruğu olduğu **varsayımdır**, zamanlayıcı kuyruğu (`runnable_tasks_count`) ölçülmedi.
- **TD18** olarak kaydedildi (öneriler, uygulanmadı): `MAX_GRANT_PERCENT` ipucu (prosedür gövdesi — sözleşme değişmez ama onay ister), sonuç önbelleği (veri statik; WebUI'da `IMemoryCache`), eşzamanlı çağrı sınırı. Hiçbiri F7'de yapılmadı.

### 12.6 Ölçülmeyenler

Tarayıcı tarafı çizim süresi (Chart.js) · soğuk sunucu (servis yeniden başlatılmadı, önbellek temizlenmedi) · ağ gecikmesi (hepsi yerel) · 8'den fazla eşzamanlı kullanıcı · Release derlemesi (ölçümler Debug).

## 13. F7.1 — Ön yüz: hareket sistemi öncesi/sonrası (tarayıcı) · 04.12.2026

**Yöntem.** Gerçek Chrome 158 (Playwright `channel=chrome`, başsız), 1440×900, sayfa başına 2 ısınma + **15 ölçüm**, her ölçüm **yeni
tarayıcı bağlamı** (HTTP önbelleği soğuk, sunucu sıcak), Development derlemesi, gerçek API + veritabanı, **şarjda** (BatteryStatus 2).
Betik: [`tools/browser-validation/f71_frontend_perf.py`](../tools/browser-validation/f71_frontend_perf.py) · ham: `perf/results/F71_frontend_*`.
"Önce" = F7 kodu (hareket sistemi yok, `anim_done` yok); "sonra" = F7.1. Metrikler **ayrı ayrı**:

| Metrik | Tanım |
|---|---|
| backend | `responseStart − requestStart`: sunucunun HTML'i üretip ilk baytı göndermesi (8 API çağrısı dahil). F7.1 bunu **değiştirmez** |
| FCP | İlk içerik boyaması |
| LCP | En büyük içerik boyaması (Chrome `opacity:0` öğeyi aday saymaz → giriş animasyonu LCP'yi geciktirir) |
| kullanılabilir | `load` olayı sonu (bütün kaynaklar + betikler; etkileşime hazır) |
| animasyon bitti | Açılıştaki bütün CSS/WAAPI animasyonları ve sayaçlar bitti (`ZN.motion.settled()`) — yalnız "sonra" |
| CLS · uzun görev | Yerleşim kayması (2 sn) · 50 ms üstü ana iş parçacığı görevleri |

### 13.1 Mutlak değerler (medyan ms; p95 parantezde)

| Sayfa | Koşu | backend | FCP | LCP | kullanılabilir | animasyon bitti | CLS | uzun görev (adet · ms) |
|---|---|---|---|---|---|---|---|---|
| Genel Bakış YTD | **önce** | 312,8 (357,5) | 412 (456) | 412 (456) | 499,5 (556,7) | — | **0,340** | 0 |
| | sonra · koşu 3 | 312,2 (389,1) | 416 (480) | 608 (672) | **453,1** (531,6) | 1.571,5 (1.635,5) | **0** | **0** |
| | sonra · koşu 4 | 354,8 (567,0) | 524 (704) | 716 (904) | 620,0 (751,0) | 1.682,9 (1.859,2) | 0 | 1 · 58 (p95 2 · 127) |
| Genel Bakış 30 gün | **önce** | 172,1 (227,1) | 272 (328) | 272 (328) | 348,3 (407,8) | — | **0,337** | 0 |
| | sonra · koşu 3 | 155,8 (195,3) | 260 (304) | 424 (496) | 300,7 (338,9) | 1.415,6 (1.459,4) | 0 | 0 (p95 1 · 53) |
| | sonra · koşu 4 | 199,3 (237,7) | 340 (396) | 488 (568) | 413,2 (486,8) | 1.500,9 (1.550,7) | 0 | 1 · 59 |
| Sipariş Yönetimi | **önce** | 2,8 (3,7) | 76 (84) | 76 (84) | 143,7 (162,0) | — | 0,003 | 0 |
| | sonra · koşu 3 | 3,6 (21,9) | 120 (180) | 120 (180) | 221,5 (339,0) | 595,2 (661,5) | 0 | 0 (p95 1 · 69) |
| | sonra · koşu 4 | 3,8 (4,9) | 128 (156) | 128 (156) | 194,6 (280,3) | 600,1 (642,8) | 0 | 0 (p95 1 · 51) |
| Satış Analitiği | **önce** | 2,9 (3,5) | 84 (88) | 84 (88) | 154,8 (157,3) | — | 0,029 | 0 |
| | sonra · koşu 3 | 3,6 (5,6) | 116 (200) | 116 (200) | 203,1 (292,8) | 732,5 (816,0) | 0 | 0 |
| | sonra · koşu 4 | 3,1 (3,5) | 88 (100) | 88 (100) | 133,6 (174,9) | 713,1 (717,3) | 0 | 0 |

Koşu 3 ve 4 **aynı kodla**, art arda. Koşu 4'te F7.1'in dokunmadığı **backend süresi** de %13–16 arttı (YTD p95 357 → 567 ms):
makine yükü (IDE, OneDrive eşitlemesi, Chrome) önceki ölçümle aynı değil. "Önce" kodu yeniden kurulamadı (F6.1–F7 commit'lenmemiş;
Git yazma yasak), bu yüzden önce/sonra **aynı anda dönüşümlü** koşturulamadı. Farkı makine gürültüsünden ayırmak için ön yüz payı
backend çıkarılarak da verilir:

### 13.2 Ön yüz payı (her ölçümde metrik − backend; medyan ms)

| Sayfa | FCP − backend (önce → koşu 3 / 4) | LCP − backend | kullanılabilir − backend | animasyon bitti − FCP |
|---|---|---|---|---|
| Genel Bakış YTD | 98 → 102 / 133 | 98 → **295 / 336** | 184 → 126 / 216 | 1.156 / 1.156 |
| Genel Bakış 30 gün | 98 → 105 / 130 | 98 → **282 / 310** | 176 → 133 / 203 | 1.156 / 1.158 |
| Sipariş Yönetimi | 73 → **116 / 124** | 73 → 116 / 124 | 141 → 218 / 190 | 483 / 480 |
| Satış Analitiği | 81 → 112 / 85 | 81 → 112 / 85 | 152 → 199 / 131 | 614 / 623 |

**Değerlendirme (dürüst):**
- ✅ **CLS 0,34 → 0** (dört sayfada da 0). Neden: 4 MB'lık ikon fontu yüklenince ikon adları (ör. "dashboard") metin genişliğinden
  1em kutuya küçülüyor, başlık 7 px kısalıyor, her şey yukarı kayıyordu (0,32) + tuval yeniden boyutlanması (0,019). Düzeltme: ikon
  kutusu 1em × 1em sabit, tuval sabit kaplı. Bu, F7'den kalan gerçek bir kullanıcı sorunuydu.
- ❌ **LCP Genel Bakış'ta ~+200 ms** (ön yüz payı 98 → 282–336). Bilinen ve kabul edilen bedel: bölümler `opacity:0`'dan girer, Chrome
  saydam öğeyi LCP saymaz. Hile yapılmadı (ör. 0,01 opaklıktan başlatmak). Azaltmak isteyen: giriş süresi/ötelemesi token'dan kısaltılır.
- ➖ **FCP Genel Bakış'ta** ön yüz payı +4 ms (koşu 3) / +35 ms (koşu 4, gürültülü). **Sipariş Yönetimi'nde iki koşuda da +43/+51 ms**;
  nedeni **ayrıştırılamadı**. Font ön yüklemesi Genel Bakış'ta dönüşümlü A/B ile dışlandı (ön yükleme ile 107, olmadan 112 ms; yükleme
  ön yüklemeyle 56 ms daha erken). Sipariş sayfası için aynı A/B ölçüm hatası verdi (yakalanan yanıtta FCP kaydı yok); açık iş.
- ➖ **Kullanılabilir:** koşu 3'te Genel Bakış'ta −46/−48 ms daha iyi, koşu 4'te +32/+65 ms kötü → gürültü içinde; karar verilemez.
- ✅ **Uzun görev:** F7.1'in ilk hâlinde Genel Bakış'ta **her açılışta 1 × ~70 ms** vardı; iki düzeltmeyle koşu 3'te **0**. Koşu 4'te
  (yüklü makine) yeniden 1 × 58–59 ms — grafik çizimi yük altında 50 ms sınırını aşabiliyor.
- **Animasyon bitişi:** Genel Bakış'ta FCP'den 1,16 sn sonra (sayaç 750 ms + sıralı giriş + sayaç gecikmesi), diğer sayfalarda 0,48–0,62 sn.
  İçerik bu sürede **okunabilir**: sayaçlar ilk karede sayıyor, metinler giriş başında görünür.

### 13.3 Ölçümün yakaladığı iki performans hatası (Long Animation Frames betik atfı)

Araç: [`tools/browser-validation/f71_long_frames.py`](../tools/browser-validation/f71_long_frames.py) (`long-animation-frame` gözlemcisi).

| Bulgu | Ölçülen | Düzeltme | Sonra |
|---|---|---|---|
| `app.js` → sayaç modülü, ilk boyamadan **önce** `getBoundingClientRect` ile ekran dışı kontrolü | 65 ms betik, **63 ms zorunlu stil+yerleşim** | Karar IntersectionObserver'ın **ilk bildiriminde** (yerleşimi tarayıcı zaten yaparken) | `app.js` uzun karede görünmüyor; uzun görev 70 → 59 ms |
| `chart-setup.js renderAll` ilk boyamayla aynı görevde | 31–62 ms, 13–43 ms zorunlu yerleşim, engelleme ~21 ms | Çizim `requestAnimationFrame → setTimeout` ile ilk boyamadan sonraki göreve | Engelleme süresi **0**; koşu 3'te uzun görev 0 |

Her iki kural .NET testleriyle korunuyor (`Counters_DoNotForceLayout_BeforeFirstPaint`, `PageScripts_RegisterAsModules…`).

### 13.4 Kare süresi (FPS) — ölçüldü

Gerçek Chrome **penceresi** (başlıklı), ekran **120 Hz**, rAF zaman damgaları, 3 koşu ([F71_frame_timing_headed.json](perf/results/F71_frame_timing_headed.json);
araç [`f71_frame_timing.py`](../tools/browser-validation/f71_frame_timing.py)):

| Etkileşim | Ortalama fps | Kare aralığı medyan / p95 / en kötü | 25 ms üstü kare |
|---|---|---|---|
| Açılış girişi (1,4 sn) — sıcak koşular | 116,9 · 120,6 | 8,3 / 8,5–8,6 / 9,2–50,1 ms | 0–1 |
| Açılış girişi — ilk (soğuk) koşu | 58,3 | 8,3 / 67,4 / **283** ms | 6 (sayfa ayrıştırma + grafik çizimi aynı pencerede) |
| Kenar çubuğu daralt (0,5 sn) | 85,0 · 91,1 · 100,7 | 8,4 / 16,8–25,1 / 24,8–58,3 ms | 0–3 |
| Mobil çekmece (0,5 sn) | 119,4 · 121,2 · 121,6 | 8,3 / 8,6 / 8,9–16,8 ms | 0 |

- Çekmece ve sıcak açılış ekranın yenileme hızında (yalnız `transform`/`opacity`).
- Kenar çubuğu **genişlik** canlandırır → her karede yerleşim; 120 Hz'in %16–29 altında kare üretiyor (60 Hz bütçesi 16,7 ms'yi p95'te
  çoğunlukla tutuyor). Bilinçli tercih: `transform` ile yapılsa içerik alanı animasyon boyunca yanlış genişlikte kalırdı. TD olarak kaydedildi.
- "60 FPS" iddiası yalnız bu tabloya dayanır; daha zayıf donanımda ölçülmedi (hafif mod `≤ 2` çekirdekte otomatik).

### 13.5 Ölçülmeyenler

Release derlemesi · başka tarayıcı/donanım · gerçek ağ gecikmesi · Sipariş Yönetimi FCP artışının nedeni (açık) · INP (etkileşim gecikmesi; tıklama
geri bildirimi tarayıcı testinde işlevsel olarak doğrulandı, süre olarak ölçülmedi).

## 14. F8 — Sipariş Yönetimi (Order Explorer): yeni prosedürler, CSV, tarayıcı · 04.12.2026

**Ortam:** `MEHMET\SQLEXPRESS` (2022 RTM, TD10), `ZoeNurAnalyticsDb` 2.000.000 sipariş, **şarjda** (BatteryStatus 2, her koşuda denetlendi).
Sunucu önbelleği temizlenmedi (`FREEPROCCACHE`/`DROPCLEANBUFFERS` yok; sıcak önbellek). Prosedürler `OPTION (RECOMPILE)` kullandığı için
**derleme süresi her ölçümün içinde** (gerçek kullanıcı maliyeti). Yeni indeks ve şema değişikliği **yok**.

### 14.1 Yöntem

- 41 senaryo (sayfa 26 · özet 7 · CSV 4 · detay 2 + boş aralık/boş filtre) × **1 ısınma + 7 ölçüm**; süre `SYSDATETIME` farkı, CPU ve
  mantıksal okuma oturumun kendi isteğinden (`sys.dm_exec_requests` farkı). Betik (veri değiştirmeden): scratchpad `20_f8_matrix.sql`; ham
  koşular [F8_sql_runs.csv](perf/results/F8_sql_runs.csv), özet [F8_sql_summary.csv](perf/results/F8_sql_summary.csv), planlar
  [F8_sql_plans.csv](perf/results/F8_sql_plans.csv) + `perf/plans/F8-*.sqlplan`.
- **Doğruluk:** her senaryonun sonuç özeti (sayfa: OrderId listesinin SHA-256'sı; özet: sayılar; CSV: satır + toplam) 7 koşuda **tek**,
  V1 (ilk sürüm) ve D114 öncesiyle **birebir**. Sıra denetimi: 4 kolon × 2 yön × 2 sayfa × (aramasız/isim araması) = 32 senaryoda bağımsız
  `ROW_NUMBER` referansıyla **0 uyuşmazlık** ([F8_order_check.txt](perf/results/F8_order_check.txt)); aynı karşılaştırma entegrasyon
  testinde de var (§14.5).

### 14.2 Sonuçlar (medyan ms · mantıksal okuma · V1 → son)

| Senaryo | Son (medyan / en kötü) | Okuma | V1 medyan | V1 okuma |
|---|---|---|---|---|
| İlk sayfa, 365 gün (Q02 P1 hedefi ≤ 50) | **10,1** / 12,1 | 3.683 | 193,0 | 31.903 |
| İlk sayfa, bu yıl (açılış ekranı) | 9,0 / 10,0 | 2.295 | 196,9 | 31.427 |
| İlk sayfa, tüm veri | 17,5 / 19,0 | 3.700 | 1.390,1 | 3.664 |
| Sayfa 1000, 365 gün (Q02 P1000 hedefi ≤ 100) | **15,5** / 17,0 | 4.744 | 361,0 | 31.903 |
| Son sayfa (13.438), 365 gün | 77,9 / 80,3 | 6.287 | 552,8 | 31.823 |
| Sayfa 19.999 × 100, tüm veri | 201,1 / 279,0 | 7.321 | 1.453,7 | 4.496 |
| İl / durum / il+durum+tutar | 11,5 / 11,5 / 12,0 | ~3.700 | 121,1 / 99,1 / 94,3 | ~30–38 bin |
| Müşteri adı "ayşe" (D109) | 92,6 / 169,0 | 9.687 | 163,8 | 35.261 |
| Eşleşmeyen isim | 81,9 / 137,9 | 4.756 | 149,7 | 30.390 |
| Müşteri no / sipariş no / no öneki | 17,5 / 17,0 / 12,5 | 7.152 / 2.764 / 3.994 | 93,2 / 17,5 / 91,1 | — |
| Tutar sıralaması (artan / azalan / sayfa 1000) | 101,7 / 104,4 / 212,3 | ~17.980 | 172,0 / 177,0 / 262,1 | ~43.560 |
| Müşteri adı sıralaması | 80,4 | 9.033 | 152,0 | 34.607 |
| **Sipariş no sıralaması (artan)** | **261,4** / 317,6 | 9.106 | 289,0 | 34.684 |
| Boş aralık (veri dışı) | 3,0 | 51 | 218,0 | 85.091 |
| Özet: 365 gün / tüm veri / il / isim | 99,5 / 308,8 / 79,5 / 167,6 | 16.979 / 45.216 / 17.001 / 19.033 | 151,6 / 237,8 / 130,6 / 211,4 | ~42–44 bin |
| CSV 10.000 satır (365 gün) | 196,4 / 275,9 | 186.757 | 590,6 | 93.385 |
| CSV il+durum (tutar sıralı) / isim araması | 313,9 / 341,1 | ~192–201 bin | 427,6 / — | 105.507 / — |
| CSV 195 satır (1 gün, il) | 15,0 / 15,8 | 5.541 | 131,5 | 45.357 |
| Detay (başlık + 3 kalem) / olmayan sipariş | < 1 / < 1 | 29 / 6 | < 1 | 29 |

**F6.2 hedefleri:** Order Explorer'ın hedeflenen iki ölçüsü (ilk sayfa ≤ 50, sayfa 1000 ≤ 100 ms) **tarih sıralamasında** karşılandı
(10,1 · 15,5 ms). Tarih dışı sıralamalar hedef tanımında yok; ölçüldü ve **açıkça yazıldı**: sipariş no sıralaması ilk sayfada 261 ms,
tutar sıralamasında sayfa 1000 212 ms (TD20). Özet prosedürü ilk sayfayla **paralel** çağrılır (D106); sayfa süresini özet belirler.

**F6.2 sorguları (Q01–Q04) etkilenmedi:** F8 eski prosedürleri değiştirmedi; 7 derleme sırası × 7 aralıkta regresyon koşusu
[F8_regression_F62_summary.csv](perf/results/F8_regression_F62_summary.csv) (365 gün en kötü sıra: Q01 28,0 · Q02 P1 2,0 · Q02 P1000 16,0 ·
Q03 207,1 · Q04 24,5 ms; her vakada tek sonuç). D112 ve D114 yalnız F8 prosedürlerine dokundu.

**Makine durumu notu:** D112 sonrası tam koşuda bütün sayfa/özet senaryoları **aynı okuma sayısıyla** ×1,1–1,4 yavaş çıktı (D112 yalnız
tutar sınırlarını etkiler; tutar filtresi olmayan senaryolar da aynı oranda yavaşladı) → plan değil makine durumu (CPU saat hızı). Tablo
son koşudur; V1 karşılaştırması aynı yönde ama mutlak değerler ±%30 oynayabilir.

### 14.3 Ölçümün yakaladığı plan sorunu: CSV (D114)

D112 için prosedürler yeniden kurulunca CSV'nin son birleşmesi (`@Page` tablo değişkeni ⋈ Orders/Customers/Cities/Payments) **RECOMPILE'sız**
olduğu için plan önbelleğe ilk çağrının satır sayısıyla girdi: önbellekteki plan **3.000 satır tahminli Sort + Hash Match** (entegrasyon
testinin 10.000 satırlık çağrısı), 195 satırlık CSV'yi 8 → **173 ms** yaptı. `OPTION (RECOMPILE)` doğru sayıyı verdi (195 satır 18 ms) ama
optimizer 10.000 satırda yine hash seçip büyük tabloları taradı (368 ms). Üst sınır 10.000 ve her birleşme birincil anahtar araması olduğu
için **`LOOP JOIN`** eklendi. Aynı oturumda, 7 koşu medyanı:

| CSV | Önbellekteki hash planı | RECOMPILE | RECOMPILE + LOOP JOIN |
|---|---|---|---|
| 10.000 satır | 323,2 | 368,0 | **161,1** |
| il + durum, tutar sıralı | 433,0 | 463,7 | **305,1** |
| isim araması | 421,8 | 471,1 | **259,1** |
| 195 satır | 172,7 | 18,1 | **15,5** |

Sonuç kümeleri dört varyantta birebir. Yetki öz-testi (`SelfTest=1`, geçici `WITHOUT LOGIN` kullanıcı, sonunda silindi) 7/7 OK.

### 14.4 HTTP ve tarayıcı (gerçek Chrome 158, Development, 1440 × 900)

| Ölçü | Değer |
|---|---|
| `/Orders` sunucu yanıtı (TTFB, 5 ölçüm medyanı) — WebUI → API (sayfa ∥ özet) → SQL | **111 ms** (107–136) |
| DOMContentLoaded / load (medyan) | 183 / 218 ms |
| CLS (en kötü) | **0** |
| Detay çekmecesi: tıklama → içerik hazır (5 farklı sipariş, ağ dahil) | medyan **110 ms** (96–133) |
| Durum seçimi → yeni liste çizildi (300 ms gecikme + gezinme + giriş animasyonu) | 1.519 ms |
| CSV: tıklama → indirme başladı (30 gün, 10.000 satır) | 147 ms |

Önceki ölçümler (curl, uygulamalar Development): liste 0,30 sn · detay parçası 0,077 sn · CSV 10.000 satır (1,54 MB) 0,19 sn.

### 14.5 Test kapsamı (performansla ilgili)

Entegrasyon testleri ([OrderExplorerIntegrationTests](../tests/ZoeNurAnalytics.Tests/Integration/OrderExplorerIntegrationTests.cs)):
4 kolon × 2 yön × 2 sayfa bağımsız `ROW_NUMBER` referansıyla birebir; tutar sınırlı filtre (D112 gerilemesi); isim araması + joker kaçışı;
özet = bağımsız toplamlar; son sayfa kalanı; veri dışı aralık boş; **D108 değişmezi** (2 M satırda 0 ters sıra); detay kalem toplamı =
ara toplam, toplam = ara toplam − indirim + kargo (R1); CSV'nin ilk 100 satırı = ekrandaki ilk sayfa ve 10.000 sınırı; il listesi = `dbo.Cities`.

### 14.6 Ölçülmeyenler

Eşzamanlı CSV yükü (hız sınırı istemci başına 10/dk; bellek tahsisi yok — LOOP planında grant 0) · Release derlemesi · soğuk önbellek ·
Sipariş sayfasının F7.1'deki FCP sorusu (TD19 b) için dönüşümlü A/B tekrarlanmadı; bu fazda TTFB/DCL/load ve CLS ölçüldü.

## 15. F9-A/F9-B — Sales Intelligence: prosedürler, dönem karşılaştırması ve ekran doğrulaması · 07.12.2026

### 15.1 Yöntem

Şarjda (BatteryStatus 2), `MEHMET\SQLEXPRESS`, ADO.NET `SqlCommand` (StoredProcedure, `date` parametreleri), **1 ısınma + 7 koşu**, medyan; mantıksal okuma `STATISTICS IO`'dan; bellek tahsisi `sys.dm_exec_query_stats` (`last_grant_kb`, `last_used_grant_kb`, `last_spills`). Önbellek temizlenmedi. Her senaryoda 7 koşunun sonuç hash'i tek (kararlı). Ham veri: [F9_sql_runs.csv](perf/results/F9_sql_runs.csv) · özet [F9_sql_summary.csv](perf/results/F9_sql_summary.csv). Aralıklar: 365d = 2025 · YTD = 01.01–30.11.2026 · ALL = 01.12.2023–30.11.2026.

### 15.2 Sonuçlar (medyan ms · en kötü ms · mantıksal okuma · satır)

| Prosedür | 365d | YTD | ALL | Hedef (F7 mantığı) |
|---|---|---|---|---|
| `usp_GetTopCustomers` (yeni) | 48,7 · 51,0 · 4.365 · 20 | 46,0 · 48,1 · 2.135 · 20 | 99,7 · 100,7 · 4.365 · 20 | 500 ms ✅ |
| `usp_GetCategoryMonthlySales` (yeni) | 179,7 · 213,7 · 6.269 · 60 | 168,9 · 172,0 · 4.896 · 55 | 436,7 · 443,4 · 6.269 · 180 | 500 ms ✅ (ALL hedef dışı, TD17) |
| `usp_GetDashboardKpis` (mevcut) | 30,0 · 37,2 · 4.251 | 27,8 · 28,6 · 2.023 | 84,7 · 86,4 · 4.251 | — |
| `usp_GetRepeatCustomerRate` (mevcut) | 23,4 · 24,8 · 3.271 | 21,3 · 23,4 · 1.557 | 52,5 · 54,9 · 3.271 | — |
| `usp_GetDataCoverage` (mevcut) | 10,1 · 10,9 · 2.611 | — | — | — |

**Bellek tahsisi (365d, istenen / kullanılan):** kategori aylık **275 / 28 MB** (en çok kullanılan 85 MB), ilk 20 müşteri **95 / 10 MB** (en çok 21 MB); spill 0, DOP 1. `OPTIMIZE FOR UNKNOWN` tahsisi ortalama yoğunluğa göre sabitliyor — TD18'in kalıbı (Q09 288 MB ile aynı sınıf). İpucu (`MAX_GRANT_PERCENT`) **eklenmedi**: prosedür gövdesi değişikliği onay ister; TD18'e not düşüldü.

### 15.3 Dönem karşılaştırması (S6)

Yeni SQL yok. Bir istek 5 SP çağırır (iki dönem × KPI + tekrar oranı, bir kez veri kapsamı), Business'ta **paralel**. 365d + 365d için SQL düzeyinde sıralı toplam ≈ 10 + 2 × 30 + 2 × 23 ≈ **116 ms**, istenen tahsis ≈ 2 × 29 + 2 × 15 + 5 ≈ **93 MB** (karşılaştırma dönemi 2025 değerleriyle tahmin; 2024 ayrıca ölçülmedi). Paralel duvar süresi ve HTTP süresi **ölçülmedi**.

### 15.4 Mevcut performansın korunması

Katalog önce/sonra (SHA-256): mevcut 13 prosedür + `ufn_FilterOrders` tanımı ve 13 izin aynı; satır sayıları (2.000.000 sipariş · 3.614.558 kalem · 100.000 müşteri) ve 4 ana tablodaki indeks sayısı (11) aynı — fark yalnız 2 yeni tanım + 2 izin. Mevcut prosedürlerin planı değişmedi; yukarıdaki mevcut SP süreleri yalnız S6'nın maliyetini göstermek için ölçüldü.

### 15.5 Ölçülmeyenler

HTTP/uçtan uca süre · eşzamanlı yük (F9-B ekranı açılış başına isteği büyütür; TD18) · soğuk önbellek · Release derlemesi.

### 15.6 F10-B2.1 ekran ve D11 kanıtı

Gerçek Chrome doğrulaması 5 çözünürlükte Sales Intelligence için S1–S6 bölümlerinin `Ready` durumunu, iki Chart.js grafiğini, filtreleri ve D4 pasif öğelerini doğruladı; yatay taşma, CSP ihlali, konsol/JS hatası ve dış ağ isteği 0'dır. Ham rapor ve ekran görüntüleri [`docs/ui/f10-b2/`](ui/f10-b2/) altındadır. Bu çalışma eşzamanlı yük veya uçtan uca performans testi değildir.

D11 `usp_GetTopProductsByUnits` için 2025 aralığında 1 ısınma + 7 ölçüm yapıldı: minimum 100,841 ms, medyan 101,869 ms, maksimum 106,824 ms. Ham koşular [`F10B2_d11_sql_runs.csv`](perf/results/F10B2_d11_sql_runs.csv), özet [`F10B2_d11_sql_summary.txt`](perf/results/F10B2_d11_sql_summary.txt) dosyasındadır.
