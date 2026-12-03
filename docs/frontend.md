# Ön Yüz (WebUI) — Tasarım Sistemi, Derleme ve Bileşenler

F6'da kuruldu (03.12.2026). Kararlar: [decisions.md](decisions.md) D70–D77 · Kural özeti: [AGENTS.md](../AGENTS.md) §4–§6 · Ekran görüntüleri ve tarayıcı raporu: [ui/f6/](ui/f6/)

## 1. Tasarım kaynağı

| | |
|---|---|
| Stitch projesi | **ZoeNur E-Commerce Analytics Dashboard** — `1465882974221226894` |
| Onaylı ekranlar (R2) | **D-B Genel Bakış** `ecab9132aa5946babfc2cf72623b9867` · **S-B Satış Analitiği** `b65c7c423ab24a16ad7a98e14561406f` |
| Ortak token'lar | **D-B'nin** Tailwind yapılandırması — birebir `src/ZoeNurAnalytics.WebUI/tailwind.config.js` |
| Mimari eşleme | Stitch "ZoeNur Analytics — ASP.NET Core MVC Implementation Guide" (Views/Partials, Components, durum rozet renkleri) |

Kural: yeni tasarım uydurulmaz; renk, tipografi, ikon ve boşluklar D-B'den. Onaylı ekranlarda karşılığı olmayan parçalar (yükleniyor/boş/hata durumu, genel çekmece, mobil çekmece) **D-B token'larıyla** kurulur ve burada listelenir (§6).

## 2. Token'lar (tek merkez: `tailwind.config.js`)

