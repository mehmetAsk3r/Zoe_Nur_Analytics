# Zonurix Motion System (F7.1)

Uygulamanın **tek** hareket altyapısı. Yeni ekran ve bileşen burada tanımlı token, sınıf ve `data-zn-*` özniteliklerini kullanır;
sayfaya özel animasyon kodu, sabit süre (`300ms`) ya da kendi `addEventListener`'ı yazılmaz ([AGENTS.md](../../AGENTS.md) §13).

İlke: **içerik animasyona bağlı değildir.** JS kapalı, hareket azaltılmış ya da animasyon yarıda kalmış olsa da her sayı,
her satır ve her grafik verisi sunucunun yazdığı son hâliyle görünür. Hareket yalnız *nasıl* göründüğünü değiştirir.

## 1. Dosyalar

| Katman | Dosya | Sorumluluk |
|---|---|---|
| Token | `Styles/motion/motion-tokens.css` | Süre, eğri, mesafe, ölçek, gölge, kenar çubuğu genişliği — **tek kaynak** |
| Yardımcı | `Styles/motion/motion-utilities.css` | `@keyframes`, sıralı giriş (`zn-stagger`), `zn-press`, `zn-card`, `zn-card-interactive`, `zn-skeleton` |
| Bileşen | `Styles/motion/motion-components.css` | §0 ikon kutusu · §1 kenar çubuğu · §2 menü göstergesi · §3 ilerleme · §4 filtre hapı · §5 yükleniyor · §6 sayaç · §7 durum ikonu/tekrar dene · §8 çekmece/modal · §9 açılır menü/akordeon · §10 tablo · §11 grafik/çubuk · §12 sayfa geçişi |
| Erişilebilirlik | `Styles/motion/motion-accessibility.css` | Hareketi azalt (sistem + kullanıcı), hafif mod, mobil, odak halkaları |
| Motor | `wwwroot/js/motion/motion-engine.js` | `ZN.motion`: token okuma, hareketi azalt, anahtarlı dinleyici, WAAPI, izleme, modül kaydı, temizlik |
| Modüller | `motion-navigation.js` · `motion-counters.js` · `motion-loading.js` · `motion-interactions.js` | Kenar çubuğu/düğmeler/klavye · KPI sayaçları · yükleniyor/ilerleme · çekmece/modal/açılır menü |
| Grafik | `wwwroot/js/charts/chart-setup.js` | Chart.js varsayılanları token'lardan, geçişler, lejant, temizlik |
| Başlatıcı | `wwwroot/js/app.js` | `M.init()` (en son yüklenir) |

