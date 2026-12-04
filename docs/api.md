# API Sözleşmesi

**Zonurix Analytics** REST API'sinin **tek** sözleşme dokümanı (F5b, 03.12.2026; F7 uçları 04.12.2026). Teknik adlar (`ZoeNurAnalytics.*`, veritabanı) değişmedi (D83). Swagger (yalnız Development) aynı bilgiyi koddan üretir: `https://localhost:7110/swagger`.
Kararlar: [decisions.md](decisions.md) D63–D69, F7: D84–D87 · Hata kodlarının SQL karşılıkları: [database-schema.md](database-schema.md) §6 · Ölçüm: [performance.md](performance.md) §9, §11, §12.

## 1. Genel kurallar

| Konu | Kural |
|---|---|
| Adres | Yalnız `https://localhost:7110` (HTTP `5110` → 307 HTTPS). Dinleme yalnız `127.0.0.1` / `::1`; `AllowedHosts: localhost`; CORS yok |
| Yöntem | **Yalnız GET.** Veri yazma, güncelleme, silme ucu yoktur (başka yöntem → 405) |
| Kimlik doğrulama | Yok (yalnız yerel; [security.md](security.md) kabul edilen riskler) |
| Parametreler | Sorgu dizesi, camelCase. Tarihler `yyyy-MM-dd`, **iki uç dahil** (bitiş gününün tamamı) |
| Yanıt | `application/json`, camelCase, sarmalayıcı yok (D63). Tutarlar JSON sayısı, ondalık ölçeği korunur (`1234.50`). Tarih-saat `yyyy-MM-ddTHH:mm:ss` (saat dilimi yok). Kod alanları (`status`, `paymentMethod`) sayı |
| Boş sonuç | **200**: boş liste / `items: []`; toplamlarda 0, tanımsız oranlarda `null` |
| Hata | RFC 9457 ProblemDetails, `application/problem+json` (§4) |
| İptal | İstemci bağlantıyı keserse `CancellationToken` SQL sorgusuna kadar iner, sorgu durur |

## 2. Uçlar

