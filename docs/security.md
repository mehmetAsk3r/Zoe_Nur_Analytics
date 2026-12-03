# Güvenlik Standartları

Bu standartlar bağlayıcıdır ([AGENTS.md](../AGENTS.md) §7). Durum yalnız kanıtla güncellenir.
Durum: ✅ Uygulandı ve doğrulandı · 🟡 Kısmen · ⬜ İlgili faz gelmedi

| # | Standart | Uygulama | Doğrulama | Durum |
|---|---|---|---|---|
| S1 | Parametrik SQL | SP'ler yalnız parametre kullanır, dinamik SQL yok (F4). DataAccess: yalnız `CommandType.StoredProcedure` + `DynamicParameters`, her parametre açık `DbType` ile (Date/Byte/Int32 — SP imzasıyla birebir, örtük dönüşüm yok); SQL metni birleştirilmez. Şu an string parametre yok; eklenirse `DbString` (F8) | F4: il parametresine metin enjeksiyonu → 8114 · F5: kod incelemesi + 13 entegrasyon testi; il/durum tipli (`byte`, enum) olduğu için metin taşıyamaz | ✅ |
| S2 | Beyaz listeli sıralama ve sayfa boyutu | `usp_SearchOrders`: PageSize ∈ {25, 50, 100} (50706), PageNumber 1–100.000 (50707), sabit deterministik sıralama; kolon sıralaması için `ToSqlOrderBy` beyaz listesi F8 | F4 SP doğrulaması 9/9 · birim testi F5/F8 | 🟡 (sayfa boyutu ✅, kolon sıralaması F8) |
| S3 | En düşük DB yetkisi | `08_app_login.sql`: rol `app_salespulse_reader` = **yalnız 4 SP'de EXECUTE**; dbo şemasında INSERT/UPDATE/DELETE/ALTER DENY; tablolara doğrudan SELECT yok. Login `salespulse_app` onay bekliyor; şifre yalnız ortam değişkeninden | F4 öz-testi 6/6 (geçici WITHOUT LOGIN kullanıcı: EXECUTE ✔, SELECT/UPDATE/DELETE/DDL reddedildi) | 🟡 (rol ✅, login onayı) |
| S4 | User Secrets | `ConnectionStrings:ZoeNurAnalyticsDb` API User Secrets'te (`UserSecretsId` yalnız klasör kimliği, sır değil) | F0.2–F0.4 kaynak taraması: şifre/bağlantı cümlesi yok | ✅ |
| S5 | CSV injection koruması | `=`, `+`, `-`, `@`, TAB, CR ile başlayan hücreye `'` öneki; en fazla 10.000 satır | Birim testi | ⬜ F8 |
| S6 | XSS | Razor kodlaması; grafik verisi `JsonSerializer`; `@Html.Raw` yok | Kod taraması | 🟡 (şu an `@Html.Raw` yok) |
| S7 | CancellationToken | Controller → istemci/repository zincirinde; repository `OpenAsync` ve `CommandDefinition`'a iletir; SqlClient'ın iptal hatası `OperationCanceledException`'a indirgenir | WebUI ping iptali ✅ · F5: servis → repository aktarımı (birim) · hazır iptal + **çalışan sorgunun yarıda kesilmesi** (entegrasyon) | ✅ |
| S8 | Zaman aşımı | HttpClient `Api:TimeoutSeconds` (10 sn); SQL `DataAccess:CommandTimeoutSeconds` = 30 (1–300, açılışta doğrulanır, D59); tarih aralığı ≤ 1.100 gün hem Business'ta hem SP'de (50703) | HttpClient zaman aşımı testi ✅ · SP aralık sınırı ✅ · F5: timeout varsayılanı ve geçersiz değer testleri ✅ | ✅ |
| S9 | Güvenli hata yönetimi | API: `AddProblemDetails` + Production'da `UseExceptionHandler`; WebUI: `/Home/Error`; ağ hataları kullanıcıya kontrollü mesaj. F5: doğrulama hatası = alan + kod + Türkçe mesaj (SQL ayrıntısı yok); SP reddi aynı koda çevrilir; beklenmeyen veri `InvalidDataException` (mesajda yalnız kolon adı); bağlantı cümlesi hiçbir log/mesajda yok (D57) | API kapalıyken WebUI 200 + uyarı (F0.3) · F5: SP kodlarının 7/7 eşlemesi + mesajda SQL metni olmadığı testi · log taraması | 🟡 (HTTP eşlemesi F5b) |
| S10 | Yalnız yerel API | Kestrel yalnız `localhost` (`127.0.0.1`, `::1`); `AllowedHosts: localhost`; CORS yok; Swagger yalnız Development; CSV ucunda rate limit (F5b) | F0.3: dinleme adresleri, yabancı Host → 400, Prod Swagger → 404 | 🟡 (rate limit F5b) |
| S11 | Git'e sır gitmemesi | `.gitignore` (`bin/`, `obj/`, `.vs/`, `*.user`), sırlar repo dışında | Commit öncesi `git add --dry-run` + tarama | ✅ (F0.4) |
| S12 | Sentetik kişisel veri | E-posta yalnız ayrılmış alan adlarıyla (`example.com`, `example.org`, `.test`); telefon tutulmaz (D22) | **Veritabanı zorlar:** `CK_Customers_Email_Synthetic` (gmail adresi reddedildi, F1 testi) · seed incelemesi F2 | 🟡 |

## Kabul edilen riskler

- .NET 8 / SDK 9 destek dışı → [decisions.md](decisions.md#teknik-borç) TD1–TD3.
- `TrustServerCertificate=True` yalnız yerel geliştirme → TD8.
- SQL Server 2022 Express RTM, CU uygulanmamış → TD10.
- Kimlik doğrulama yok: uygulama yalnız localhost'ta çalıştığı için MVP'de kabul edildi; yayına çıkılırsa yeniden değerlendirilir.
