# Performans

> F3 (01.12.2026): **aşama A (başlangıç) ölçüldü.** B–E aşamaları F4'tedir. §5 kapasite değerleri veri boyutu ölçümüdür, benchmark değildir.

Ölçüm script'i: [database/03_baseline_measure.sql](../database/03_baseline_measure.sql) · Sorgular: [database/queries/baseline/](../database/queries/baseline/) · Ham sonuçlar: [perf/results/](perf/results/) · Planlar: [perf/plans/](perf/plans/)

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

| | Ek indeks yok | Ek indeks var |
|---|---|---|
| Özgün sorgu | **A** (F3 ✅) | C1 (F4) |
| Optimize sorgu | B (F4) | C2 (F4) |

Ardından **D** stored procedure ve **E** columnstore (R9). SP'ye taşımak tek başına optimizasyon değildir; fark küçükse olduğu gibi raporlanır. F4'teki her optimize sorgu, §6.3'teki referans sonuçları **birebir** üretmek zorundadır.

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
8. Uygulama seviyesi ölçüm F5b'dedir.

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

## 7. Darboğazlar ve F4 adayları

| Vaka | Darboğaz (A) | F4 adayı — sorgu (B) | F4 adayı — indeks (C) |
|---|---|---|---|
| Q01 | Kalemlerle JOIN'den sonra 3 ayrı `COUNT(DISTINCT)` → akış Table Spool ile 4 kez yeniden okunuyor (Worktable 3,6M sayfa) | Kalemleri önce sipariş başına topla, sonra sipariş düzeyinde tek geçiş (`COUNT(*)`, koşullu toplam) | `Orders(OrderDate)` INCLUDE `(Status, CustomerId)` |
| Q02 | Tarih/il/durum için indeks yok → 2M satır tarama + sıralama; derin sayfada 50.000 satır için müşteri/ödeme araması | Önce yalnız sayfanın `OrderId`'lerini bul (keyset/"deferred join"), JOIN'i 50 satıra uygula | `Orders(ShipCityId, Status, OrderDate DESC, OrderId DESC)` INCLUDE `(OrderNo, CustomerId, TotalAmount)` |
| Q03 | `COUNT(DISTINCT OrderId)` + SUM'lar → Table Spool (Worktable 3,2M sayfa) | Önce (sipariş, kategori) düzeyinde topla, sonra kategoriye | `OrderDetails(ProductId)` INCLUDE `(Quantity, LineTotal)` veya columnstore (E) |
| Q04 | Orders iki kez taranıyor (biri `COUNT DISTINCT`, biri `HAVING`) | Tek geçiş: müşteri başına sayım + koşullu sayım | `Orders(Status, OrderDate)` INCLUDE `(CustomerId)` |

Ortak: Express'te paralellik olmadığından, okuma sayısını düşüren her değişiklik doğrudan süreye yansır.
