# Test

## Çalıştırma

```powershell
dotnet test ZoeNurAnalytics.sln
dotnet test ZoeNurAnalytics.sln --filter "FullyQualifiedName~SystemApiClientTests"   # tek sınıf
```

Testler veritabanına ve ağa çıkmaz (F5'e kadar). `HttpClient` testleri `HttpMessageHandler` stub'ı kullanır.

## Test türleri

| Tür | Kapsam | Başladığı faz |
|---|---|---|
| Birim | Fabrika, DI kayıtları, API istemcisi, controller, filtre doğrulama, beyaz liste, CSV kaçışı | F0.2 |
| Mimari | Katman referansları (csproj `ProjectReference`) | F0.3 |
| Entegrasyon | Repository sonuçları gerçek DB'ye karşı; `07_consistency_checks.sql` ile karşılaştırma (yalnız yerel) | F5 |
| SQL tutarlılık | Σ kalem = `Subtotal`, durum–tarih kuralları, hacimler | F2 |
| Manuel | Faz kapanışında senaryo tablosu | Her faz |

## Mevcut testler (F0.4: 24 / 24 geçti)

| Dosya | Test | Doğruladığı |
|---|---|---|
| `DataAccess/DataAccessServiceRegistrationTests.cs` | 5 | Fabrika singleton · her çağrıda yeni, kapalı `SqlConnection` · bağlantı cümlesi eksikse açılışta hata (null/boş/boşluk) |
| `Api/SystemControllerTests.cs` | 1 | Ping 200, `status=ok`, servis adı, sabit `TimeProvider` saati |
| `WebUI/SystemApiClientTests.cs` | 9 | Başarı + doğru yol · API kapalı · HttpClient zaman aşımı · çağıran iptali yukarı iletilir · HTTP 500 · bozuk JSON · `null` · `status=down` · HTML yanıt |
| `WebUI/WebUiServiceRegistrationTests.cs` | 4 | `BaseAddress`/`Timeout` yapılandırmadan · geçersiz `Api` ayarı → `OptionsValidationException` (3 durum) |
| `Architecture/LayerDependencyTests.cs` | 5 | Beş projenin referansları izin verilen listeyle birebir |

## SQL testleri

| Script | Kapsam | Son sonuç |
|---|---|---|
| [`database/tests/01_schema_integrity_tests.sql`](../database/tests/01_schema_integrity_tests.sql) | 3 hesaplanan kolon/varsayılan testi + 3 geçerli senaryo + 51 kısıt ihlali (CHECK 547, FK 547, PK/UNIQUE 2627, FK silme koruması). Tek transaction + ROLLBACK; IDENTITY sayacı sıfırlanır | F1 (ana DB): 57/57 · **F2 (test DB): 57/57**, kalan satır 0 |
| `database/01_schema.sql` (doğrulama bölümü) | Kolon/tip/null/hesaplanan/kısıt adı birebir; güvenilmeyen kısıt yok; beklenmeyen indeks yok | Her iki DB: 8 tablo / 58 kolon / 58 kısıt |
| [`database/07_consistency_checks.sql`](../database/07_consistency_checks.sql) | 19 HATA kuralı (ilişkisel, finansal, tarih, hacim) + 6 BİLGİ. Salt okunur | **F2 ana DB: 19/19** (20 sn) · pilot: 18/18 |
| [`database/tests/02_seed_integrity_tests.sql`](../database/tests/02_seed_integrity_tests.sql) | 22 dağılım aralığı testi; `Fingerprint=1` ile tablo başına SHA-256 parmak izi. Salt okunur | **F2 ana DB: 22/22** (10 sn) · pilot: 22/22 |

| [`database/03_baseline_measure.sql`](../database/03_baseline_measure.sql) `Mode=VERIFY` | Q01–Q04 sonuçları bağımsız sorgularla (farklı hesap yolu: `Subtotal`, `IN` alt sorgusu, pencere fonksiyonu, `ROW_NUMBER`) karşılaştırılır; Q02 sayfa 1.000'in dolu olduğu, Σ kategori cirosu = Q01 cirosu sınanır; referans değerler yazılır | **F3: 17/17** ([F3_A_verify.txt](perf/results/F3_A_verify.txt)) |

| [`database/06_after_measure.sql`](../database/06_after_measure.sql) `Mode=VERIFY` | Aday küme (BASELINE / OPTIMIZED / PROC) sonuçları (1) F3 referans değerleri/SHA-256 ve (2) aynı anda çalıştırılan özgün sorgu çıktısıyla iki yönlü `EXCEPT`; Q02 ve Q03'te **satır sırası** da karşılaştırılır | **F4: her aşamada 9/9** (B, C1, C2, C1cand, C2cand, E, F, D) |
| `database/08_app_login.sql` `SelfTest=1` | Geçici `WITHOUT LOGIN` kullanıcıyla: SP EXECUTE izinli; tabloya SELECT, UPDATE, DELETE, DDL reddedilir; beyaz liste dışı PageSize → 50706. Kullanıcı sonunda silinir | **F4: 6/6** |
| SP girdi doğrulaması (ad hoc, çıktı [F4_sp_validation.txt](perf/results/F4_sp_validation.txt)) | Ters tarih, NULL tarih, > 1.100 gün, NULL il, durum 9, PageSize 999, PageNumber 0, il parametresine metin (SQL injection denemesi → 8114), son sayfadan sonrası (boş, hata yok) | **F4: 9/9**, Orders hâlâ 2.000.000 |

F4'te optimize edilen her sorgu ve SP, [performance.md](performance.md) §6.3 referans değerleriyle **birebir** eşittir.

Hangi veritabanında koşar: şema testleri **yalnız boş** şemada → `ZoeNurAnalyticsTestDb`; tutarlılık ve dağılım testleri her ikisinde. Komutlar: [database-schema.md](database-schema.md) §7 ve [README](../README.md#veritabanı).

## Tekrar üretilebilirlik testi (F2)

Test veritabanında, pilot parametreleriyle. Ayrıntı: [data-generation.md](data-generation.md) §5.

| Deney | Yöntem | Sonuç |
|---|---|---|
| A ×2 | Dış transaction içinde üret → parmak izi → ROLLBACK | İki koşu aynı |
| B | Kalıcı üretim | A ile 7/7 tablo aynı |
| A ↔ B tam döküm | Tüm satırlar PK sırasıyla dosyaya; SHA-256 + satır satır karşılaştırma | 348.589 satır, fark 0 |
| D | 2 partiden sonra dur → farklı `BatchSize` ile devam | A ile aynı |
| C (negatif kontrol) | Farklı tohum | İş verisi farklı |
| İdempotens | B'den sonra aynı parametrelerle tekrar | Değişiklik yok |
| Koruma | Dolu DB'de farklı tohum | 50111 ile durdu |

## Manuel doğrulama kaydı

### F2 (01.12.2026)

| Senaryo | Beklenen | Sonuç |
|---|---|---|
| `01_schema.sql` ana DB'de (parametreli) | "değişiklik yapılmadı" | ✅ |
| `DatabaseName=master` | Reddedilir (50000) | ✅ |
| Test DB oluşturma | DB + 8 tablo | ✅ |
| Ana DB tam üretim | 2M sipariş, Completed | ✅ 100 sn |
| Diğer 15 veritabanı | Şema değişikliği yok | ✅ |

### F1 (01.12.2026)

| Senaryo | Beklenen | Sonuç |
|---|---|---|
| `01_schema.sql` ilk çalıştırma | DB + 8 tablo, COMMIT | ✅ |
| 2. çalıştırma | "değişiklik yapılmadı" | ✅ |
| Tabloya fazladan kolon (dış transaction) | Durur, farkı listeler (50004) | ✅ şema korundu |
| Eksik tablo (dış transaction) | Durur, kısmi şema (50003) | ✅ şema korundu |
| Oluşturma yolu (dış transaction, sonra ROLLBACK) | CREATE modu doğrular | ✅ |
| Dış transaction varken doğrulama | Dış transaction COMMIT edilmez | ✅ (`@OwnTransaction`) |
| Diğer 15 veritabanı | Şema değişikliği yok | ✅ (önce/sonra `MAX(modify_date)`) |

### F0.3 (01.12.2026)

| Senaryo | Beklenen | Sonuç |
|---|---|---|
| `GET https://localhost:7110/api/system/ping` | 200 + JSON | ✅ |
| `http://localhost:5110/...` | 307 → HTTPS | ✅ |
| Swagger (Development) | 200, ping ucu listede | ✅ |
| Swagger (Production) | 404 | ✅ |
| Dinleme adresleri | yalnız `127.0.0.1`, `::1` | ✅ |
| `Host: evil.example` | 400 | ✅ |
| WebUI, API açık | 200 · `Connected` | ✅ |
| WebUI, API kapalı | 200 · `Unavailable` · hata sayfası yok | ✅ |
