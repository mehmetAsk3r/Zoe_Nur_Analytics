# AGENTS.md — SalesPulse (ZoeNur Analytics)

Bu dosya, projede çalışan geliştirici ve yapay zekâ ajanları için **bağlayıcı** çalışma kılavuzudur.
Ayrıntılar bağlantı verilen dokümanlardadır; burada yalnızca kurallar vardır.

## 1. Oturum başlangıcı

1. Yalnızca şunları oku: **bu dosya** → [docs/roadmap.md](docs/roadmap.md) içindeki **aktif faz** → o fazın ihtiyaç duyduğu teknik doküman.
2. Projeyi baştan analiz etme. Bir konu [docs/decisions.md](docs/decisions.md)'de kararlaştırılmışsa yeniden tartışma.
3. Karar günlüğünde olmayan bir mimari değişiklik **uygulanmaz**; önce önerilir.

## 2. Amaç ve MVP

SalesPulse Dapper: 2M+ siparişlik **sentetik** e-ticaret verisi üzerinde **salt okunur** analitik uygulaması (Akademi 7. Proje — Dapper Case).

- MVP ekranları: **Dashboard · Order Explorer · Sales Intelligence**.
- Kabul kriteri: [docs/case-compliance.md](docs/case-compliance.md) (62 case maddesi + genişletilmiş gereksinimler).
- Kapsam dışı: yazma işlemleri, giriş/kimlik doğrulama, multi-tenant, yapay zekâ, birden fazla site, PDF fatura.

## 3. Katmanlar

```
Entity ← DataAccess ← Business ← API          WebUI → Entity  (+ HTTP ile API)
```

| Proje | Sorumluluk | Yapamaz |
|---|---|---|
| `ZoeNurAnalytics.Entity` | DTO, enum, filtre ve sonuç modelleri | Başka katmana referans |
| `ZoeNurAnalytics.DataAccess` | SQL + Dapper, bağlantı fabrikası | İş kuralı |
| `ZoeNurAnalytics.Business` | Doğrulama, iş kuralı, CSV üretimi | SQL yazmak |
| `ZoeNurAnalytics.API` | İnce controller, ProblemDetails, Swagger (yalnız Development) | İş kuralı |
| `ZoeNurAnalytics.WebUI` | Razor, ViewComponent, Partial, Typed HttpClient | Business/DataAccess referansı |
| `ZoeNurAnalytics.Tests` | xUnit testleri (her katmanı referans alabilir) | — |

Yasak: Generic Repository, Unit of Work, MediatR, AutoMapper, Entity Framework, CORS.
Kural testle korunur: `tests/ZoeNurAnalytics.Tests/Architecture/LayerDependencyTests.cs`.

## 4. Teknoloji standartları

- `net8.0` (Akademi gereği) · SDK `global.json` ile **9.0.313** · ortak ayarlar `Directory.Build.props` (Nullable uyarısı = hata).
- Paket sürümleri sabittir; değiştirmek karar gerektirir → [docs/decisions.md](docs/decisions.md).
- Ücretli/abonelikli teknoloji yok. **Frontend (F6):** Tailwind CSS v3.4 Standalone CLI (Node.js yok) + Chart.js 4.6.2 + Plus Jakarta Sans + Material Symbols — hepsi **yerel**, CDN yok; React/Angular/Vue yok. Tasarım token'ları tek merkez: `src/ZoeNurAnalytics.WebUI/tailwind.config.js` (Stitch D-B). Ayrıntı ve bileşen kuralları: [docs/frontend.md](docs/frontend.md).

## 5. İsimlendirme ve klasörler

- Namespace = proje adı + klasör (`ZoeNurAnalytics.WebUI.Services.Api`). `System` adlı klasör/namespace açılmaz (çakışır) → `Diagnostics`.
- DI kayıtları her katmanda `Extensions/ServiceRegistrations.cs` içinde (`AddDataAccessServices`, `AddBusinessServices`, `AddApiServices`, `RegisterServices`). `Program.cs` yalnız bunları çağırır.
- WebUI API istemcileri: `Services/Api/I<Ad>ApiClient.cs` + `<Ad>ApiClient.cs`.
- SQL nesneleri: `database/NN_<amac>.sql` (numaralı, tekrar çalıştırılabilir). Repository içi sorgu: `private const string`.
- Testler: `tests/ZoeNurAnalytics.Tests/<Katman>/<Sınıf>Tests.cs`, ad kalıbı `Metot_Sonuç_Koşul`.

## 6. Dapper ve SQL kuralları

1. Filtreleme, toplama, sıralama ve sayfalama **SQL Server'da** yapılır. C#'ta ham satırlar üzerinde `GroupBy`/`Where` **yasak**.
2. Tüm değerler parametrik (`@param`). String parametrelerde kolon tipine uygun `DbString` kullanılır (örtük dönüşüm indeksi bozar).
3. Sıralama kolonu ve sayfa boyutu (25/50/100) **beyaz listeden** gelir.
4. Her sorgu: `async`, `CommandDefinition` + `CancellationToken` + `CommandTimeout`.
5. Bağlantı: `ISqlConnectionFactory.CreateConnection()` → `using`. Açık bağlantı saklanmaz.
6. Statik JSON / sahte veri ekrana gelmez. Çalışmayan UI öğesi açıkça **pasif** işaretlenir.
7. KPI tanımları (Ciro, Ortalama Sepet, Başarılı Tamamlanma Oranı): [docs/decisions.md](docs/decisions.md) R1 ve R11.

