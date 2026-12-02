# Yol Haritası

**Kural:** Bir faz, kabul kriterleri kanıtla karşılanmadan kapanmaz; sonraki faza kullanıcı onayıyla geçilir ([AGENTS.md](../AGENTS.md) §9).
Durum: ✅ Tamamlandı · 🟡 Devam ediyor · ⬜ Başlamadı

**Aktif faz: — (F4 kapandı 02.12.2026). Sıradaki: F5, kullanıcı onayı bekleniyor (ayrıca `salespulse_app` login onayı — D52).**

## F0 — Altyapı

| Alt faz | Görevler | Kanıt | Durum |
|---|---|---|---|
| F0.1 | SDK doğrulama · yedek · `git init` + `.gitignore` · 6 proje · referanslar · build | Yedek `…\source\repos\_yedekler\Zoe_Nur_Analytics_F0-oncesi_2026-12-01.zip` (92/92 dosya, SHA256 `CD60F778…682E31`) · build 0/0 | ✅ |
| F0.2 | `global.json` · `.gitattributes` · paketler · `Directory.Build.props` · bağlantı fabrikası · DI · User Secrets | build 0/0 · 5/5 test · güvenlik taraması temiz · API açılışı (DB bağlantısı yok) | ✅ |
| F0.3 | `SystemController` + ping · sabit portlar, yalnız localhost · Typed HttpClient · API durum kartı · `.git/info/exclude` | build 0/0 · 24/24 test · ping 200 · Swagger Dev 200 / Prod 404 · yabancı Host 400 · API kapalıyken WebUI 200 + `Unavailable` | ✅ |
| F0.4 | 9 doküman · son doğrulama · commit hazırlığı | build 0/0 · 24/24 test · güvenlik taraması temiz · sır taraması temiz · eski dosyalar git dışı · `git add --dry-run` 117 dosya, sorunlu yok · doküman bağlantıları 0 kırık · portlar/sürümler kodla aynı | ✅ |

## F1–F10

