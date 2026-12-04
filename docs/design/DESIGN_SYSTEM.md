# Zonurix Design System

Görsel dilin tek özeti. Kaynaklar: renk/yazı/köşe token'ları `src/ZoeNurAnalytics.WebUI/tailwind.config.js` (Stitch D-B'den birebir, D70);
hareket token'ları `Styles/motion/motion-tokens.css` ([MOTION_SYSTEM.md](MOTION_SYSTEM.md)); bileşenler [COMPONENT_STANDARDS.md](COMPONENT_STANDARDS.md);
erişilebilirlik [ACCESSIBILITY_GUIDE.md](ACCESSIBILITY_GUIDE.md). Derleme ve kütüphaneler [frontend.md](../frontend.md).

> Token değiştirmek tasarım kararıdır: önce [decisions.md](../decisions.md). Marka renkleri F7.1'de **değiştirilmedi**; logo kararı kullanıcıda (D83).

## 1. Renk

| Rol | Token | Değer | Kullanım |
|---|---|---|---|
| Ana | `primary` | `#0058be` | Aktif menü göstergesi, seçili hap metni, bağlantı, ilerleme çizgisi başı |
| Ana kap | `primary-container` | `#2563eb` | Birincil düğme, odak halkası |
| Üçüncül | `tertiary` | `#7c3aed` | İlerleme çizgisi sonu (gradyan), ciro vurgusu |
| Metin | `on-surface` / `on-surface-variant` | `#1e293b` / `#64748b` | Başlık-değer / açıklama (beyazda 4,8:1; gri zeminde `slate-600` — D72) |
| Yüzey | `surface` · `surface-container-lowest` · `surface-container` | `#f8fafc` · `#ffffff` · `#f1f5f9` | Sayfa · kart · hap şeridi |
| Çizgi | `outline-variant` | `#e2e8f0` | Kart kenarı, ayırıcı |
| Hata | `error` | `#ef4444` | Hata durumu |
| Durum | `ComponentStyles` (emerald/amber/rose/sky/slate) | — | Rozet, KPI vurgu şeridi; renk tek başına anlam taşımaz (ikon + metin) |

## 2. Tipografi

- Yazı tipi: **Plus Jakarta Sans** (yerel, değişken 200–800; `font-display: swap`; ön yükleme `_Layout`).
- İkon: **Material Symbols Outlined** (yerel woff2, `font-display: block`); kutu **1em × 1em** sabit — yüklenince yerleşim kaymaz (F7.1, CLS 0,34 → 0).
- Ölçek: sayfa başlığı `text-2xl/3xl font-bold` · bölüm başlığı `text-base/lg font-bold` · KPI değeri `text-2xl 2xl:text-3xl font-extrabold` + `tabular-nums` (sayaçta rakamlar zıplamaz) · yardımcı metin `text-xs`.
- Sayı/tarih: her zaman `tr-TR` (sunucu `TrFormat`, istemci `ZN.counters.format` aynı çıktıyı verir — testli).

## 3. Yerleşim ve boşluk

| Öğe | Değer |
|---|---|
| İçerik genişliği | `max-w-[1920px]`, ortada; yatay dolgu `px-4 sm:px-6 lg:px-8` |
| Bölüm aralığı | `gap-5` (F7.1'de `gap-6` → `gap-5`: 1440 px'te bir ekranda daha fazla içerik) |
| Kenar çubuğu | 256 px (`--zn-sidebar-w`) · kompakt 76 px (`--zn-sidebar-w-compact`) · yalnız ≥ 1024 px |
| Üst çubuk | 64 px, sabit, yarı saydam + bulanık; kenar çubuğuyla birlikte kayar |
| Kart | `rounded-2xl` (16 px), `border-outline-variant`, `shadow-sm`; iç dolgu `p-5`/`p-6` |
| Köşe | 6 / 8 / 12 / 16 px / tam (`rounded`, `lg`, `xl`, `2xl`, `full`) |
| Kırılımlar | 390 (mobil) · 768 (tablet) · 1024 (kenar çubuğu) · 1440 · 1920 — beşi her sürümde tarayıcıda doğrulanır |

## 4. Derinlik

| Seviye | Nerede |
|---|---|
| Düz | Bölüm içi satırlar |
| `shadow-sm` + kenar | Kartlar (`zn-card`: hover'da kenar biraz koyulaşır, **yükselmez**) |
| `--zn-shadow-hover` + −2 px | Yalnız **tıklanabilir** kartlar (`zn-card-interactive`) |
| `shadow-lg/2xl` | Açılır menü, çekmece, modal |
| z-sırası | içerik < açılır menü (30) < üst çubuk (40) < kenar çubuğu (50) < mobil menü (60) < çekmece (70) < modal (80) < ilerleme çizgisi (90) < "içeriğe geç" (100). Çekmece/modal açılırken `<body>`'ye taşınır (sayfa bağlamları onu gömemez) |

## 5. Hareket (özet)

Süreler 100–750 ms, eğriler `cubic-bezier`; giriş yavaşlayarak, çıkış hızlanarak. Ayrıntı [MOTION_SYSTEM.md](MOTION_SYSTEM.md).
Hareket **anlam taşır** (yeni içerik geldi, bir şey yükleniyor, bir şey açıldı); süs için hareket yok, sonsuz döngü yalnız yükleniyor göstergelerinde.

## 6. Durum dili

| Durum | Görünüm |
|---|---|
| Hazır | Değer + (varsa) değişim rozeti; sayaç bir kez sayar |
| Yükleniyor | İskelet (`zn-skeleton`) ya da bölüm örtüsü (120 ms gecikmeli, parıltı çubuğu + dönen ikon) |
| Boş | Nötr ikon + açıklama; **hata değildir**, "Tekrar dene" yok |
| Hata · Bağlantı yok · Zaman aşımı | Kendi ikonu, tek seferlik "dürtme", açıklama, **"Tekrar dene"**; sayı yazılmaz, sayaç yok |
| Pasif / Yakında | Gerçek `disabled` + `aria-disabled` + rozet (AGENTS §6.6) |