`app.css` dört dosyayı `@import` eder; Tailwind Standalone CLI içe alır (derlenmiş CSS'te `@import` kalmaz — test ediliyor).
Hareket CSS'i Tailwind `@layer` dışında olduğu için sınıflar silinmez (purge). Betik sırası `_Layout.cshtml`'de sabittir:
**motor → navigation → counters → loading → interactions → app.js**; grafikli sayfalar sonra `chart.umd.min.js` + `chart-setup.js` ekler.

## 2. Token'lar

| Token | Değer | Kullanım |
|---|---|---|
| `--zn-dur-instant` | 100 ms | Basma geri bildirimi, renk |
| `--zn-dur-fast` | 150 ms | Hover, açılır menü kapanışı, ipucu (Tailwind `transition` varsayılanı) |
| `--zn-dur-normal` | 250 ms | Kenar çubuğu, çekmece kapanışı, tazelenme |
| `--zn-dur-medium` | 350 ms | Bölüm girişi, çekmece açılışı, sayfa geçişi grubu |
| `--zn-dur-slow` | 500 ms | Hata geri bildirimi (nudge) |
| `--zn-dur-chart` | 750 ms | Grafik çizimi, sıralama çubukları |
| `--zn-dur-counter` | 750 ms | KPI sayacı |
| `--zn-stagger` / `--zn-stagger-section` | 50 / 70 ms | Grup içi / bölümler arası gecikme |
| `--zn-loading-delay` | 120 ms | Yükleniyor örtüsü bu süreden kısa isteklerde görünmez (titreme yok) |
| `--zn-count-guard` | 1.200 ms | JS gelmezse sayaç değeri en geç bu sürede görünür |
| `--zn-ease-standard` | `cubic-bezier(0.2,0,0,1)` | Genel |
| `--zn-ease-enter` | `cubic-bezier(0.05,0.7,0.1,1)` | Giriş (yavaşlayarak durur) |
| `--zn-ease-exit` | `cubic-bezier(0.3,0,0.8,0.15)` | Çıkış (hızlanarak gider) |
| `--zn-ease-pop` | `cubic-bezier(0.34,1.36,0.64,1)` | İkon, sayfa numarası (hafif sekme) |
| `--zn-shift-sm/-/-lg` · `--zn-scale-*` · `--zn-blur` · `--zn-hover-lift` | 4/8/16 px · 0,96–0,98 · 6 px · −2 px | Mesafe ve ölçek |

**Tailwind:** `tailwind.config.js` `transitionDuration.DEFAULT = var(--zn-dur-fast)`, `transitionTimingFunction.DEFAULT = var(--zn-ease-standard)`
ve `duration-zn-*` / `ease-zn-*` yardımcıları. **JS:** `ZN.motion.ms('dur-medium')`, `ZN.motion.ease('ease-enter')` → hesaplanmış stilden okur
(hareket azaltılmışsa ~0 döner). Chart.js süreleri de buradan gelir.

## 3. Bildirimsel API (data öznitelikleri ve sınıflar)

| Ne | Nasıl |
|---|---|
| Sıralı bölüm girişi | Kapsayıcıya `zn-stagger`; alt grup için `zn-stagger-inner` (ör. KPI satırı). İlk 10 bölüm/6 öğe sıralanır, sonrası birlikte |
| Bulanıklıktan netleşen giriş | Öğeye `data-zn-reveal="blur"` (grafik kartı, sayfa başlığı) |
| Tek öğe girişi | `zn-reveal` |
| Basma geri bildirimi | `zn-press` (düğme, bağlantı, hap) |
| Kart | Tıklanamayan: `zn-card` (yalnız gölge/kenar) · tıklanabilen: `zn-card-interactive` (−2 px yükselme, basma; dokunmatikte kapalı) |
| İskelet | `zn-skeleton` (parıltı) |
| KPI sayacı | `<span data-zn-count="1234.5" data-zn-count-format="int|currency0|currency2|percent|decimal" data-zn-count-key="orders" aria-hidden="true">SUNUCU METNİ</span><span class="sr-only">SUNUCU METNİ</span>` — değer **değişmez kültürde** (`CountAttributes.Number`) |
| Değişim rozeti | `data-zn-change` (sayaç bitimine doğru belirir) |
| Bölüm yükleniyor | Bölüme `data-zn-section` + `_SectionLoading` partial; `aria-busy="true"` olunca örtü 120 ms sonra görünür |
| Filtre bağlantısı | `data-zn-filter-link` (tıklamada ilerleme + bütün bölümler meşgul) · hap şeridi `data-zn-pill-nav` + `zn-pill` |
| Tekrar dene | `_StateMessage` Error/Unavailable/Timeout'ta kendiliğinden (`zn-retry`) |
| Çekmece / modal | `data-zn-drawer` + `role="dialog" aria-modal="true"` · panel `data-zn-panel="left|right|center"` · arka plan `zn-backdrop data-zn-drawer-close` · açan düğme `data-zn-drawer-open="id" aria-controls aria-expanded` |
| Açılır menü | `<details data-zn-dropdown>` + `<summary>` + `.zn-dropdown-panel` (+ `.zn-dropdown-chevron`) |
| Akordeon | `<details data-zn-accordion>` (yükseklik `::details-content` + `interpolate-size`) |
| Tablo | `<tbody data-zn-rows>` (ilk 12 satır sıralı; fazlası animasyonsuz) · seçili `aria-selected="true"` · sıralama `th[aria-sort]` + `.zn-sort-icon` · sayfa `zn-page-current` |
| Sıralama çubukları | Liste `data-zn-bars`, çubuk `zn-bar` (soldan büyür) |
| Grafik | `<canvas data-zn-chart="{kodlanmış JSON}">` `.zn-chart-canvas` kabının içinde (kayma yok) · lejant `zn-legend-btn data-zn-legend-for data-zn-dataset aria-pressed` |

## 4. JS motoru (`ZN.motion`)

| Üye | İş |
|---|---|
| `register(name, fn)` / `init()` / `teardown()` | Modül kaydı; `init` yalnız başlamamış modülü başlatır (iki kez çağrılabilir). **Her dinleyici bir modülün içinde bağlanır** → `teardown` hepsini söker, `init` hepsini geri kurar (tarayıcıda 17 → 0 → 17 ölçüldü) |
| `bind(key, target, type, fn)` / `unbind(key)` / `boundKeys()` | Anahtarlı `AbortController`; aynı anahtar ikinci kez bağlanmaz (birikme yok) |
| `animate(el, keyframes, opts)` / `track(handle)` / `cancelAll(finish)` / `settled()` | WAAPI sarmalayıcı; sürmekte olan animasyonları izler; `pagehide`'da son kareye getirir; `settled()` açılışın bittiği anı verir (ölçümde kullanılır) |
| `reduced()` · `systemReduced()` · `userReduced()` · `setReduced(bool)` | Hareketi azalt (sistem **veya** kullanıcı çerezi `zn-motion=reduce`) |
| `emit('zn:motionchange')` | Tercih değişince modüller (sayaç, grafik, düğmeler) uyum sağlar |
| Hafif mod | `navigator.hardwareConcurrency ≤ 2` ya da `saveData` → `zn-motion-lite` (bulanıklık yok, kısa gecikme) |

Diğer genel adlar (F6/F7 uyumlu): `ZN.drawer.open/close/state`, `ZN.setBusy`, `ZN.loading`, `ZN.counters.format/run/start/finishAll`,
`ZN.charts.render/renderAll/destroyAll/instances`, `ZN.navigation.toggleSidebar`.

## 5. Davranışlar

- **Sayfa geçişi:** `@view-transition { navigation: auto }` (aynı köken, çok sayfalı). Kenar çubuğu ve üst çubuk sabit kalır, `<main>` kısa çıkış + giriş; aktif menü göstergesi ve seçili hap aynı adla "kayar". Destekleyemeyen tarayıcıda sıradan gezinme. SPA yok; geri/ileri tarayıcınındır.
- **Aynı sayfa (filtre):** baş betiği `sessionStorage` `zn-last-path` ile aynı yolu tanır → `zn-same-page`: sıralı giriş yerine kısa tazelenme; sayaçlar **önceki gerçek değerden** (`zn-count:<yol>:<anahtar>`), grafikler aynı etiketlerse önceki veriden (`zn-chart:<yol>:<id>`) geçer.
- **Sayaç:** görünür olunca (IntersectionObserver'ın ilk bildirimi) 750 ms ease-out; ekran dışındaysa hemen son değer. Son kare **her zaman sunucunun metni**. Hata/Boş/Bağlantı yok durumlarında sayaç öznitelikleri hiç yazılmaz.
- **Grafik:** ilk boyamadan sonraki görevde çizilir; çubuk büyüme, çizgi sıfırdan yükselme, halka dönme+ölçek; eski nesne `destroy()`; dar tuvalde (< 520 px) eksen başlıkları gizlenir.
- **Filtre:** tıklama anında hap "seçiliyor", 2 px ilerleme çizgisi, bütün bölümlerde `aria-busy` (örtü 120 ms gecikmeli). Hızlı ardışık tıklamada tarayıcı önceki gezinmeyi iptal eder → son tıklama kazanır (ölçüldü). `pageshow` (geri/ileri önbelleği) bütün geri bildirimleri sıfırlar.

## 6. Hareketi azalt

1. **Sistem:** `@media (prefers-reduced-motion: reduce)` → token'lar ~0, bütün animasyon/geçişler 1 ms, `@view-transition { navigation: none }`. Kullanıcı düğmesi pasifleşir (sistem zaten azaltıyor).
2. **Kullanıcı:** üst çubuktaki düğme → çerez `zn-motion=reduce` → sunucu `<html class="zn-reduce-motion">` yazar (ilk çizimden itibaren); aynı kurallar.
Her iki yolda: sayaç hemen son değer, Chart.js `animation:false`, sıralı giriş yok, içerik opaklığı 1.

## 7. Yeni ekran eklerken

1. Bölümleri `<main>`'in `zn-stagger` kapsayıcısına koy; grafik kartına `data-zn-reveal="blur"`.
2. KPI → `KpiCardModel.CountValue/CountFormat/CountKey`; ham sayıyı JS'te biçimleme.
3. Tablo → `data-zn-rows`; sıralanabilir başlık → `aria-sort`.
4. Çekmece/modal → `_Drawer` / `_Modal` partial; kendi odak tuzağını yazma.
5. Yeni JS davranışı → `M.register('ad', fn)` içinde `M.bind('ad:olay', …)`; süre → `M.ms(...)`.
6. Tarayıcı doğrulamasını çalıştır: `python tools/browser-validation/f71_motion_validation.py live`.