| Yöntem | Yol | Amaç | Kaynak SP |
|---|---|---|---|
| GET | `/api/system/ping` | API ayakta mı (DB'ye gitmez) | — |
| GET | `/api/dashboard/kpis` | Dashboard KPI'ları | `usp_GetDashboardKpis` |
| GET | `/api/orders` | Order Explorer: filtre + sayfa | `usp_SearchOrders` |
| GET | `/api/sales-intelligence/top-categories` | Ciroya göre ilk 10 kategori | `usp_GetTopCategories` |
| GET | `/api/sales-intelligence/repeat-customer-rate` | Tekrar alışveriş oranı | `usp_GetRepeatCustomerRate` |
| GET | `/api/dashboard/data-coverage` | Verinin ilk/son tarihi ve sipariş sayısı (F7) | `usp_GetDataCoverage` |
| GET | `/api/dashboard/sales-trend` | 12 aylık aylık satış trendi (F7) | `usp_GetMonthlySalesTrend` |
| GET | `/api/dashboard/top-cities` | Ciroya göre ilk 10 il (F7) | `usp_GetTopCities` |
| GET | `/api/dashboard/order-status-distribution` | Sipariş durumu dağılımı (F7) | `usp_GetOrderStatusDistribution` |
| GET | `/api/dashboard/top-products` | Ciroya göre ilk 10 ürün (F7) | `usp_GetTopProducts` |

### 2.1 Ortak tarih parametreleri (`data-coverage` ve `ping` dışındaki bütün uçlarda)

| Parametre | Tip | Zorunlu | Kural |
|---|---|---|---|
| `startDate` | `yyyy-MM-dd` | ✓ | — |
| `endDate` | `yyyy-MM-dd` | ✓ | ≥ `startDate`; aralık ≤ 1.100 gün |

API tarihleri **olduğu gibi** uygular; verinin dışına taşan aralık boş/kısmi sonuç verir, tarih kaydırılmaz. "Son 30 gün", "Yılbaşından bugüne" gibi hazır aralıkları **WebUI** `data-coverage`'ın son tarihine (bugün 30.11.2026) göre hesaplar (D84); API'de hazır aralık parametresi yoktur.

### 2.2 `GET /api/dashboard/kpis`

```
GET /api/dashboard/kpis?startDate=2025-01-01&endDate=2025-12-31
200 {"totalOrders":671898,"revenue":7515908889.11,"customerCount":69837,"revenueOrders":597667,"averageBasket":12575.41}
```

| Alan | Tip | Anlam |
|---|---|---|
| `totalOrders` | int | Aralıktaki bütün siparişler (her durum) |
| `revenue` | decimal | **Ciro** (R1): Σ LineTotal, durum 4/5 hariç, indirim ve kargo hariç |
| `customerCount` | int | Aralıkta siparişi olan müşteri |
| `revenueOrders` | int | Ciroya giren sipariş |
| `averageBasket` | decimal \| null | `revenue / revenueOrders`; ciroya giren sipariş yoksa `null` |

### 2.3 `GET /api/orders`

| Parametre | Tip | Zorunlu | Kural |
|---|---|---|---|
| `startDate`, `endDate` | §2.1 | ✓ | |
| `cityId` | 1–81 | ✓ | Teslimat ili (plaka kodu) |
| `status` | 1–5 | ✓ | 1 Hazırlanıyor · 2 Kargoda · 3 Teslim Edildi · 4 İptal · 5 İade |
| `pageNumber` | int | — | 1–100.000, varsayılan 1 |
| `pageSize` | int | — | **yalnız** 25, 50, 100; varsayılan 50 |

Sıralama sabit: `orderDate` azalan, sonra `orderId` azalan. **Toplam kayıt sayısı, isteğe bağlı filtreler ve kolon sıralaması yok** — F8 (TD12).

```
GET /api/orders?startDate=2025-01-01&endDate=2025-12-31&cityId=34&status=3&pageNumber=1&pageSize=50
200 {"items":[{"orderId":1371026,"orderNo":"ZN-2025-1371026","customerName":"Ceren Öztürk","cityName":"İstanbul",
               "orderDate":"2025-12-31T23:58:25","totalAmount":4374.29,"paymentMethod":1,"status":3}, …],
     "pageNumber":1,"pageSize":50}
```

`paymentMethod`: 1 Kredi Kartı · 2 Banka Kartı · 3 Havale/EFT · 4 Kapıda Ödeme · 5 Dijital Cüzdan. `cityName` sipariş anındaki teslimat ilidir. (Veriler sentetiktir.)

### 2.4 `GET /api/sales-intelligence/top-categories`

```
GET /api/sales-intelligence/top-categories?startDate=2025-01-01&endDate=2025-12-31
200 [{"categoryId":3,"categoryName":"Telefon & Aksesuar","revenue":1808349035.77,"unitsSold":219142,"orderCount":63820}, …]
```

En fazla 10 satır; sıralama ciro azalan, eşitlikte `categoryId`. `orderCount` = kategoriden en az bir kalem içeren sipariş. İptal ve iade hariç.

### 2.5 `GET /api/sales-intelligence/repeat-customer-rate`

```
GET /api/sales-intelligence/repeat-customer-rate?startDate=2025-01-01&endDate=2025-12-31
200 {"purchasingCustomers":67406,"repeatCustomers":46269,"repeatRatePct":68.64}
```

Satın alma = durumu 4/5 olmayan sipariş. `repeatCustomers` ≥ 2 satın alma. `repeatRatePct` yüzde (0–100, 2 hane); satın alan yoksa `null`.

### 2.6 `GET /api/dashboard/data-coverage` (F7)

Parametresiz. WebUI hazır aralıkları ve "Veri 30.11.2026'ya kadar" notunu bundan üretir (10 dk önbellek, yalnız başarılı yanıt).

```
GET /api/dashboard/data-coverage
200 {"firstOrderDate":"2023-12-01","lastOrderDate":"2026-11-30","totalOrders":2000000}
```

Tablo boşsa tarihler `null`, `totalOrders` 0.

### 2.7 `GET /api/dashboard/sales-trend` (F7)

Seçilen aralığın **bitiş ayı dahil 12 takvim ayı** (D85). Pencere seçimden bağımsızdır; SP pencereyle çağrılır, aylar seçimle işaretlenir.

```
GET /api/dashboard/sales-trend?startDate=2025-01-01&endDate=2025-12-31
200 {"windowStart":"2025-01-01","windowEnd":"2025-12-31","selectedStart":"2025-01-01","selectedEnd":"2025-12-31",
     "months":[{"year":2025,"month":1,"orderCount":46112,"revenue":447603207.50,"revenueOrders":40997,
                "isPartialMonth":false,"isInSelectedRange":true}, … 12 ay]}

GET /api/dashboard/sales-trend?startDate=2026-12-01&endDate=2026-12-31
200 {"windowStart":"2026-01-01","windowEnd":"2026-12-31", … ,"months":[ … 11 ay (Oca–Kas 2026), hepsi "isInSelectedRange":false]}
```

| Alan | Anlam |
|---|---|
| `windowStart` / `windowEnd` | Pencere: bitiş ayının 11 ay öncesinin 1'i … seçimin bitiş günü |
| `months[]` | Yalnız **verisi olan** aylar (eksik ay uydurulmaz, 0 ile doldurulmaz); yıl/ay artan |
| `orderCount` | Aydaki bütün siparişler (her durum) |
| `revenue` / `revenueOrders` | R1 cirosu ve ciroya giren sipariş (durum 4/5 hariç) — KPI ile aynı tanım |
| `isPartialMonth` | Ay, pencerenin bitiş gününde kesildi (bitiş ayın son günü değil) |
| `isInSelectedRange` | Ay, seçilen aralıkla kesişiyor |

### 2.8 `GET /api/dashboard/top-cities` (F7)

```
GET /api/dashboard/top-cities?startDate=2025-01-01&endDate=2025-12-31
200 [{"cityId":34,"cityName":"İstanbul","revenue":1681788055.22,"orderCount":134185,"revenueSharePct":22.38}, … 10 satır]
```

İl = sipariş anındaki **teslimat ili**. En fazla 10 satır, ciro azalan, eşitlikte `cityId`. `revenueSharePct` paydası **81 ilin** toplam cirosu (ilk 10'un değil). `orderCount` = ciroya giren sipariş.

### 2.9 `GET /api/dashboard/order-status-distribution` (F7)

```
GET /api/dashboard/order-status-distribution?startDate=2025-01-01&endDate=2025-12-31
200 [{"status":1,"orderCount":0,"sharePct":0.00},{"status":2,"orderCount":0,"sharePct":0.00},
     {"status":3,"orderCount":597667,"sharePct":88.95},{"status":4,"orderCount":30301,"sharePct":4.51},
     {"status":5,"orderCount":43930,"sharePct":6.54}]
```

**Her zaman 5 satır** (1–5, artan). Bütün siparişler sayılır (iptal/iade dahil); toplam KPI `totalOrders`'a eşittir. Aralıkta hiç sipariş yoksa her satır `orderCount: 0`, `sharePct: null` — **gerçek sıfır** (sipariş var, o durumda yok → `0.00`) ile **veri yok** (`null`) ayrıdır. (Sentetik veride 2025 sonu itibarıyla 1 ve 2 durumunda sipariş yok.)

### 2.10 `GET /api/dashboard/top-products` (F7)

```
GET /api/dashboard/top-products?startDate=2025-01-01&endDate=2025-12-31
200 [{"productId":1991,"sku":"SKU-TEL-0108","productName":"Klasik Akıllı Telefon 0108","categoryName":"Telefon & Aksesuar",
      "unitsSold":27407,"revenue":787360472.41,"revenueSharePct":10.48}, … 10 satır]
```

En fazla 10 satır, ciro azalan, eşitlikte `productId`. `revenueSharePct` paydası aralığın toplam cirosu. **Stok bilgisi yok** (şemada stok kolonu yok; D89).

### 2.11 F7 uçlarının ortak davranışı

| Durum | Yanıt |
|---|---|
| Boş aralık (ör. Aralık 2026) | **200** — `[]`; trend'de penceredeki diğer aylar; durum dağılımında 5 sıfır satır |
| Ters / eksik / > 1.100 gün / ayrıştırılamayan tarih | **400** (§3, §4); veritabanına gidilmez |
| Veritabanına ulaşılamıyor | **503** · zaman aşımı **504** (ayrıntısız) |
| GET dışı yöntem | **405** |

## 3. Doğrulama

İki aşama, **aynı yanıt biçimi** (D64):

1. **Biçim (model bağlama):** tarih ayrıştırılamıyor, il 0–255 dışında ya da sayı değil, durum 1–5'te tanımlı değil, sayfa numarası sayı değil → kod `InvalidFormat`. İstek servise hiç ulaşmaz.
2. **İş kuralı (Business):** SP sınırlarının aynısı, veritabanına gitmeden; bütün hatalar birlikte döner.

| Kod | Alan | Koşul | SQL karşılığı |
|---|---|---|---|
| `InvalidFormat` | herhangi | Değer ayrıştırılamadı / tanımsız | — |
| `DateRequired` | `startDate` / `endDate` | Eksik | 50701 |
| `DateOrder` | `endDate` | Başlangıçtan önce | 50702 |
| `DateRangeTooLong` | `endDate` | > 1.100 gün | 50703 |
| `FilterRequired` | `cityId` / `status` | Eksik | 50704 |
| `InvalidStatus` | `status` | 1–5 dışı (Business düzeyi; HTTP'de çoğunlukla `InvalidFormat` olarak yakalanır) | 50705 |
| `InvalidPageSize` | `pageSize` | 25/50/100 dışı | 50706 |
| `InvalidPageNumber` | `pageNumber` | 1–100.000 dışı | 50707 |
| `InvalidCity` | `cityId` | 1–81 dışı (yalnız uygulama kuralı) | — |

SP'nin kendi reddi (Business'ı geçen bir girdinin SP'de reddedilmesi = sözleşme kayması) aynı koda çevrilir ve sunucuda uyarı loglanır.

## 4. Hata yanıtları

| Durum | Ne zaman | Gövde |
|---|---|---|
| **400** | §3 | `errors` (alan → mesajlar) + `errorCodes` (alan + kod) |
| **404** | Bilinmeyen yol | ProblemDetails |
| **405** | GET dışı yöntem | — |
| **500** | Beklenmeyen hata (ör. veride beklenmeyen NULL) | Genel başlık, **ayrıntı yok** |
| **503** | Veritabanına **bağlanılamadı** (bağlantı açılırken hata: sunucu kapalı, ağ, oturum açma, havuz dolu) | "Analitik verisine şu an ulaşılamıyor…" |
| **504** | Bağlantı açıldı ama **SQL komutu zaman aşımına** uğradı (`DataAccess:CommandTimeoutSeconds` = 30 sn; SqlClient -2) | "Rapor zamanında hazırlanamadı…" |
| 499 | İstemci isteği iptal etti (gövde yazılmaz; yalnız sunucu kaydı) | — |

504 yalnız **veri kaynağının zaman aşımı** içindir: API, arkasındaki SQL Server'dan zamanında yanıt alamadı (ağ geçidi anlamı). İstemcinin kendi iptali 504 değildir. Sorgu çalışırken oluşan diğer SQL hataları sınıflanmaz → 500.

Örnek (400, gerçek yanıt):

```json
{"type":"https://tools.ietf.org/html/rfc9110#section-15.5.1","title":"İstek parametreleri geçersiz.","status":400,
 "errors":{"cityId":["İl kodu 1–81 arasında olmalıdır."],"endDate":["Bitiş tarihi başlangıç tarihinden önce olamaz."],
           "pageSize":["Sayfa boyutu yalnız 25, 50 veya 100 olabilir."]},
 "traceId":"00-…-00",
 "errorCodes":[{"field":"endDate","code":"DateOrder"},{"field":"cityId","code":"InvalidCity"},{"field":"pageSize","code":"InvalidPageSize"}]}
```

**Hiçbir hata gövdesinde** bağlantı cümlesi, SQL metni/hata ayrıntısı, istisna tipi ya da stack trace bulunmaz — Development ortamında da (D65; testle doğrulanır). `traceId` sunucu kaydıyla eşleştirmek içindir.

## 5. Bilinen sınırlamalar

- ~~Parameter sniffing (TD15)~~ — **çözüldü (F6.2, D78)**; F7'nin beş yeni SP'si de aynı ipucunu taşır, her derleme sırasında tek plan ([performance.md](performance.md) §12.1).
- ~~`AUTO_CLOSE` (TD16)~~ — **çözüldü (F6.2, D79)**; uygulama veritabanı boşta da açık kalır.
- **Eşzamanlılık (TD18):** SQL Express sorgu belleği sınırı nedeniyle ~5'ten fazla eşzamanlı Genel Bakış açılışında istekler bellek kuyruğunda bekler (8 eşzamanlıda sayfa ~1,4 sn).
- **"Tüm veri" aralığı** hedef dışıdır: en yavaş uç `top-categories` ~584 ms, `top-cities` ~461 ms (HTTP medyanı).
- Toplam kayıt sayısı, isteğe bağlı filtreler, kolon sıralaması, CSV ve hız sınırı: F8.
