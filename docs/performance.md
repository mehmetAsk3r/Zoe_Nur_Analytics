# Performans

> F3 (01.12.2026): aşama A ölçüldü. **F4 (02.12.2026): B, C1, C2, D, E ve nihai yapılandırma (F) ölçüldü; beş hedefin beşi karşılandı** (§6.4). §5 kapasite değerleri veri boyutu ölçümüdür, benchmark değildir.
> **F5 (02.12.2026): C# veri erişim (Dapper) süresi ayrı metrik olarak ölçüldü** (§8) ve **parameter sniffing riski** bulundu (§8.3, TD15).
> **F5b (03.12.2026): HTTP yanıt süresi ayrı metrik olarak ölçüldü** (§9).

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
- Sistem salt okunurdur; columnstore'un yazma maliyeti (delta store, yeniden sıkıştırma) bu proje için risk değildir. Veri yeniden üretilirse indeksler 04 ile yeniden kurulur.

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
