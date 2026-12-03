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
| S6 | XSS | Razor kodlaması **açık** (devre dışı bırakılmadı); kodlayıcı yalnız harf aralıklarını güvenli sayar, `< > & " '` kodlanır (D74). Grafik yapılandırması `<canvas data-zn-chart>` özniteliğine Razor ile kodlanır, `chart-setup.js` `JSON.parse` ile okur (eval/innerHTML yok). `Html.Raw` yok. Dış kaynak (CDN, dış görsel) yok | F6: `Views` taraması (Razor yorumları ayıklanarak) `Html.Raw(` 0 · `<script>` içeren grafik yapılandırması kodlanmış çıktı verdi (test) · tarayıcıda dış istek 0 | ✅ |
| S7 | CancellationToken | Controller → istemci/repository zincirinde; repository `OpenAsync` ve `CommandDefinition`'a iletir; SqlClient'ın iptal hatası `OperationCanceledException`'a indirgenir | WebUI ping iptali ✅ · F5: servis → repository aktarımı (birim) · hazır iptal + **çalışan sorgunun yarıda kesilmesi** (entegrasyon) | ✅ |
| S8 | Zaman aşımı | HttpClient `Api:TimeoutSeconds` (10 sn); SQL `DataAccess:CommandTimeoutSeconds` = 30 (1–300, açılışta doğrulanır, D59); tarih aralığı ≤ 1.100 gün hem Business'ta hem SP'de (50703) | HttpClient zaman aşımı testi ✅ · SP aralık sınırı ✅ · F5: timeout varsayılanı ve geçersiz değer testleri ✅ | ✅ |
| S9 | Güvenli hata yönetimi | Zincir D64: DataAccess sınıflar → Business çevirir → API eşler (400/503/504; bilinmeyen 500). `UseExceptionHandler` **her ortamda** (D65); hata gövdesi = ProblemDetails, mesajlar genel ve Türkçe; bağlantı cümlesi, SQL ayrıntısı, istisna tipi, stack trace **yok**. Sunucu kaydında da bağlantı bilgisi yok (503/504 yalnız tip ve yol loglanır) | F5: SP kodlarının 7/7 eşlemesi · **F5b: 400/503/504/500 gövdelerinde sızıntı taraması** (`Server=`, `Exception`, stack, `usp_`…) Production + Development · gerçek SqlClient bağlantı hatası → 503 | ✅ |
| S10 | Yalnız yerel API | Kestrel yalnız `localhost` (`127.0.0.1`, `::1`); `AllowedHosts: localhost`; CORS yok; Swagger yalnız Development; **yalnız GET** (başka yöntem 405); hız sınırı CSV ucuyla birlikte F8'de | F0.3 + **F5b gerçek süreç**: dinleme 127.0.0.1/::1, HTTP→307 HTTPS, yabancı Host 400, Prod Swagger 404 · HTTP testi: POST/PUT/DELETE 405 · mimari testi: bütün action'lar GET | 🟡 (hız sınırı F8) |
| S11 | Git'e sır gitmemesi | `.gitignore` (`bin/`, `obj/`, `.vs/`, `*.user`), sırlar repo dışında | Commit öncesi `git add --dry-run` + tarama | ✅ (F0.4) |
| S12 | Sentetik kişisel veri | E-posta yalnız ayrılmış alan adlarıyla (`example.com`, `example.org`, `.test`); telefon tutulmaz (D22) | **Veritabanı zorlar:** `CK_Customers_Email_Synthetic` (gmail adresi reddedildi, F1 testi) · seed incelemesi F2 | 🟡 |

## Kabul edilen riskler

- .NET 8 / SDK 9 destek dışı → [decisions.md](decisions.md#teknik-borç) TD1–TD3.
- `TrustServerCertificate=True` yalnız yerel geliştirme → TD8.
- SQL Server 2022 Express RTM, CU uygulanmamış → TD10.
- Kimlik doğrulama yok: uygulama yalnız localhost'ta çalıştığı için MVP'de kabul edildi; yayına çıkılırsa yeniden değerlendirilir.