| Faz | Amaç | Görevler | Bağımlılık | Kabul kriterleri | Beklenen çıktı | Durum |
|---|---|---|---|---|---|---|
| **F1** Şema | İlişkisel model | `database/01_schema.sql`: 7 tablo + `SeedRuns`; PK/FK; CHECK kısıtları (durum–tarih kuralları); hesaplanan `TotalAmount`/`LineTotal`; D4, D8, D18–D30. **Yalnız PK/UNIQUE indeksleri** | F0, R4/R5 teyidi | Script iki kez hatasız çalışır · FK'ler doğru · diyagram | Şema scripti + ilişki diyagramı · README "Tablo ilişkileri" | ✅ **Kanıt:** DB oluşturuldu (Turkish_100_CI_AS, SIMPLE) · 8 tablo / 58 kolon / 58 kısıt, script içi doğrulama · 2. çalıştırma "değişiklik yok" · fazladan kolon ve eksik tablo senaryolarında durdu, şema korundu · oluşturma yolu dış transaction'da yeniden sınandı · 57/57 kısıt testi, ROLLBACK sonrası 0 satır · diğer 15 veritabanında şema değişikliği yok · build 0/0 · 24/24 test · [database-schema.md](database-schema.md) |
| **F2** Veri | Gerçekçi, tekrar üretilebilir 2M+ veri | `02_seed.sql` (deterministik rastgelelik, tohum + anchor; geçici tablolarda `COLLATE DATABASE_DEFAULT`) · `07_consistency_checks.sql` ([database-schema.md](database-schema.md) §5'teki 7 kural) · `SeedRuns` kaydı | F1, R8 | Orders ≥ 2M · Σ kalem = `Subtotal` · dağılımlar gerçekçi · aynı tohum → aynı veri | Dolu DB · README "Veri üretim yöntemi" · boyut ölçümü | ✅ **Kanıt:** ana DB 2.000.000 sipariş / 3.614.558 kalem / 2.000.000 ödeme / 100.000 müşteri / 5.000 ürün (100 sn) · `07` 19/19 · dağılım 22/22 · test DB'de şema 57/57 + pilot (90.000) 18/18 + 22/22 · tekrar üretilebilirlik: parmak izi 7/7 + sıralı döküm 348.589 satır fark 0 + kesintiden devam aynı + farklı tohum farklı · veri dosyası 712 MB (%6,95) · diğer 15 DB değişmedi · build 0/0 · 24/24 · [data-generation.md](data-generation.md) |
| **F3** İlk ölçüm | "Öncesi" kanıtı (A) | Q01–Q04 (`database/queries/baseline/`) · `03_baseline_measure.sql` (VERIFY/MEASURE/PLAN) · [performance.md](performance.md) protokolü | F2 | Sıcak önbellek ölçümü (soğuk kapsam dışı, D43), planlar kayıtlı, sonuçlar bağımsız doğrulanmış | A sütunu + `.sqlplan` dosyaları + referans sonuçlar | ✅ **Kanıt:** FULLSCAN istatistik · 17/17 sonuç doğrulaması · 5 vaka × 7 ölçüm (ham CSV) · 5 gerçek plan · Q02 sayfa 1.000 dolu (134.185 kayıt) · Q01 2.246 ms / Q03 2.185 ms / Q04 402 ms / Q02 145–275 ms (medyan) · build 0/0 · 24/24 |
| **F4** Optimizasyon | B–E aşamaları | Sorgu yeniden yazımı · `04_indexes.sql` (+ drop) · `05_procedures.sql` (≥3 SP) · columnstore (R9) · `08_app_login.sql` | F3 | ≥3 indeks, ≥3 SP · her indeksin hizmet ettiği sorgu yazılı | B–E tabloları · README "Performans bulguları" | ✅ **Kanıt:** 4 optimize sorgu (`queries/optimized/`) · nihai 3 indeks (1 rowstore + 2 columnstore, 96,9 MB) + 3 reddedilen aday gerekçeli · 4 SP · A/B/C1/C2/D/E/F + 2 aday koşusu, her biri VERIFY 9/9 (F3 referansı + özgün sorguyla birebir) · F: Q01 34 ms, Q02 1,3/18 ms, Q03 235 ms, Q04 25 ms (5/5 hedef) · SP doğrulama 9/9 · rol öz-testi 6/6 (login onay bekliyor) · 07 19/19 · dağılım 22/22 · F3 artefaktları değişmedi · diğer 15 DB + test DB değişmedi · build 0/0 · 24/24 |
| **F5** DataAccess + Business | Veri ve iş katmanı | `AnalyticsFilter`, `PagedResult<T>`, DTO'lar · 3 repository · `ToSqlOrderBy` · doğrulama · CSV üretici · R1 teyidi | F4 | Birim + entegrasyon testleri yeşil · C#'ta ham satır toplama yok | Test edilmiş servisler | ⬜ |
| **F5b** API | Uç noktalar | Dashboard/Orders/SalesIntelligence controller'ları · CSV ucunda rate limit · uygulama seviyesi ölçüm | F5 | Her uç Swagger'dan canlı DB ile doğrulandı | Swagger + ölçüm | ⬜ |
| **F6** UI kabuğu | Tasarım sistemi | Tailwind v3.4 Standalone CLI · `_Layout`, `_Sidebar`, `_TopNav` · ViewComponent'ler · mobil çekmece · Bootstrap temizliği · R2 teyidi · TD7 | F5b | Menü çalışıyor · pasif öğeler işaretli · üretilmiş CSS'te safelist kontrolü | Gezilebilir kabuk | ⬜ |
| **F7** Dashboard | Case §04 | 4 KPI + 5 grafik (Chart.js) · tarih filtresi · R3 | F6 | D1–D13 kanıtlı | Ekran | ⬜ |
| **F8** Order Explorer | Case §05 | Tablo, arama, filtreler, sıralama, sayfalama, çekmece, CSV · R11 | F6 | O1–O7 kanıtlı · CSV limiti/kaçışı test edildi | Ekran | ⬜ |
| **F9** Sales Intelligence | Case §06 | 6 rapor + dönem karşılaştırma · R10 | F6 | S1–S6 kanıtlı · HAVING kullanıldı | Ekran | ⬜ |
| **F10** Teslim | Case §08 | README tamamlanır · ekran görüntüleri · GitHub (kullanıcı) | Hepsi | [case-compliance.md](case-compliance.md) 62/62 ✅ | Teslim edilen repo | ⬜ |
