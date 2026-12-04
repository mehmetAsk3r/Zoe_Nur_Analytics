# Bileşen standartları (F7.1)

Her bileşen için **ne zaman, nasıl, hangi hareketle** kullanılacağı. Bileşen envanteri ve modeller: [frontend.md](../frontend.md) §6.
Hareket API'si: [MOTION_SYSTEM.md](MOTION_SYSTEM.md) §3. Bu standartlar F8 (Sipariş) ve F9 (Satış Analitiği) ekranları için **bağlayıcıdır** ([AGENTS.md](../../AGENTS.md) §13).

## Genel kurallar

1. **Durum önce:** her veri bölümü `ComponentState` taşır (Ready · Empty · Loading · Error · Unavailable · Timeout · Pending). Değer ve sayaç **yalnız Ready**'de.
2. **Tıklanabilirlik görünür ve dürüst:** tıklanan şey `<a>`/`<button>` + `zn-press` (+ kartsa `zn-card-interactive`); tıklanmayan kart `zn-card` — yükselmez, el imleci yok.
3. **Animasyon içerik taşımaz:** JS'siz sayfa aynı bilgiyi verir. Sayaç/grafik son karesi sunucu verisidir.
4. **Dinleyici yalnız motor üzerinden:** `M.register` + `M.bind`; `addEventListener` motor dışında yasak (testli).
5. **Sabit süre yazılmaz:** CSS'te `var(--zn-*)`, Tailwind'de `duration-zn-*`/varsayılan, JS'te `M.ms()`.
6. **Yeni bileşen → katalog:** `/Components` (yalnız Development) üzerinde bütün durumlarıyla gösterilir.

## Bileşenler

| Bileşen | Kullan | Hareket | Erişilebilirlik |
|---|---|---|---|
| **KPI kartı** `_KpiCard` | Tek sayı + değişim + alt satır | Sıralı giriş; `CountValue` verilirse sayaç (750 ms); rozet sayaç bitimine yakın belirir | Görünen sayı `aria-hidden`, gerçek değer `sr-only`; ara değerler okunmaz |
| **Grafik kabı** `_ChartContainer` | Chart.js grafiği | Bulanıklıktan netleşme; çubuk büyüme / çizgi yükselme / halka dönme; aynı sayfada önceki veriden geçiş | Lejant gerçek düğme (`aria-pressed`); en az bir seri açık kalır; veri tablo/liste olarak da sayfada |
| **Sıralama listesi** `_RankingList` | İlk N kategori | Çubuklar soldan büyür (`data-zn-bars`) | Yüzde metin olarak da yazılı |
| **Tablo** `_TableContainer` | Satır listesi | İlk 12 satır kısa sıralı giriş; hover rengi; seçili satır sol çizgi | `aria-selected`, `th[aria-sort]`, başlık `scope` |
| **Sayfalama** `_Pagination` | Sayfa numaraları | Basma; geçerli sayfa küçük "pop" | `aria-current="page"`; toplam bilinmiyorsa yazılmaz (TD12) |
| **Filtre hapı** `GlobalFilterBar` | Hazır tarih aralıkları | Tıklamada "seçiliyor", ilerleme çizgisi, bölümler meşgul; sayfa geçişinde seçili hap kayar | `aria-current`; ← → Home End ile gezinme |
| **Açılır menü** `<details data-zn-dropdown>` | Özel tarih aralığı vb. | Ölçek + solma açılış, hızlı kapanış; ok döner | Esc kapatır ve odağı `summary`'ye verir; dışarı tıklama kapatır |
| **Çekmece** `_Drawer` | Satır ayrıntısı (F8) | Sağdan kayma (350 ms giriş / 250 ms çıkış), arka plan solar | `role="dialog" aria-modal`, odak tuzağı, Esc, odağı açana geri verme, `aria-expanded` |
| **Modal** `_Modal` | Kısa onay/bilgi | Ortada ölçek + solma | Çekmeceyle aynı mekanizma |
| **Akordeon** `<details data-zn-accordion>` | Genişleyen ayrıntı | Yükseklik geçişi | Yerel `<details>`: klavye ve ekran okuyucu yerleşik |
| **Durum mesajı** `_StateMessage` | Boş/Hata/Bağlantı yok/Zaman aşımı/Yakında | İkon "pop"; hata türlerinde tek seferlik dürtme | Hata türlerinde "Tekrar dene" (aynı adres, gerçek istek) |
| **Bölüm yükleniyor** `_SectionLoading` | Her veri bölümünde | `aria-busy=true` olunca 120 ms sonra örtü | Örtü metni ekran okuyucuda "Yükleniyor" |
| **Kenar çubuğu** `_Sidebar` | Ana menü | Daralt/genişlet (genişlik 250 ms), aktif gösterge sayfa geçişinde kayar | Kompakt modda adlar `sr-only` + ipucu; düğme `aria-expanded` sunucudan |
| **Hareketi azalt düğmesi** `_TopNav` | Kullanıcı tercihi | — | `aria-pressed`; sistem tercihi varken pasif |

## Yapılmayacaklar

- Sayfaya özel `@keyframes` ya da `<style>` bloğu.
- Değeri JS'te üretmek/biçimlendirmek (sunucu `TrFormat` tek kaynak; sayaç yalnız ara kareleri çizer).
- Hata/Boş durumunda sayaç ya da "0'dan sayma".
- Tıklanmayan öğeye hover yükselmesi, el imleci, `zn-card-interactive`.
- Sonsuz dekoratif animasyon (parıltı/dönme yalnız yükleniyor anında).
- Çalışmayan özelliği çalışıyormuş gibi gösteren hareket (pasif öğe pasif görünür).