## 7. Güvenlik

[docs/security.md](docs/security.md) S1–S12 bağlayıcıdır. Özet: parametrik SQL · beyaz liste · en düşük DB yetkisi · **sır yalnız User Secrets'te** · CSV injection koruması · `@Html.Raw` yok · yalnız localhost.

## 8. Komutlar ve portlar

```powershell
dotnet build ZoeNurAnalytics.sln
dotnet test  ZoeNurAnalytics.sln
dotnet run --project src/ZoeNurAnalytics.API   --launch-profile https
dotnet run --project src/ZoeNurAnalytics.WebUI --launch-profile https
./tools/tailwind/tailwind.ps1            # Tailwind CSS derle (ilk kez: -Install · geliştirme: -Watch)
```

| Uygulama | HTTPS | HTTP | Not |
|---|---|---|---|
| API | `https://localhost:7110` | `http://localhost:5110` | Swagger: `/swagger` (yalnız Development) |
| WebUI | `https://localhost:7120` | `http://localhost:5120` | `Api:BaseUrl` → API |

Bağlantı cümlesi: `ConnectionStrings:ZoeNurAnalyticsDb` (API User Secrets).

Veritabanı: `ZoeNurAnalyticsDb` @ `MEHMET\SQLEXPRESS` — şema ve SQL komutları [docs/database-schema.md](docs/database-schema.md). `sqlcmd` her zaman `-I -C -b -f 65001` ile çalışır. Yalnız `ZoeNurAnalyticsDb` ve SQL testleri için `ZoeNurAnalyticsTestDb`'ye dokunulur (uygulama bağlantısı test DB'ye yönlendirilmez; test DB onaysız silinmez); başka veritabanında değişiklik yapılmaz. Veri üretimi: [docs/data-generation.md](docs/data-generation.md).

## 9. Faz modeli ve onay

1. Planı ve değişecek dosyaları açıkla → **onay al**.
2. Yalnız onaylanan fazı uygula.
3. Build + test sonuçlarını ve kabul kriterlerini raporla; öğrenilecek kavramları açıkla.
4. **Dur.** Sonraki faza kendiliğinden geçme.
5. Belirsiz bir kararda ilerleme; seçenekleri ve önerini sun.

## 10. Git yetkisi

Git'in kontrolü **tamamen kullanıcıdadır** (kalıcı kural, F6 talimatı). Geliştirme onayı hiçbir koşulda Git yazma yetkisi anlamına gelmez.

- **Yasak (ajan için):** `git add` · `commit` · `push` · `pull` · `fetch` · `merge` · `rebase` · `reset` · `restore` · `checkout` · `stash` · `clean` · branch oluşturma/silme/değiştirme · Git yapılandırmasını ya da geçmişini değiştirme · otomatik commit mekanizması · başka bir araç veya script üzerinden Git yazma işlemi.
- **İzinli (salt okunur):** `git status` · `git log` · `git diff` · `git show` · `git rev-parse`.
- Commit mesajı yalnız **önerilir**; commit'i kullanıcı atar. Commit'lenmemiş önceki faz değişiklikleri korunur (geri alınmaz, silinmez) ve raporda ayrı gösterilir.
- Eski `Zoe_Nur_Tech/` ve `Zoe_Nur_Analytics.sln` yerel olarak `.git/info/exclude` ile dışlanmıştır; silinmez.

## 11. Dokümanlar

| Doküman | Ne zaman güncellenir |
|---|---|
| [README.md](README.md) | Kurulum/çalıştırma değişince, F2/F4/F10 |
| [docs/architecture.md](docs/architecture.md) | Yapı değişince |
| [docs/database-schema.md](docs/database-schema.md) | Şema veya finansal tanım değişince |
| [docs/decisions.md](docs/decisions.md) | Her karar anında |
| [docs/roadmap.md](docs/roadmap.md) | Her faz açılış ve kapanışında |
| [docs/performance.md](docs/performance.md) | F3, F4, F5b |
| [docs/security.md](docs/security.md) | Standart eklenince veya doğrulanınca |
| [docs/testing.md](docs/testing.md) | Her faz kapanışında |
| [docs/case-compliance.md](docs/case-compliance.md) | Her faz kapanışında; **yalnız kanıtla ✅** |
| [docs/api.md](docs/api.md) | API sözleşmesi değişince (F5b'den) |
| [docs/frontend.md](docs/frontend.md) | Tasarım token'ı, bileşen ya da ön yüz derlemesi değişince (F6'dan) |

Obsidian öğrenme ve ilerleme kaydıdır; teknik doğruluğun kaynağı bu repodur.

## 12. Token optimizasyonu

- Yalnız aktif fazın dosyalarını oku; tamamlanmış analizleri tekrarlama.
- Büyük SQL çıktısını bağlama alma: `COUNT`, özet ve ilk N satır.
- Stitch HTML'lerini yalnız ilgili ekranın fazında indir; tam metni değil, gerekli bölümü oku.
- Uzun bash heredoc kullanma; dosyaları tek tek yaz.
