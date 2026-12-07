# Ön Yüz (WebUI) — Tasarım Sistemi, Derleme ve Bileşenler

**Zonurix Analytics** ön yüzü. F6'da kuruldu (03.12.2026), Genel Bakış F7'de canlı veriye bağlandı (04.12.2026). Kararlar: [decisions.md](decisions.md) D70–D77, F7: D83–D92 · Kural özeti: [AGENTS.md](../AGENTS.md) §4–§6 · Ekran görüntüleri ve tarayıcı raporu: [ui/f6/](ui/f6/), [ui/f7/](ui/f7/)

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
| Genel Bakış | `/` (`Dashboard/Index`) | Başlık + tarih filtresi · veri notu · 4 KPI · 12 aylık trend · ilk 10 kategori · ilk 10 il · durum halkası · ciroya göre ve adede göre ilk 10 ürün (§8) | **Canlı (F7/F10-B1)** |
| Sipariş Yönetimi | `/Orders` | Başlık · filtre çubuğu + çipler · 4 özet kartı · sıralanabilir tablo + sayfalama · detay çekmecesi · CSV (§10) | **Canlı (F8)** |
| Satış Analitiği | `/SalesIntelligence` | Başlık · ana/karşılaştırma dönem filtresi · 4 KPI · dönem grafiği · ilk 20 müşteri · ilk 10 şehir · ilk 10 ürün · ilk 10 kategori · tekrar oranı | **Canlı + F10-B2.1 Chrome kanıtı** ([ui/f10-b2/](ui/f10-b2/)) |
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
| Drawer | Partial `_Drawer` | `DrawerModel` (BodyPartial) | **D-B token'larıyla** · **F8:** sipariş detay çekmecesi bu partial'ı kullanır (§10.4) |
| Sidebar navigation · API status · User profile header | ViewComponent | — | D-B |
| Data Notice (F7) | Partial `_DataNotice` | `DataNoticeModel` (kapsam, aralık, uyarılar, filtre hatası) | **D-B token'larıyla** (Stitch'te yok, D84) |
| Section Loading (F7) | Partial `_SectionLoading` | — (bölümün `aria-busy`'si) | **D-B token'larıyla** |
| Ranking List (F7) | Partial `_RankingList` | `RankingListModel` (ilk 10 kategori) | D-B "Kategori Bazlı Satışlar" |
| City Grid (F7) | Partial `_CityGrid` | `CityGridModel` | D-B "Bölgesel Satış Dağılımı" |
| Status Donut (F7) | Partial `_StatusDonut` | `StatusDonutModel` (Chart.js halka + açıklama listesi) | D-B "Sipariş Durumu" |
| Top Product Rows (F7) | Partial `_TopProductRows` (`_TableContainer` içinde) | `TopProductRowModel` | D-B "En Çok Satan Ürünler" |

**Kurallar**

1. **İş mantığı view'da yok.** Aktif menü `AppNavigation.Build`, sayfa iskeletleri `PageSkeletons`, rozet/renk eşlemesi `ComponentStyles`, sayfalama hesapları `PaginationModel` içinde.
2. **Sahte veri yok (D71).** Değer yalnız `ComponentState.Ready`'de yazılır. Henüz bağlanmayan bölüm `Pending` durumundadır ve fazını söyler ("Bu bölüm F7 aşamasında canlı API verisine bağlanacak.").
3. **Pasif öğe açıkça pasif (AGENTS §6.6).** Gerçek `disabled` + `aria-disabled` + "Yakında" rozeti (`ComponentStyles.Pending(faz)`).
4. **Grafik verisi:** `ChartContainerModel.ConfigJson` → `<canvas data-zn-chart="…">` (Razor öznitelik kodlaması). `chart-setup.js` `JSON.parse` ile okur. **`Html.Raw` yok** (testle korunur).
5. **Çekmece / modal:** `<button data-zn-drawer-open="id">` + `_Drawer` / `_Modal` / mobil menü. `js/motion/motion-interactions.js` (F7.1; F6–F7'de `app.js`): Esc, arka plan, odak tuzağı, odağı geri verme, `aria-expanded`, açılış/kapanış animasyonu, `<body>`'ye taşıma (D100).
6. Paylaşılan parçalar `Views/Partials/`'ta ve **adla** çağrılır (`<partial name="_Badge" />`); arama yolu `ServiceRegistrations`'ta.
7. Sayı/tarih biçimi her makinede `tr-TR` (istek kültürü); Türkçe harfler HTML'de sayısal koda çevrilmez (D74).
8. **Marka (F7, D83):** görünen ad, açıklama ve slogan yalnız `Branding/ProductBrand.cs`'ten okunur (kenar çubuğu, üst bar, `<title>`). Teknik adlar değişmez; marka işareti F6'nın D-B simgesi (nihai logo kullanıcı kararı).

## 7. Tasarımdan bilinçli farklar (F6)

| Tasarımda | Uygulamada | Neden |
|---|---|---|
| "Hakan Yılmaz" fotoğraflı profil + açılır menü | "Yerel kullanıcı · Görüntüleme erişimi" (baş harf) | Kimlik doğrulama yok; kişi uydurulmaz; dış görsel yüklenmez |
| Kırmızı noktalı bildirim zili | Zil, pasif, nokta yok | Bildirim özelliği yok |
| Arama kutusu + ⌘K | Pasif, "Yakında" | Genel arama yok; sipariş araması Sipariş Yönetimi ekranında (F8, §10.2) |
| "CANLI VERİ AKIŞI", "Son güncelleme: 5 dk önce", "2.450.000+" | Yok; faz rozeti ("Yakında") | Veri canlı değil, değerler uydurulmaz |
| "Big Data Engine v2.4 Telemetri" + yanıp sönen nokta | **Gerçek API bağlantı durumu** (Sistem Durumu'na bağlantı) | Sahte telemetri yerine çalışan bilgi |
| "Menü" etiketi `text-outline` (#94a3b8, 2,6:1) | `text-on-surface-variant` (#64748b, 4,8:1) | WCAG AA kontrast (D72) |
| Kaydırma çubukları gizli (`::-webkit-scrollbar{display:none}`) | Görünür | Erişilebilirlik |
| Yalnız masaüstü | < 1024 px mobil çekmece, "İçeriğe geç", odak çerçevesi | X-DES2, erişilebilirlik |
| S-B: kartsız başlık, mini grafikli karşılaştırmalı KPI | D-B başlık kartı ve KPI kartı | Tek token/bileşen seti (D-B); karşılaştırmalı KPI F9 |

## 8. Genel Bakış (F7 · 04.12.2026)

### 8.1 Yerleşim (D-B sırası)

```
_PageHeader + <vc:global-filter-bar>   hazır aralıklar · Özel Aralık (iki tarih) · Raporu Dışa Aktar [pasif, D116]
_DataNotice                            "Sentetik veri seti: 30.11.2026 tarihine kadar." · "Bugün" açıklaması · seçili aralık · uyarılar
KPI ×4  (sm: 2 sütun · xl: 4 sütun)    Toplam Sipariş · Toplam Ciro · Toplam Müşteri · Ortalama Sepet Tutarı (AOV)
_ChartContainer                        12 aylık trend: ciro çubuk (sol eksen) + sipariş çizgi (sağ eksen)
xl: 2 sütun                            _RankingList (ilk 10 kategori) · _CityGrid (ilk 10 il)
xl: 12 sütun (4 + 8)                   _StatusDonut · _TableContainer (ilk 10 ürün)
```

### 8.2 Tarih filtresi (D84)

- Tek sözleşme, adres çubuğunda: `?range=today|7d|30d|90d|365d|ytd|all|custom&start=yyyy-MM-dd&end=yyyy-MM-dd`; varsayılan `ytd`.
- Hazır aralıklar **verinin son gününe** göre (`data-coverage` → 30.11.2026), takvimin bugününe göre değil: "Bugün" = 30.11.2026, "Bu Yıl (YTD)" = 01.01–30.11.2026, "Tüm Veri" = 01.12.2023–30.11.2026. Ekranda açıkça yazılır.
- Özel aralık **hiç değiştirilmez**; kapsam dışına taşıyorsa uyarı yazılır, boşsa bölümler "Boş" durumuna geçer. Ters/eksik/> 1.100 gün → `_DataNotice`'te hata, API'ye gidilmez.
- Kapsam okunamazsa (API kapalı) hazır aralıklar hesaplanamaz; sayfa açılır, notta sebep yazar.

### 8.3 Bölüm durumları (D91)

Her bölüm (`data-zn-section data-state="…"`) kendi durumunu taşır; biri düşerse diğerleri gösterilir.

| Durum | Ne zaman | Görünüm |
|---|---|---|
| `Ready` | 200 ve veri var | Değerler, grafik |
| `Loading` | Filtre bağlantısı/formu tıklandı, yeni sayfa gelene kadar | `aria-busy="true"` → `_SectionLoading` örtüsü ("Yükleniyor…"); `pageshow` sıfırlar |
| `Empty` | 200, sonuç boş | "Sonuç yok" — **0 yazılmaz** |
| `Error` | 400/500/okunamayan gövde | "Veri alınamadı" — ayrıntı yok |
| `Unavailable` | API'ye ya da veritabanına ulaşılamadı (bağlantı yok, 503) | "Bağlantı yok" |
| `Timeout` | HttpClient zaman aşımı ya da 504 | "Zaman aşımı" — daha kısa aralık önerilir |

**Gerçek sıfır ≠ veri yok:** durum dağılımında sipariş varken 0 olan durum `0 · %0,00` yazılır; aralıkta hiç sipariş yoksa bölüm `Empty` olur.

### 8.4 KPI kartları (D86, D88)

- Değişim yüzdesi **yalnız gerçek önceki dönem varsa**: aynı uzunlukta, hemen önceki aralık; seçim ve önceki dönem ikisi de kapsam içinde, önceki değer 0 değil. Aksi hâlde kartta oran **hiç yazılmaz**; veri notu sebebini söyler ("Önceki eşit dönem veri kapsamının dışında kaldığı için değişim oranı gösterilmiyor."). Oranın üstünde hangi dönemle karşılaştırıldığı yazar.
- Kart altlıkları gerçek veriden: Toplam Sipariş → teslim edilen · Toplam Ciro → günlük ortalama (kapsam içindeki günler) · Toplam Müşteri → tekrar alışveriş oranı · AOV → ciroya giren sipariş. Ciroya giren sipariş yoksa AOV `Empty` (tanımsız, 0 yazılmaz).

### 8.5 Grafikler (Chart.js, `chart-setup.js`)

- Yapılandırma C#'ta (`DashboardViewModelFactory`) üretilir → `data-zn-chart` niteliği. Özel `zn` anahtarı (`trend` · `donut`) yalnız biçimleyiciyi seçer ve grafik kurulmadan silinir.
- Trend: seçili aralık dışındaki aylar soluk; kısmi ay `*` ile; eksen `₺M` / `₺B`; araç ipucunda ciro + sipariş.
- Halka: renkler `ComponentStyles.ForStatusChart` (rozetlerle aynı aile); araç ipucunda adet + pay; merkezde toplam sipariş.

### 8.6 Tasarımdan bilinçli farklar (F7)

| Tasarımda | Uygulamada | Neden |
|---|---|---|
| Ürün tablosunda "Durum / Stokta" | "Ciro Payı" | Şemada stok yok; uydurulmaz (D89) |
| "Tüm Listeyi Gör" bağlantıları | Yok | Hedef ekran yok; ölü bağlantı konmaz |
| "Harita Detayı" düğmesi | Pasif + "Pasif" rozeti | Harita yok (D92) |
| "Raporu Dışa Aktar" | **Pasif** (D116) | CSV yalnız Sipariş Yönetimi'nde, filtrelenmiş sipariş listesi için (F8); Genel Bakış'ın toplu raporu için dışa aktarma yok |
| Veri notu şeridi, bölüm yükleniyor örtüsü | Eklendi | Tarih bağlamı (D84) ve durum (D91) Stitch'te yok |
| Durum halkası SVG | Chart.js halkası | Case gereği Chart.js |
| KPI altlıkları ("+12% geçen aya göre" vb.) | Gerçek önceki dönem ve gerçek oranlar | Sahte veri yok (D71, D86) |

## 9. Hareket sistemi (F7.1 · 04.12.2026)

Kaynak dokümanlar: [design/DESIGN_SYSTEM.md](design/DESIGN_SYSTEM.md) · [design/MOTION_SYSTEM.md](design/MOTION_SYSTEM.md) · [design/COMPONENT_STANDARDS.md](design/COMPONENT_STANDARDS.md) · [design/ACCESSIBILITY_GUIDE.md](design/ACCESSIBILITY_GUIDE.md). Kararlar D93–D104.

### 9.1 Dosyalar ve derleme

- `Styles/motion/*.css` (4 dosya) `Styles/app.css` başında `@import`; csproj'un Tailwind girdisi `Styles\**\*.css` (motion dosyası değişince de derler). Derlenmiş `app.css`'te `@import` kalmaz (testli).
- `wwwroot/js/motion/*.js` (motor + 4 modül) `_Layout`'ta sabit sırayla, `app.js` en son. Grafikli sayfalar `chart-setup.js`'i sonra ekler; o da modül olarak kaydolur.
- Yeni npm/CDN/NuGet yok; animasyonlar CSS + Web Animations API + Chart.js'in kendi animasyonu.

### 9.2 Ekranlara uygulananlar

| Alan | F7.1 |
|---|---|
| Kabuk | Kenar çubuğu **kompakt modu** (≥ 1024 px, 256 → 76 px, ipuçları, tercih çerezde) · aktif menü göstergesi (sayfa geçişinde kayar) · üst çubukta **hareketi azalt** düğmesi · 2 px üst ilerleme çizgisi |
| Sayfa | View Transitions (aşamalı) · bölümlerin sıralı girişi · aynı sayfada (filtre) kısa tazelenme · içerik `max-w-[1920px]`, bölüm aralığı `gap-5` |
| Genel Bakış | KPI sayaçları (önceki gerçek değerden) · değişim rozeti sayaç sonunda · grafik büyüme/yükselme/halka · lejant düğmeleri · sıralama çubukları soldan büyür · **390 px eksen başlığı çakışması giderildi** (< 520 px tuvalde başlık gizli) |
| Filtre | Tıklamada hap "seçiliyor", ilerleme çizgisi, bütün bölümler meşgul (örtü 120 ms gecikmeli); klavyeyle ← → Home End; tarih açılır menüsü animasyonlu, Esc ile kapanır |
| Durumlar | Durum ikonu girişi, hata türlerinde tek seferlik dürtme + **"Tekrar dene"**; Boş durumda yok |
| Kartlar / tablo | Statik kart yükselmez; tıklanabilir kart (API durumu) yükselir · tablo satırları (ilk 12) sıralı · seçili satır ve sıralama ikonu stilleri **F8'de Sipariş Yönetimi tablosunda kullanılıyor** |
| Katalog (`/Components`, Dev) | Modal ve akordeon örnekleri eklendi; çekmece animasyonlu |

### 9.3 Doğrulama

Gerçek Chrome: [ui/f7.1/visual-validation-report.md](ui/f7.1/visual-validation-report.md) (75/75 + API kapalı 9/9, 5 ekran kaydı) · ölçüm: [performance.md](performance.md) §13 · .NET: `WebUI/MotionSystemTests.cs` (51).

## 10. Sipariş Yönetimi (F8 · 04.12.2026)

Kararlar: [decisions.md](decisions.md) D105–D116 · uçlar: [api.md](api.md) §2.12–2.14 · ölçüm: [performance.md](performance.md) §14 · kanıt: [ui/f8/](ui/f8/).

### 10.1 Dosyalar

| Dosya | Görev |
|---|---|
| `Controllers/AnalyticsPagesControllers.cs` → `OrdersController` | `Index` (liste) · `Detail/{id}` (çekmece parçası ya da tam sayfa) · `Export` (CSV vekili) |
| `Models/Orders/OrdersQuery.cs` | URL ↔ filtre sözleşmesi: ayrıştırma, doğrulama, rota değerleri, API sorgusu (kültürden bağımsız) |
| `Models/Orders/OrdersViewModelFactory.cs` · `OrdersViewModels.cs` | Durumlar (hazır · boş · geçersiz · reddedildi · erişilemiyor · zaman aşımı), çipler, sayfalama penceresi |
| `Models/Orders/OrderText.cs` | Durum, ödeme, segment adları — **CSV ile aynı kelimeler** (test) |
| `Models/Orders/TurkishCities.cs` | 81 il, sabit liste (D110); `dbo.Cities` ile eşitliği entegrasyon testinde |
| `Views/Orders/` (6 dosya) | `Index` · `_OrdersFilter` · `_OrdersTable` · `_OrderDetail` · `_OrderDetailSkeleton` · `Detail` (JS'siz tam sayfa) |
| `wwwroot/js/orders/orders-explorer.js` | Otomatik gönderme, çekmece yükleme, önbellek ve yarış koruması; yalnız `M.register` / `M.bind` |

### 10.2 URL sözleşmesi (D115)

`/Orders?range|start&end&city&status&q&min&max&sort&dir&page&size`. Varsayılan değerler URL'ye yazılmaz (`sort=date`, `dir=desc`, `size=50`, `page=1`).
Sayfa durumu yalnız URL'dedir: geri/ileri, yer imi ve yenileme aynı ekranı verir. Bozuk değer → filtre çubuğunda hata, **API çağrılmaz**.
Filtre değişince sayfa 1'e döner; sıralama ve sayfa boyutu bağlantıları mevcut filtreleri korur.

### 10.3 Etkileşim (D111)

| Öğe | Davranış |
|---|---|
| Tarih, il, durum seçimleri | 300 ms gecikmeyle form gönderilir |
| Arama, tutar kutuları | Yazarken **gönderilmez**; Enter ya da "Filtrele" |
| Çipler | Her biri yalnız kendi filtresini kaldıran bağlantı; "Filtreleri Temizle" (filtre yokken pasif) |
| Kolon başlıkları | Bağlantı + `aria-sort`; ilk tıklamada tarih ve tutar azalan, sipariş no ve müşteri artan; ikinci tıklama yönü çevirir |
| Sayfalama | `1 … 3 4 5 … 20` penceresi; boyut 25/50/100 |
| Özet kartları | Toplam sipariş · "Filtrelenen Hacim" (bütün durumlar, **ciro değil**) · ortalama · Başarılı Tamamlanma Oranı (R11) |

### 10.4 Detay çekmecesi

Satır tıklanınca (ya da Enter) `Detail/{id}` `X-ZN-Fragment: 1` başlığıyla istenir, gelen HTML `DOMParser` ile ayrıştırılıp yerleştirilir (`innerHTML` ile betik çalıştırılmaz).
Durumlar: yükleniyor (iskelet) · hazır · bulunamadı (404) · erişilemiyor · zaman aşımı (10 sn) — hata durumlarında "Tekrar dene".
Yüklenen detaylar sayfa boyunca önbellekte; hızlı ardışık tıklamada yalnız son isteğin yanıtı yazılır. Odak tuzağı, Esc ve kapanınca odağın satıra dönmesi F7.1 çekmece modülünden.
JavaScript kapalıyken satır bağlantısı tam sayfa `Detail` görünümünü açar.

### 10.5 CSV

"Raporu Dışa Aktar (CSV)" bağlantısı (üst filtre çubuğunda) mevcut filtre ve sıralamayla `Orders/Export`'a gider (sayfa parametresi yok); WebUI API yanıtını akıtarak iletir. Toplam 10.000'i aşıyorsa bağlantının açıklaması geçerli sıralamaya göre ilk 10.000 satırın indirileceğini söyler.
Hata → liste sayfasına `exportError=limit|invalid|unavailable|timeout|error` ile döner; bilinmeyen kod yok sayılır.

### 10.6 Tasarımdan bilinçli farklar (F8)

| Tasarımda | Uygulamada | Neden |
|---|---|---|
| Durum geçmişi zaman çizelgesi (kargo firması, takip no) | Yalnız sipariş, kargo ve teslim zaman damgaları | Şemada yok; uydurulmaz |
| "Fatura / Rapor İndir (PDF)" | Yok | Kapsam dışı; yalnız CSV (Excel de yok) |