- **Renkler:** Material 3 adlandırması — `primary #0058be`, `primary-container #2563eb`, `on-surface #1e293b`, `on-surface-variant #64748b`, `outline #94a3b8`, `outline-variant #e2e8f0`, `surface #f8fafc`, `surface-container-lowest #ffffff`, `tertiary #7c3aed`, `error #ef4444` ve diğerleri (D-B'deki 49 renk).
- **KPI vurguları (pastel):** mavi · lavanta · mint · yumuşak turuncu → `Models/Components/ComponentStyles.cs` (`KpiAccent`).
- **Durum rozetleri:** Teslim Edildi emerald · Kargoda blue · Hazırlanıyor indigo · İptal rose · İade amber (`ComponentStyles.ForOrderStatus`).
- **Köşe:** `DEFAULT .375rem · lg .5rem · xl .75rem · 2xl 1rem`.
- **Yazı tipi:** Plus Jakarta Sans (değişken, 200–800) · **İkon:** Material Symbols Outlined (değişken).

Token değiştirmek tasarım kararıdır (decisions.md'ye yazılır).

## 3. Derleme (Tailwind CSS v3.4 Standalone CLI — Node.js gerekmez)

```powershell
./tools/tailwind/tailwind.ps1 -Install   # CLI v3.4.19'u indirir; SHA-256 yayıncının sha256sums.txt'iyle doğrulanır
./tools/tailwind/tailwind.ps1            # Production: minify → src/ZoeNurAnalytics.WebUI/wwwroot/css/app.css
./tools/tailwind/tailwind.ps1 -Watch     # Development: dosya değiştikçe yeniden derler
dotnet build                              # CLI varsa ve kaynaklar değiştiyse CSS'i de üretir (artımlı); yoksa sessizce atlar
dotnet build -p:SkipTailwind=true         # CSS üretimini atla
```

- Giriş: `Styles/app.css` (font tanımları + `@tailwind`) · yapılandırma: `tailwind.config.js` · **çıktı `wwwroot/css/app.css` depoya girer** (CLI olmayan makinede aynı CSS).
- CLI ikilisi depoya girmez (`.gitignore: tools/tailwind/*.exe`).
- **Taranan dosyalar:** `Views/**/*.cshtml`, `wwwroot/js/**/*.js`, `Models/**/*.cs`, `ViewComponents/**/*.cs`, `Navigation/**/*.cs`.
- ⚠️ **Sınıf adı TAM metin olarak yazılır.** `"bg-" + renk` gibi çalışma anında birleştirilen sınıf derlenmiş CSS'ten sessizce düşer. Koruma: `FrontendAssetTests.CompiledCss_ContainsEveryComponentClass` her bileşen sınıfını derlenmiş CSS'te arar.

## 4. Yerel kütüphaneler (CDN yok)

`wwwroot/lib/THIRD-PARTY.md`: sürüm, kaynak (commit'e sabit), lisans, SHA-256.

| Kütüphane | Sürüm | Lisans | Yükleme |
|---|---|---|---|
| Chart.js | 4.6.2 (UMD) | MIT | Yalnız grafik sayfalarında (`@section Scripts`) + `js/charts/chart-setup.js` |
| Plus Jakarta Sans | google/fonts @ 8b11abe | OFL 1.1 | `@font-face` (Styles/app.css) |
| Material Symbols Outlined | material-design-icons @ 10ecc14 | Apache 2.0 | `@font-face` + `.material-symbols-outlined` |

Bootstrap ve jQuery (+ validation) F6'da **kaldırıldı** (57 dosya, ~7,9 MB; form doğrulaması yoktu).

## 5. Uygulama kabuğu

```
_Layout.cshtml
├─ <a href="#main"> İçeriğe geç            (klavye; tasarımda yok)
├─ <aside> ≥ 1024 px sabit kenar çubuğu    → _Sidebar (marka · <vc:sidebar-navigation> · <vc:api-status>)
├─ #zn-mobile-nav < 1024 px çekmece        → aynı _Sidebar
├─ _TopNav  (menü düğmesi · konum · arama [pasif] · bildirim [pasif] · <vc:user-profile-header>)
└─ <main id="main"> → sayfa: _PageHeader (+ <vc:global-filter-bar>) · bileşenler
```

| Sayfa | Rota | İçerik (F6) | Veri |
|---|---|---|---|
| Genel Bakış | `/` (`Dashboard/Index`) | Başlık + global filtre (pasif) · 4 KPI · trend grafiği · ilk 10 kategori | F7 |
| Sipariş Yönetimi | `/Orders` | Başlık · filtre çubuğu (pasif) · tablo + sayfalama (pasif) | F8 |
| Satış Analitiği | `/SalesIntelligence` | Başlık · S-B filtre çubuğu (pasif) · 4 KPI · dönem grafiği · ilk 10 kategori | F9 |
| Sistem Durumu | `/Home` | API bağlantı kontrolü (F0.3) | Canlı (ping) |
| Bileşen Kataloğu | `/Components` | Bileşen durumları + çekmece — **yalnız Development** (Prod 404) | — |

## 6. Bileşenler ve kullanım kuralları

| Bileşen | Tür · dosya | Model | Kaynak |
|---|---|---|---|
| KpiCard | Partial `Views/Partials/_KpiCard` | `KpiCardModel` (Title, Icon, Accent, State, Value…) | D-B |
| Badge | Partial `_Badge` | `BadgeModel` / `ComponentStyles.ForOrderStatus` | Rehber §2 |
| Pagination | Partial `_Pagination` | `PaginationModel` (toplam yoksa yazılmaz, TD12) | S-B |
| Filter Bar | Partial `_FilterBar` | `FilterBarModel` | S-B |
| Global Filter Bar | ViewComponent `GlobalFilterBar` | faz | D-B başlık eylemleri |
| Page Header | Partial `_PageHeader` | `PageHeaderModel` | D-B |
| Loading / Empty / Error State | Partial `_LoadingState` · `_EmptyState` · `_ErrorState` (+ `_StateMessage`) | `StateMessageModel` | **D-B token'larıyla** (Stitch'te yok) |
| Chart Container | Partial `_ChartContainer` | `ChartContainerModel` (ConfigJson) | D-B |
| Table Container | Partial `_TableContainer` | `TableContainerModel` (RowsPartial) | D-B |
| Drawer | Partial `_Drawer` | `DrawerModel` (BodyPartial) | **D-B token'larıyla** (sipariş detay ekranı onaylı değil → F8) |
| Sidebar navigation · API status · User profile header | ViewComponent | — | D-B |

**Kurallar**

1. **İş mantığı view'da yok.** Aktif menü `AppNavigation.Build`, sayfa iskeletleri `PageSkeletons`, rozet/renk eşlemesi `ComponentStyles`, sayfalama hesapları `PaginationModel` içinde.
2. **Sahte veri yok (D71).** Değer yalnız `ComponentState.Ready`'de yazılır. Henüz bağlanmayan bölüm `Pending` durumundadır ve fazını söyler ("Bu bölüm F7 aşamasında canlı API verisine bağlanacak.").
3. **Pasif öğe açıkça pasif (AGENTS §6.6).** Gerçek `disabled` + `aria-disabled` + "Yakında" rozeti (`ComponentStyles.Pending(faz)`).
4. **Grafik verisi:** `ChartContainerModel.ConfigJson` → `<canvas data-zn-chart="…">` (Razor öznitelik kodlaması). `chart-setup.js` `JSON.parse` ile okur. **`Html.Raw` yok** (testle korunur).
5. **Çekmece:** `<button data-zn-drawer-open="id">` + `_Drawer`/mobil menü. `app.js`: Esc, arka plan, odak tuzağı, odağı geri verme, `aria-expanded`.
6. Paylaşılan parçalar `Views/Partials/`'ta ve **adla** çağrılır (`<partial name="_Badge" />`); arama yolu `ServiceRegistrations`'ta.
7. Sayı/tarih biçimi her makinede `tr-TR` (istek kültürü); Türkçe harfler HTML'de sayısal koda çevrilmez (D74).

## 7. Tasarımdan bilinçli farklar (F6)

| Tasarımda | Uygulamada | Neden |
|---|---|---|
| "Hakan Yılmaz" fotoğraflı profil + açılır menü | "Yerel kullanıcı · Salt okunur erişim" (baş harf) | Kimlik doğrulama yok; kişi uydurulmaz; dış görsel yüklenmez |
| Kırmızı noktalı bildirim zili | Zil, pasif, nokta yok | Bildirim özelliği yok |
| Arama kutusu + ⌘K | Pasif, "Yakında" | Genel arama yok (Order Explorer araması F8) |
| "CANLI VERİ AKIŞI", "Son güncelleme: 5 dk önce", "2.450.000+" | Yok; faz rozeti ("Yakında") | Veri canlı değil, değerler uydurulmaz |
| "Big Data Engine v2.4 Telemetri" + yanıp sönen nokta | **Gerçek API bağlantı durumu** (Sistem Durumu'na bağlantı) | Sahte telemetri yerine çalışan bilgi |
| "Menü" etiketi `text-outline` (#94a3b8, 2,6:1) | `text-on-surface-variant` (#64748b, 4,8:1) | WCAG AA kontrast (D72) |
| Kaydırma çubukları gizli (`::-webkit-scrollbar{display:none}`) | Görünür | Erişilebilirlik |
| Yalnız masaüstü | < 1024 px mobil çekmece, "İçeriğe geç", odak çerçevesi | X-DES2, erişilebilirlik |
| S-B: kartsız başlık, mini grafikli karşılaştırmalı KPI | D-B başlık kartı ve KPI kartı | Tek token/bileşen seti (D-B); karşılaştırmalı KPI F9 |
