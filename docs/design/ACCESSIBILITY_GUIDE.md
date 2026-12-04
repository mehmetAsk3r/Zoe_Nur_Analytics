# Erişilebilirlik rehberi (WCAG 2.1 AA hedefi)

Bu rehber ne yapıldığını ve **nasıl doğrulandığını** yazar. Otomatik doğrulama: gerçek Chrome
([`tools/browser-validation/f71_motion_validation.py`](../../tools/browser-validation/f71_motion_validation.py), sonuç
[ui/f7.1/browser-validation.json](../ui/f7.1/browser-validation.json)) + .NET testleri (`WebUI/MotionSystemTests.cs`).
**Gerçek ekran okuyucuyla (NVDA/VoiceOver) dinlenmedi** — bu bir sınırdır.

## 1. Hareket (WCAG 2.3.3, 2.2.2)

| Kural | Uygulama | Kanıt |
|---|---|---|
| Sistem "hareketi azalt" | `prefers-reduced-motion: reduce` → bütün animasyon/geçişler ~0, sayfa geçişi kapalı, sayaç ve grafik hemen son hâl | B10: süren animasyon 0, opaklık 1, grafik `animation:false` |
| Uygulama içi tercih | Üst çubuk düğmesi (`aria-pressed`), çerez + sunucu sınıfı → ilk çizimden itibaren | B10 (kullanıcı) + `CookiePreferences_AreAppliedServerSide_OnFirstPaint` |
| 5 sn'den uzun hareket yok | Sonsuz döngü yalnız yükleniyor göstergelerinde (iş bitince kalkar) | Kod incelemesi + B12 (katman açık kalmıyor) |
| Yanıp sönme yok | Saniyede 3'ten fazla parlama yok | Tasarım |

## 2. Ekran okuyucu

- **KPI sayacı:** görünen sayı `aria-hidden="true"`; gerçek değer bitişikteki `sr-only` metinde — ara kareler okunmaz.
- **Yükleniyor:** bölüm `aria-busy="true"`; sunucu çizimi asla meşgul değildir.
- **Kompakt kenar çubuğu:** menü adları görsel olarak gizlenir (`sr-only` kuralları), okunur; düğmenin `aria-expanded`, `aria-label` değeri **sunucudan** gelir.
- **Durumlar:** hata/boş metinleri görünür metindir; ikonlar `aria-hidden`.
- **Grafik:** veriler sayfada liste/tablo olarak da bulunur (kategori, il, durum açıklamaları); lejant düğmeleri `aria-pressed`.

## 3. Klavye (WCAG 2.1.1, 2.4.3, 2.4.7)

| Yer | Tuşlar | Kanıt |
|---|---|---|
| Sayfa | "İçeriğe geç" bağlantısı (ilk Tab) | F6 |
| Filtre hapları | ← → Home End (odak taşınır), Enter gider | B13 |
| Açılır menü | Enter/Space açar, Esc kapatır → odak `summary` | B13 |
| Çekmece / modal / mobil menü | Odak içeri girer, Tab döner (tuzak), Esc kapatır, odak açan düğmeye döner | B8, B15 |
| Odak halkası | `outline: 2px solid #2563eb` (`:focus-visible`) — hap, lejant, tıklanabilir kart | B13 (`solid`) |

## 4. Kontrast (WCAG 1.4.3)

Her doğrulamada görünür metnin tamamı ölçülür (gerçek arka plan karışımıyla). F7.1 sonrası **5 çözünürlük × 4 sayfa + API kapalı: 0 ihlal**.
Sayaç ara değerleri de ölçülür (görsel olarak okunurlar). Yeni gri ton seçerken: beyazda `#64748b` (4,8:1), gri zeminde `#475569`.

## 5. Yerleşim kararlılığı (WCAG 2.5.x dolaylı; CLS)

Material Symbols ikon kutusu 1em × 1em sabit; grafik tuvali sabit kaplı. CLS 0,34 → **0** (ölçüm: [performance.md](../performance.md) §13).

## 6. Yeni ekran kontrol listesi

- [ ] Değer yalnız Ready'de; sayaç `aria-hidden` + `sr-only` ikilisiyle.
- [ ] Her etkileşimli öğe `<a>`/`<button>`/`<summary>`; `div` tıklaması yok.
- [ ] Diyalog: `_Drawer`/`_Modal` (kendi odak tuzağını yazma).
- [ ] Tablo: `th scope`, sıralamada `aria-sort`, seçimde `aria-selected`.
- [ ] Hareketi azalt açıkken sayfayı gez: her şey anında ve tam görünmeli.
- [ ] Doğrulama betiği: kontrast 0, taşma 0, konsol hatası 0.
