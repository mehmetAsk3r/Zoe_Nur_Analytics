# F7.1 — Gerçek tarayıcı ve görsel doğrulama raporu (04.12.2026)

**Ortam:** Chrome 158.0.8127.107 (Playwright `channel="chrome"`, tarayıcı indirilmedi) · gerçek süreçler: API `https://localhost:7110` + WebUI `https://localhost:7120` (Development) · canlı `ZoeNurAnalyticsDb` · şarjda (BatteryStatus 2).
**Betik:** [`tools/browser-validation/f71_motion_validation.py`](../../../tools/browser-validation/f71_motion_validation.py) — uygulamayı değiştirmez; yalnız GET, tıklama, klavye, fare, çerez.
**Ham sonuç:** [browser-validation.json](browser-validation.json) (75/75) · [browser-validation-apidown.json](browser-validation-apidown.json) (9/9).

> Kontroller ölçüm değeriyle birlikte JSON'a yazılır; başarısız kontrol gizlenmez. Aşağıdaki "ilk koşu" satırları
> doğrulamanın **yakaladığı ve düzeltilen** gerçek hatalardır.

## 1. Ekran kayıtları (gerçek, Playwright `record_video_dir`)

| Dosya | İçerik |
|---|---|
| [recordings/01-acilis-sayac-filtre-grafik.webm](recordings/01-acilis-sayac-filtre-grafik.webm) | YTD açılışı → sıralı giriş → KPI sayaçları → "Son 30 Gün" (hap + ilerleme çizgisi + meşgul) → önceki değerden sayım → lejant gizle/göster → ipucu |
| [recordings/02-sayfa-gecisi-geri-ileri-hizli-filtre.webm](recordings/02-sayfa-gecisi-geri-ileri-hizli-filtre.webm) | Menüden Sipariş Yönetimi (View Transition) → geri → ileri → geri → 4 filtreye 45 ms arayla tıklama |
| [recordings/03-kenar-cubugu-daralt-genislet.webm](recordings/03-kenar-cubugu-daralt-genislet.webm) | 1280 px: daralt → ipucu → yeniden yükle (tercih korunur) → genişlet |
| [recordings/04-mobil-menu-390.webm](recordings/04-mobil-menu-390.webm) | 390 px: menü aç → Esc → kapanırken yeniden aç → Esc |
| [recordings/05-api-kapali-tekrar-dene.webm](recordings/05-api-kapali-tekrar-dene.webm) | API kapalı: "Bağlantı yok" durumları, ikon girişi, "Tekrar dene" |

## 2. Beş çözünürlük × dört sayfa (Genel Bakış · Sipariş · Satış Analitiği · Sistem Durumu)

| Çözünürlük | Taşma | Kontrast ihlali | Genel Bakış | Sayaç son metni = sunucu | Grafik | CLS (4 sayfa) | Uzun görev | Açılış animasyonu biter (ms, gezinmeden itibaren) |
|---|---|---|---|---|---|---|---|---|
| 1920×1080 | 0 | 0 | 9/9 Ready | ✅ 5/5 | 2 tuval, 2 nesne | 0 · 0 · 0 · 0 | 0 | 1.621 / 539 / 679 / 449 |
| 1440×900 | 0 | 0 | 9/9 Ready | ✅ | 2 / 2 | 0 | 0 | 1.600 / 523 / 675 / 447 |
| 1024×768 | 0 | 0 | 9/9 Ready | ✅ | 2 / 2 | 0 | 0 | 1.599 / 522 / 670 / 452 |
| 768×1024 | 0 | 0 | 9/9 Ready | ✅ | 2 / 2 | 0 | 0 | 1.727 / 534 / 674 / 448 |
| 390×844 | 0 | 0 | 9/9 Ready | ✅ | 2 / 2 · **eksen başlığı gizli** (tuval 266 px) | 0 | 0 | 1.529 / 534 / 576 / 426 |

Görüntüler: `screenshots/<çözünürlük>-<sayfa>.png` (20 dosya). F7'deki **390 px eksen başlığı çakışması** giderildi: tuval 520 px'ten darsa eksen başlıkları gizlenir, birimler lejantta kalır ([390x844-dashboard.png](screenshots/390x844-dashboard.png)).

## 3. Etkileşim senaryoları (1440×900, aksi yazılmadıkça)

