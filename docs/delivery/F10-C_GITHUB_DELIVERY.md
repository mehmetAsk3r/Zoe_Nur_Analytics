# F10-C — GitHub Teslimat Paketi

**Durum:** Dokümantasyon ve dosya manifesti hazır. GitHub'a `add`, `commit` veya `push` bu oturumda yapılmadı; bu işlemler kullanıcıya aittir.

## 1. Case teslim durumu

| Madde | Hazırlanan materyal | Gerçek durum |
|---|---|---|
| P2 | Kök README: gereksinimler, DB kurulumu, User Secrets, build/test, çalıştırma, API örnekleri, ekran ve kanıt bağlantıları | ✅ README'de tamam |
| P6 | Çalışır uygulama kaynakları: `src/`, `tests/`, `ZoeNurAnalytics.sln`, `global.json`, `Directory.Build.props`, `tools/` | 🟡 GitHub commit/push bekliyor |
| P7 | Deterministik veri üretimi: `database/02_seed.sql`, `docs/data-generation.md`, kontrol ve seed testleri | 🟡 GitHub commit/push bekliyor |
| P8 | Şema, indeks, prosedür, rollback, sorgu ve SQL testleri: `database/` | 🟡 GitHub commit/push bekliyor |
| P9 | Dashboard ve diğer ekran kanıtları: `docs/ui/f7/`, `docs/ui/f7.1/`, `docs/ui/f8/`, `docs/ui/f10-b2/` | 🟡 GitHub commit/push bekliyor |

Bu nedenle P6–P9 başarıyla tamamlandı olarak işaretlenmemiştir; case matrisi bunları 🟡 gösterir.

## 2. Kanıt dizini

- Kurulum ve genel proje: [`README.md`](../../README.md)
- Mimari: [`docs/architecture.md`](../architecture.md)
- API: [`docs/api.md`](../api.md)
- Güvenlik: [`docs/security.md`](../security.md)
- Test yöntemi ve son F10 kanıtı: [`docs/testing.md`](../testing.md)
- Performans: [`docs/performance.md`](../performance.md)
- Case matrisi: [`docs/case-compliance.md`](../case-compliance.md)
- F10-B2.1 Chrome JSON ve görseller: [`docs/ui/f10-b2/`](../ui/f10-b2/)
- D11 SQL ölçümü: [`docs/perf/results/F10B2_d11_sql_summary.txt`](../perf/results/F10B2_d11_sql_summary.txt)

## 3. Kullanıcı için manuel GitHub kontrol listesi

1. `git status --short --branch` ile önceki faz değişikliklerini gözden geçir.
2. `git diff --check` ile boşluk/satır sonu hatalarını kontrol et.
3. Secret, User Secrets dosyası, bağlantı cümlesi, parola veya yerel kullanıcı dosyası eklenmediğini doğrula.
4. README'deki kurulum ve kanıt bağlantılarını GitHub görünümünde aç.
5. Kullanıcı onayıyla dosyaları stage et, anlamlı bir commit oluştur ve remote'a push et.
6. GitHub'da P6–P9 kapsamını ve bu dosyayı kontrol et.

Önerilen commit başlığı: `docs: finalize F10-C delivery documentation`

## 4. Yayın öncesi açık sınırlamalar

- Uygulama yalnız localhost'ta çalışır ve kimlik doğrulama yoktur; bu MVP kararıdır.
- .NET 8 / SDK 9 desteği bitmiştir; .NET 10 LTS geçişi değerlendirilmelidir.
- SQL Server Express bellek/eşzamanlılık tavanı (TD18) açıktır; F9-B eşzamanlı yükü ölçülmemiştir.
- `salespulse_app` login'i oluşturulmamıştır; yerel geliştirmede Windows kimlik doğrulaması kullanılır.
- CSV hız sınırı WebUI vekili arkasında süreç-içi ortak kova kullanır (TD21); WebUI–API çalışma zamanı bağımlılığı sürer (TD22).
