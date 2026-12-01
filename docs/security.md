# Güvenlik Standartları

Bu standartlar bağlayıcıdır ([AGENTS.md](../AGENTS.md) §7). Durum yalnız kanıtla güncellenir.
Durum: ✅ Uygulandı ve doğrulandı · 🟡 Kısmen · ⬜ İlgili faz gelmedi

| # | Standart | Uygulama | Doğrulama | Durum |
|---|---|---|---|---|
| S1 | Parametrik SQL | DataAccess'te tüm değerler `@param`; string için `DbString` | Kod incelemesi: SQL'de değer birleştirme yok | ⬜ F5 |
| S2 | Beyaz listeli sıralama ve sayfa boyutu | `ToSqlOrderBy`; 25/50/100 | Birim testi | ⬜ F5 |
| S3 | En düşük DB yetkisi | `08_app_login.sql`: `db_datareader` + SP'lerde `EXECUTE` | INSERT denemesi reddedilir | ⬜ F4 |
| S4 | User Secrets | `ConnectionStrings:ZoeNurAnalyticsDb` API User Secrets'te (`UserSecretsId` yalnız klasör kimliği, sır değil) | F0.2–F0.4 kaynak taraması: şifre/bağlantı cümlesi yok | ✅ |
| S5 | CSV injection koruması | `=`, `+`, `-`, `@`, TAB, CR ile başlayan hücreye `'` öneki; en fazla 10.000 satır | Birim testi | ⬜ F8 |
| S6 | XSS | Razor kodlaması; grafik verisi `JsonSerializer`; `@Html.Raw` yok | Kod taraması | 🟡 (şu an `@Html.Raw` yok) |
| S7 | CancellationToken | Controller → istemci/repository zincirinde | WebUI ping: iptal testi ✅ · DataAccess ⬜ | 🟡 |
| S8 | Zaman aşımı | HttpClient `Api:TimeoutSeconds` (10 sn); SQL `CommandTimeout` (30/60 sn) | HttpClient zaman aşımı testi ✅ · SQL ⬜ | 🟡 |
| S9 | Güvenli hata yönetimi | API: `AddProblemDetails` + Production'da `UseExceptionHandler`; WebUI: `/Home/Error`; ağ hataları kullanıcıya kontrollü mesaj | API kapalıyken WebUI 200 + uyarı (F0.3) | 🟡 (DB hataları F5) |
| S10 | Yalnız yerel API | Kestrel yalnız `localhost` (`127.0.0.1`, `::1`); `AllowedHosts: localhost`; CORS yok; Swagger yalnız Development; CSV ucunda rate limit (F5b) | F0.3: dinleme adresleri, yabancı Host → 400, Prod Swagger → 404 | 🟡 (rate limit F5b) |
| S11 | Git'e sır gitmemesi | `.gitignore` (`bin/`, `obj/`, `.vs/`, `*.user`), sırlar repo dışında | Commit öncesi `git add --dry-run` + tarama | ✅ (F0.4) |
| S12 | Sentetik kişisel veri | E-posta yalnız ayrılmış alan adlarıyla (`example.com`, `example.org`, `.test`); telefon tutulmaz (D22) | **Veritabanı zorlar:** `CK_Customers_Email_Synthetic` (gmail adresi reddedildi, F1 testi) · seed incelemesi F2 | 🟡 |

## Kabul edilen riskler

- .NET 8 / SDK 9 destek dışı → [decisions.md](decisions.md#teknik-borç) TD1–TD3.
- `TrustServerCertificate=True` yalnız yerel geliştirme → TD8.
- SQL Server 2022 Express RTM, CU uygulanmamış → TD10.
- Kimlik doğrulama yok: uygulama yalnız localhost'ta çalıştığı için MVP'de kabul edildi; yayına çıkılırsa yeniden değerlendirilir.
