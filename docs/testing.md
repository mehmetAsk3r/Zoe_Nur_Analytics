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

## Manuel doğrulama kaydı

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
