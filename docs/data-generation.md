# Sentetik Veri Üretimi

> ⚠️ **Tüm veriler sentetiktir.** Kişi ve kurum adları, e-postalar ve adresler rastgele birleştirilmiş listelerden üretilir; gerçek bir kişi ya da kurumla eşleşmesi amaçlanmaz. Aşağıdaki oranlar **model varsayımıdır; gerçek Türkiye e-ticaret istatistiği değildir.** Şehir ağırlıklarında kullanılan nüfus değerleri yalnız göreli ağırlık için yuvarlanmış yaklaşık değerlerdir.

Script: [database/02_seed.sql](../database/02_seed.sql) · Kontroller: [database/07_consistency_checks.sql](../database/07_consistency_checks.sql) · Dağılım testleri: [database/tests/02_seed_integrity_tests.sql](../database/tests/02_seed_integrity_tests.sql) · Şema: [database-schema.md](database-schema.md) · Kararlar: [decisions.md](decisions.md) D31–D38

## 1. Parametreler ve kayıt

| Parametre | Ana veritabanı | Pilot (test veritabanı) |
|---|---|---|
| `SeedValue` | 20261201 | 20261201 |
| `AnchorDate` | 2026-12-01 (veri 2026-11-30 23:59:59'da biter) | 2026-12-01 |
| `MonthsCovered` | 36 (2023-12-01 → 2026-11-30) | 36 |
| `CustomerCount` / `ProductCount` / `OrderCount` | 100.000 / 5.000 / 2.000.000 | 5.000 / 500 / 90.000 |
| `BatchSize` | 250.000 | 20.000 |
| Script sürümü | `seed-1.0.0` | `seed-1.0.0` |

`AnchorDate` zorunlu bir parametredir ve **hiçbir zaman otomatik değişmez** (bugünün tarihi okunmaz; yalnız geleceğe ait olamaz). Her çalıştırma `dbo.SeedRuns`'a bir satır yazar: parametreler (`Notes`), durum, süre ve tablo başına satır sayıları.

**Aynı veri seti** = aynı `SeedValue` + `AnchorDate` + `MonthsCovered` + müşteri/ürün/sipariş sayıları + script sürümü. `BatchSize` veriyi **değiştirmez** (yalnız transaction boyunu belirler; F2'de kanıtlandı).

## 2. Mimari

- **Deterministik rastgelelik:** Her değer `SHA2_256(SeedValue | akış | anahtar)` özetinin 32 bitlik dilimlerinden türetilir (`NEWID`/`RAND` yok). Bir özet 8 bağımsız sayı verir.
- **Taşma koruması:** Ağırlıklı seçim yalnız tamsayıyla yapılır: `hedef = u × Toplam / 2³²` (`u < 2³²`). Script her ağırlık toplamının `2³¹`'in altında olduğunu denetler; böylece çarpım `bigint`'e sığar. Ondalık sayılar yalnız fiyat hesabında kullanılır ve sonuç `decimal(18,2)`'ye yuvarlanır.
- **Set tabanlı:** Cursor yok. Tek döngü **parti** döngüsüdür (2M sipariş → 8 parti).
- **Kronolojik kimlik:** Önce bütün siparişler için (müşteri, zaman) planı kurulur; `OrderId` = zamana göre sıra. Sipariş no `ZN-YYYY-NNNNNNN`.
- **Atomik parti:** Her parti, sipariş + kalem + ödemelerini **tek transaction**'da yazar; yarım sipariş oluşamaz. Kısıtlar hiçbir zaman devre dışı bırakılmaz.
- **Durum yönetimi:** Tablolar boşsa üretir. Aynı parametrelerle yarım kalmışsa **kaldığı partiden devam eder** (sonuç kesintisiz üretimle birebir aynıdır). Aynı parametrelerle tamamlanmışsa hiçbir şey yapmaz. Başka her durumda durur. **Veri otomatik silinmez.**
- **Koruma:** Yalnız `ZoeNurAnalyticsDb` / `ZoeNurAnalyticsTestDb`. Test veritabanında en fazla 200.000 sipariş.

## 3. Model varsayımları

### Coğrafya
- 81 il, plaka kodu = `CityId`. Ağırlık = yaklaşık nüfus × e-ticaret yoğunluğu çarpanı (İstanbul ×1,30; Ankara ve İzmir ×1,15; Bursa, Kocaeli ve Antalya ×1,05).
- Teslimat süresi: Doğu ve Güneydoğu Anadolu illerine +1 gün.

### Müşteriler
| Tip | Pay | Sipariş adedi (ölçekleme öncesi) |
|---|---|---|
| Kurumsal (`Segment = 2`) | %6 | 20–80 |
| Bireysel · hiç sipariş vermeyen | %6 | 0 |
| Bireysel · tek seferlik | %30 | 1 |
| Bireysel · ara sıra | %34 | 2–6 |
| Bireysel · düzenli | %22 | 7–50 |
| Bireysel · yüksek harcayan | %8 | 41–160 |

Ham adetler, toplam tam `OrderCount` olacak şekilde ölçeklenir. Tip saklanmaz; yalnız sipariş sayısında görünür.
- **Adres geçmişi:** Müşterilerin %8'i dönem içinde taşınır. Taşınma tarihinden önceki siparişler eski adrese gider (geçmiş adres korunur). Ayrıca siparişlerin %5'i başka bir adrese gönderilir (hediye).
- **İsimler:** 40 ad × 40 soyad; kurumsal: bölge adı + sektör + A.Ş./Ltd. Şti.
- **E-posta:** yalnız `@example.com` (bireysel) ve `@example.org` (kurumsal). Telefon üretilmez.

### Ürünler ve fiyatlar
- 30 kategori; her kategorinin fiyat bandı (ör. Kitap 40–600 ₺, Beyaz Eşya 9.000–45.000 ₺) ve popülerlik ağırlığı var. Liste fiyatı bant içinde log-düzgün dağılır, ",90" ile biter.
- **Popülerlik:** kategori ağırlığı × kategori içi Zipf (sıra^−0,9). Birkaç ürün çok satar, çoğu az satar.
- **Satış fiyatı ≠ liste fiyatı:** `UnitPrice = ListPrice × 1,025^(−ay farkı) × (0,95–1,05)`. Liste fiyatı **bugünün** fiyatıdır; geçmiş satışlar aylık %2,5 enflasyon varsayımıyla daha ucuzdur.

### Zaman
| Etken | Varsayım |
|---|---|
| Trend | Dönem boyunca doğrusal +%20 büyüme |
| Ay | Kasım ×1,60 · Aralık ×1,35 · Mayıs/Ekim ×1,05 · Şubat ×0,85 · Temmuz/Ağustos ×0,90 |
| Haftanın günü | Pazar ×1,10 · Pazartesi ×1,05 · Cuma ×0,95 · Cumartesi ×0,90 |
| Özel gün | Kasım'ın son cuması (Efsane Cuma) ×3,0 · ardından gelen hafta sonu ×1,8 · Siber Pazartesi ×2,0 · 11.11 ×2,5 · 20–31 Aralık ×1,2 · 7–14 Şubat ×1,15 · 1–12 Mayıs ×1,2 |
| Saat | Öğle (11–14) ve akşam (19–22) yoğun, gece (02–05) düşük |

### Sepet, kampanya, kargo
- **Kalem sayısı:** Bireysel 1 (%58) · 2 (%25) · 3 (%10) · 4 (%4) · 5 (%2) · 6 (%1). Kurumsal 1–6, ortalaması daha yüksek.
- **Adet:** Bireysel çoğunlukla 1; kurumsal 1–20.
- **İndirim:** Kampanya günlerinde siparişlerin %40'ı, diğer günlerde %12'si (kurumsal %5); tutar ara toplamın %5–25'i.
- **Kargo:** Kurumsal ücretsiz. Bireyselde indirim sonrası tutar ≥ 500 ₺ ise ücretsiz, değilse ~50 ₺ (ikisi de enflasyonla geriye doğru iskonto edilir).

### Sipariş ve ödeme durumu (AnchorDate itibarıyla anlık görüntü)
| Kural | Varsayım |
|---|---|
| Hazırlık süresi | 2–60 saat |
| Kargo süresi | 1–3 gün (+1 gün Doğu/Güneydoğu) |
| İptal | %4,5 (kargodan önce) |
| İade | ~%6,5 (teslimden 3–14 gün sonra; iade tarihi AnchorDate'ten önceyse) |
| Henüz kargolanmamış / yolda | Zamanı AnchorDate'e yakın siparişler |
| Ödeme yöntemi (bireysel) | Kredi kartı %60 · banka kartı %14 · havale/EFT %5 · kapıda ödeme %10 · dijital cüzdan %11 |
| Ödeme yöntemi (kurumsal) | Kredi kartı %55 · banka kartı %10 · havale/EFT %35 (kapıda ödeme yok) |
| Ödeme durumu | Kapıda ödeme teslimde tahsil edilir (öncesinde Beklemede). İptal: kart/cüzdan → İade Edildi, havale/kapıda → İptal. İade → İade Edildi |

## 4. Doğrulama

| Katman | Araç | Kapsam |
|---|---|---|
| Satır kuralları | Şema kısıtları (F1) | Her `INSERT`'te zorlanır |
| Tablolar arası | `07_consistency_checks.sql` | 19 HATA kuralı (ilişkisel, finansal, tarih, hacim) + 6 BİLGİ |
| Dağılım | `tests/02_seed_integrity_tests.sql` | 22 aralık testi (model beklentisi) |
| Tekrar üretilebilirlik | Aynı script, `Fingerprint=1` | Tablo başına satır sayısı + PK sırasına göre dizilmiş tüm satırların SHA-256 özeti + sayısal toplam; ayrıca sıralı tam döküm dosyası karşılaştırması |

## 5. F2 sonuçları (01.12.2026)

### Satır sayıları (ana veritabanı, `SeedRunId = 1`, Completed)

| Tablo | Satır | Hedef |
|---|---|---|
| Cities | 81 | 81 |
| Categories | 30 | 30 |
| Products | 5.000 | 5.000 |
| Customers | 100.000 | 100.000 |
| Orders | **2.000.000** | ≥ 2.000.000 |
| OrderDetails | 3.614.558 | ~3.500.000 (kabul aralığı 3,2M–3,8M) |
| Payments | 2.000.000 | = Orders |

Sipariş aralığı 2023-12-01 00:00:21 → 2026-11-30 23:59:45. Yıllara göre: 2023 (yalnız Aralık) 68.909 · 2024 630.220 · 2025 671.898 · 2026 (Kasım sonuna kadar) 628.973.

### Gözlenen dağılım (model çıktısı)

| Ölçü | Değer |
|---|---|
| Kurumsal müşteri / kurumsal sipariş payı | %6,1 / %16,8 |
| Sipariş veren müşteriler: tek siparişli / tekrar eden | %26,9 / %73,2 |
| Müşteri başına sipariş grupları | 1 sipariş: 25.329 · 2–6: 30.841 · 7–50: 25.224 · 51+: 12.955 · hiç: 5.651 |
| En yüksek %10 müşterinin ciro payı | %78,3 |
| Aylık sipariş (36 ayın toplamı) | Kasım 291.166 (en yüksek) · Aralık 228.952 · Mayıs 176.522 · Şubat 124.913 (en düşük) |
| En yoğun günler | 27.11.2026, 28.11.2025, 29.11.2024 (Efsane Cuma) · 11.11.2026 |
| Haftanın günü | Pazar en yüksek (317.582), Cumartesi en düşük (259.122) |
| Sipariş durumu | Teslim %88,08 · İade %6,36 · İptal %4,51 · Yolda %0,64 · Hazırlanıyor %0,41 |
| Kalem / sipariş | 1,81 |
| İndirimli sipariş | %16,8 (Kasım'da Ekim'in 3,2 katı) |
| Ücretsiz kargo | %80,8 |
| Kapıda ödeme (bireysel) | %10,0 · kurumsal: 0 |
| Teslimat ili payı | İstanbul %22,5 · Ankara %7,2 · İzmir %5,4 · Bursa %3,5 · Antalya %3,2 |
| Ciroya göre ilk kategoriler | Telefon & Aksesuar · Bilgisayar & Tablet · Beyaz Eşya · Elektronik · Mobilya |
| En çok satan 10 ürün | Eşit dağılımdaki paylarının 34 katı adet |
| Güncel ilden farklı ile giden sipariş | %8,0 (adres geçmişi) |
| Ortalama sipariş → teslim | 3,66 gün |
| Ortalama `TotalAmount` | 12.461,03 ₺ (yüksek fiyatlı kategoriler ortalamayı yükseltir) |

### Finansal özet (`07_consistency_checks.sql`, BİLGİ)

| Kavram | Tutar (₺) |
|---|---|
| Ciro (Σ LineTotal, iptal/iade hariç) | 22.551.716.309,10 |
| Net tahsilat (Tahsil Edildi) | 22.231.856.567,60 |
| Bekleyen tahsilat (kapıda ödeme) | 10.739.387,66 |
| İade edilen tutar | 2.345.402.174,41 |

Ciro ile net tahsilat farklı kavramlardır (D26): ciro indirim ve kargo hariç ürün satış tutarıdır; net tahsilat müşteriden fiilen alınan ve iade edilmemiş tutardır.

### Doğrulama

| Kontrol | Ana DB | Pilot (test DB) |
|---|---|---|
| Tutarlılık (`07`) | **19/19** HATA kuralı 0 ihlal | 18/18 (C19 hacim kuralı yalnız ana DB'de) |
| Dağılım (`tests/02`) | **22/22** | 22/22 |
| Şema testleri (`tests/01`, boş şemada) | — | **57/57** |

### Tekrar üretilebilirlik (test veritabanı, pilot parametreleri)

| Deney | Sonuç |
|---|---|
| A: üretim (transaction + ROLLBACK), iki kez | İki çalıştırmanın 7 tablo parmak izi aynı |
| B: aynı parametrelerle **kalıcı** üretim | A ile 7/7 tablo SHA-256 ve sayısal toplam aynı |
| Sıralı tam döküm A ↔ B | 348.589 satır; dosya SHA-256 aynı; satır farkı **0** |
| D: 2 partiden sonra durdur, **farklı** `BatchSize` (35.000) ile devam | A ile 7/7 aynı (devam = kesintisiz) |
| C: farklı tohum (20261202) | Ürün, müşteri, sipariş, kalem, ödeme özetleri **farklı**; sabit listeler (il, kategori) aynı — beklenen |
| B'den sonra aynı parametrelerle tekrar | "Zaten tamamlanmış — değişiklik yapılmadı" |
| Dolu veritabanında farklı tohum | 50111 ile durdu, veri değişmedi |

`SeedRuns` (kimlik, zaman damgası) karşılaştırmaya bilinçli olarak dahil edilmedi: geri alınan deneyler IDENTITY sayacını ilerlettiği için test DB'deki kalıcı kaydın kimliği 9'dur; bu yalnız metadatadır.

### Süre

Ana veritabanı üretimi **100 sn** (duvar saati 101 sn): referans veri 3 sn · plan 12 sn · 8 parti × ~11 sn. Pilot (90.000 sipariş) 6 sn.

Kapasite ölçümleri: [performance.md](performance.md) §5. Bunlar veri üretim ölçümleridir, **F3 performans sonuçları değildir.**

## 6. Model sınırlamaları

Veri seti olduğu gibi korunur ve yeniden üretilmez (kullanıcı kararı, F3). Aşağıdaki çıktılar modelin bilinen sınırlamalarıdır; raporlarda gerçek pazar davranışı olarak yorumlanmamalıdır (TD11):

| Gözlem | Değer | Nedeni |
|---|---|---|
| Ücretsiz kargo oranı yüksek | %80,8 | Ortalama sipariş tutarı (12.461 ₺) ücretsiz kargo eşiğinin (~500 ₺, enflasyonla geriye iskontolu) çok üstünde; yüksek fiyatlı kategoriler (telefon, bilgisayar, beyaz eşya) ortalamayı yükseltiyor |
| Müşteri ciro yoğunluğu yüksek | En yüksek %10 müşteri cironun %78,3'ü | Kurumsal ve "yüksek harcayan" bireysel tiplere (41–160 sipariş) yüksek sipariş adedi atanması; Zipf ürün popülerliğiyle birleşince ağır kuyruk oluşuyor |
| Ortalama sepet yüksek | 12.461 ₺ | Kategori fiyat bantlarının log-düzgün dağılımı üst bandı ağırlaştırıyor |
| İl dağılımı yalnız nüfus temelli | — | Gelir ve e-ticaret penetrasyonu yalnız büyükşehir çarpanıyla kaba modellendi |
