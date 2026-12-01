# Performans

> ⚠️ **Henüz performans ölçümü yapılmadı.** Veri F2'de üretildi; sorgu ölçümleri F3'te başlar. §6 tablosu boştur. §5'teki değerler **veri boyutu ölçümüdür, benchmark değildir.**

## 1. Ölçülecek sorgular

| # | Sorgu | Sabit parametreler |
|---|---|---|
| Q1 | Dashboard KPI'ları | 01.01.2025–31.12.2025 |
| Q2 | Order Explorer filtreli sayfa | İstanbul (34) + Teslim Edildi + aynı aralık · `OrderDate DESC` · sayfa boyutu 50 · **sayfa 1 ve sayfa 1.000** |
| Q3 | Ciroya göre ilk 10 kategori | aynı aralık |
| Q4 | Tekrar alışveriş oranı (`HAVING`) | aynı aralık |

## 2. Aşamalar (birbirinden bağımsız)

| Aşama | Değişen | Sabit |
|---|---|---|
| **A** Başlangıç | Yalnız PK/UNIQUE indeksleri (SQL Server FK için indeks açmaz) | — |
| **B** Optimize sorgu | SARGable tarih koşulu, gereksiz kolon yok, kalemler JOIN'den önce toplanır | A indeksleri |
| **C** Ek indeksler | 4–5 nonclustered indeks | B sorguları |
| **D** Stored Procedure | Aynı sorgu SP içinde; parametre sniffing kontrolü | C |
| **E** Columnstore (R9) | Orders/OrderDetails nonclustered columnstore | D |

SP'ye taşımak tek başına optimizasyon değildir; D'de fark küçükse olduğu gibi raporlanır.

## 3. Metrikler

Execution Time · CPU Time (`STATISTICS TIME`) · Logical/Physical Reads (`STATISTICS IO`) · Actual Execution Plan (`plans/Qn-<aşama>.sqlplan`) · dönen satır · DB boyutu (`sp_spaceused`, indeks başına `sys.dm_db_partition_stats`) · uygulama yanıt süresi (API `Stopwatch` logu + 10 çağrı medyan/p95).

## 4. Protokol

1. Her aşama öncesi `UPDATE STATISTICS … WITH FULLSCAN`.
2. **Sıcak:** 1 ısınma çalıştırması atılır, sonraki 3'ün ortalaması.
3. **Soğuk:** `CHECKPOINT; DBCC DROPCLEANBUFFERS;` sonrası 1 çalıştırma (fiziksel okuma için).
4. Plan önbelleği aşama başında temizlenir. ⚠️ `DROPCLEANBUFFERS`/`FREEPROCCACHE` sunucu genelidir — **yalnız yerel geliştirme sunucusunda**.
5. Ortam kaydı: `@@VERSION`, MAXDOP, CPU, RAM, güç planı.
6. Uygulama seviyesi A–C ölçümü F5b'de `04_indexes_drop.sql` / `04_indexes.sql` ile yapılır. Ölçümde `IMemoryCache` **kapalı**.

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

**SQL Server Express kullanım oranı:** veri dosyası 712 MB / 10.240 MB = **%6,95**. Log dosyası bu sınıra dahil değildir. Üretim öncesi her iki dosya 8 MB idi.

Ortam: SQL Server 2022 Express **16.0.1000.6 (RTM)**, 64 MB otomatik büyüme.

### 5.2 Önceki tahmin (karşılaştırma için)

| Bileşen | Tahmin |
|---|---|
| Orders (~215 B/satır; D20 sipariş anı adresi dahil) | ~430 MB |
| OrderDetails (~40 B/satır) | ~140 MB |
| Payments (~40 B/satır) | ~80 MB |
| Customers (~240 B/satır) | ~25 MB |
| Veri toplamı | **~675 MB** |
| PK/UNIQUE dışı nonclustered indeksler (F4) | ~250–300 MB |
| Columnstore (F4, E) | ~30–60 MB |
| Veri dosyası | **~1,0–1,1 GB** (Express 10 GB sınırının ~%11'i) |
| Log (üretim sırasında) | Geçici 1–3 GB; SIMPLE recovery (D30) + batch |

Sıcak çalışma kümesi (~750 MB) Express tamponuna (~1,4 GB) hâlâ sığar → sıcak ölçümde fiziksel okuma 0 beklenir; bu yüzden soğuk ölçüm ayrıca yapılır (TD5). Adres kolonu satırı genişlettiği için Orders taramaları D20 öncesi tahmine göre ~2 kat sayfa okur; F4'te kapsayan (covering) indeksler bu etkiyi azaltır.

A aşamasının mevcut indeksleri: [database-schema.md](database-schema.md) §6.

**Tahmin ↔ gerçek:** Veri toplamı tahmini ~675 MB, gerçek 668,5 MB (UNIQUE indeksler dahil). Orders satırı tahminden küçük çıktı (174 B / ~215 B; adres ortalaması kısa), kalem ~3,6M olduğu için OrderDetails tahmine yakın. Sıcak çalışma kümesi (~670 MB) Express tamponuna (~1,4 GB) sığar → F3'te soğuk ölçüm protokolü zorunlu.

## 6. Sonuçlar

| Sorgu | Aşama | Süre (ms) | CPU (ms) | Logical | Physical | Satır | Plan |
|---|---|---|---|---|---|---|---|
| — | — | ölçülmedi | | | | | |

## 7. İndeks – sorgu eşleşmesi

F4'te doldurulacak.