| # | Senaryo | Ölçülen | Sonuç |
|---|---|---|---|
| B1 | Açılış | İlk karede bölüm opaklıkları `[0.77, 0, 1, 0, 0, 0]` (sırayla giriyor) · animasyonlar FCP'den **1.156 ms** sonra bitiyor (video kaydı açıkken) | ✅ |
| B2 | KPI sayacı | 16 ms arayla örnek: 41 farklı ara değer, artan, hepsi `tr-TR` (`153.746 → … → 628.973`), son kare = sunucu metni · biçimler: `671.898` · `₺7.515.908.889` · `₺12.575,41` · `₺-1.234,50` · `%22,38` · `0` | ✅ |
| B3 | Filtre "Son 30 Gün" | Tıklama anında: hap "seçiliyor" ✓, üst ilerleme çizgisi ✓, **9/9 bölüm `aria-busy`** · yeni sayfa `zn-same-page` (sıralı giriş yerine tazelenme) · sayaç **önceki gerçek değerden** (628.973 → ilk kare 501.718 → 106.246) · son değerler sunucuyla aynı | ✅ |
| B4 | Grafik | Halka verisi = sunucu yapılandırması (geçiş sonrası) · Chart.js nesnesi 2 (birikmiyor) · lejant düğmesi seriyi gizler/gösterir (`aria-pressed`) · fareyle ipucu görünür | ✅ |
| B5 | Sayfa geçişi | `pagereveal.viewTransition` var (View Transitions çalıştı) · aktif menü göstergesi yeni sayfada | ✅ |
| B6 | Kenar çubuğu (1280) | 256 → **76 px**, içerik dolgusu 76 px, çerez `zn-sidebar=compact`, `aria-expanded=false` · menü adları ekran okuyucuda kalıyor · ipucu fareyle görünür ("Satış Analitiği") · **yeniden yüklemede ilk çizimde** `zn-sidebar-compact` (sunucu) · genişlet → 256 | ✅ |
| B7 | Kartlar | Statik KPI kartı: dönüşüm yok, imleç `auto` · tıklanabilir API kartı: **−2 px** yükselme | ✅ |
| B8 | Mobil menü (390) | Ara karede `translateX(−96,8 px)` (kayıyor) → `open`, odak içeride, `aria-expanded=true` · Esc → `closing` → `closed`, odak açan düğmeye döndü · kapanırken yeniden aç → tutarlı `open` | ✅ |
| B9 | API kapalı | 200 · 9/9 Unavailable · **sayaç 0** (sahte sayı animasyonu yok) · ikon girişi + tek seferlik `zn-nudge` · 5 "Tekrar dene"; tıklanınca dönen ikon + 9 bölüm meşgul + yeniden istek · kontrast 0 | ✅ |
| B10 | Hareketi azalt | **Sistem** (`prefers-reduced-motion`): süren animasyon 0, opaklık hepsi 1, sayaçlar hemen son değer, grafik `animation:false`, düğme pasif · **Kullanıcı düğmesi**: sınıf + `aria-pressed=true` + çerez; sonraki sayfada sunucudan geliyor; geri açılıyor | ✅ |
| B11 | Hızlı ardışık filtre | 4 filtre, 45 ms arayla → aktif "Son 365 Gün"; ekrandaki 5 değer **doğrudan yüklemeyle birebir** (710.328 · ₺10.333.586.302 · 70.885 · ₺16.271,42) | ✅ |
| B12 | Geri / ileri | Geri → `/`, yükleniyor katmanı kalmıyor (0) · ileri → `/Orders` | ✅ |
| B13 | Klavye | Hap şeridinde → / Home, odak halkası `solid` · tarih seçici: Enter açar, Esc kapatır, odak `SUMMARY`'ye döner | ✅ |
| B14 | Dinleyici/temizlik | `init()` iki kez: 17 → 17 · `teardown()`: 0 · yeniden `init()`: **17** · `renderAll()` iki kez: Chart.js nesnesi 2 | ✅ |
| B15 | Katalog (Dev) | Modal: ölçek+solma, odak içeride, Esc → odak düğmeye · çekmece sağdan, arka plana tıklama kapatır · **açık çekmece kenar çubuğunun üstünde** · akordeon yükseklik geçişli (64 → 76 px) | ✅ |
| — | Ağ ve konsol | Konsol hatası 0 · JS hatası 0 · dış istek 0 · tarayıcıdan API'ye istek 0 | ✅ |

## 4. Doğrulamanın yakaladığı hatalar (ilk koşular → düzeltildi → yeniden 75/75)

| Bulgu | Neden | Düzeltme |
|---|---|---|
| **Açık çekmece masaüstünde kenar çubuğunun ALTINDA** (arka plana tıklama kenar çubuğuna gidiyordu) | `<main>`'e verilen `view-transition-name` ve giriş animasyonları yığılma bağlamı açar; sayfa içindeki `z-[70]` çekmece o bağlamın dışına çıkamaz | `motion-interactions.js`: açılırken çekmece `<body>`'ye taşınır (bir kez; dinleyiciler document düzeyinde) · B15'e kalıcı kontrol |
| `teardown → init` sonrası 17 yerine **13** dinleyici | `chart-setup.js` ve `app.js` doğrudan `M.bind` yapıyordu; `init()` yalnız kayıtlı modülleri yeniden kurar | İkisi de `M.register(...)` + `M.init()` · .NET testi kuralı koruyor |
| Kenar çubuğu düğmesi kompakt çerezle **`aria-expanded="true"`** ve "Daralt" çiziliyordu (JS düzeltene kadar yanlış) | Düğme durumu yalnız JS'teydi | `_Sidebar.cshtml` durumu `ShellPreferences`'tan yazıyor · .NET testi |

Performans ölçümünün yakaladığı iki bulgu (ilk boyamadan önce zorlanan yerleşim, grafik çiziminin ilk boyamayla aynı görevde olması) [performance.md](../../performance.md) §13'te.

## 5. Statik görüntüler

`screenshots/`: 20 çözünürlük görüntüsü + `b1-acilis-son` · `b3-filtre-son-30-gun` · `b6-kenar-cubugu-kompakt-1280` · `b6-kompakt-ipucu` · `b8-mobil-menu-acik-390` · `b9-api-kapali-1440` · `b10-hareketi-azalt-sistem` · `b15-modal` · `b15-cekmece`.

## 6. Sınırlar

- Kayıtlar başsız Chrome'dan (sanal ekran, 25 fps video); animasyon akıcılığının ölçüsü değildir — kare süresi ayrı ölçüldü (performance.md §13.4).
- Gerçek ekran okuyucu (NVDA/VoiceOver) ile dinlenmedi; erişilebilirlik ARIA/odak/klavye düzeyinde otomatik doğrulandı.
- Safari/Firefox denenmedi. View Transitions desteklemeyen tarayıcıda sayfa normal gezinir (aşamalı iyileştirme); bu durum yalnız kodla, tarayıcıda değil, güvenceye alındı.
