# API Sözleşmesi

**Zonurix Analytics** REST API'sinin **tek** sözleşme dokümanı (F5b–F10-B1, 07.12.2026). Teknik adlar (`ZoeNurAnalytics.*`, veritabanı) değişmedi (D83). Swagger (yalnız Development) aynı bilgiyi koddan üretir: `https://localhost:7110/swagger`.
Kararlar: [decisions.md](decisions.md) D63–D69, F7: D84–D87, F8: D105–D116 · Hata kodlarının SQL karşılıkları: [database-schema.md](database-schema.md) §6 · Ölçüm: [performance.md](performance.md) §9, §11, §12, §14.

## 1. Genel kurallar

| Konu | Kural |
|---|---|
| Adres | Yalnız `https://localhost:7110` (HTTP `5110` → 307 HTTPS). Dinleme yalnız `127.0.0.1` / `::1`; `AllowedHosts: localhost`; CORS yok |
| Yöntem | **Yalnız GET.** Veri yazma, güncelleme, silme ucu yoktur (başka yöntem → 405) |
| Kimlik doğrulama | Yok (yalnız yerel; [security.md](security.md) kabul edilen riskler) |
| Parametreler | Sorgu dizesi, camelCase. Tarihler `yyyy-MM-dd`, **iki uç dahil** (bitiş gününün tamamı) |
| Yanıt | `application/json` (CSV ucu `text/csv`), camelCase, sarmalayıcı yok (D63). Tutarlar JSON sayısı, ondalık ölçeği korunur (`1234.50`). Tarih-saat `yyyy-MM-ddTHH:mm:ss` (saat dilimi yok). Kod alanları (`status`, `paymentMethod`) sayı |
| Boş sonuç | **200**: boş liste / `items: []`; toplamlarda 0, tanımsız oranlarda `null` |
| Hata | RFC 9457 ProblemDetails, `application/problem+json` (§4) |
| İptal | İstemci bağlantıyı keserse `CancellationToken` SQL sorgusuna kadar iner, sorgu durur |

## 2. Uçlar

| Yöntem | Yol | Amaç | Kaynak SP |
|---|---|---|---|
| GET | `/api/system/ping` | API ayakta mı (DB'ye gitmez) | — |
| GET | `/api/dashboard/kpis` | Dashboard KPI'ları | `usp_GetDashboardKpis` |
| GET | `/api/orders` | Sipariş arama (F5 sözleşmesi, il + durum zorunlu) — **değişmedi** | `usp_SearchOrders` |
| GET | `/api/orders/explore` | **Order Explorer (F8):** isteğe bağlı filtre, arama, sıralama, sayfa + toplam + özet | `usp_ExploreOrders` ∥ `usp_ExploreOrdersSummary` |
| GET | `/api/orders/{orderId}` | Sipariş ayrıntısı (F8) | `usp_GetOrderDetail` |
| GET | `/api/orders/export` | Filtrelenmiş siparişler CSV (F8, ≤ 10.000 satır, hız sınırlı) | `usp_ExportOrders` |
| GET | `/api/sales-intelligence/top-categories` | Ciroya göre ilk 10 kategori | `usp_GetTopCategories` |
| GET | `/api/sales-intelligence/repeat-customer-rate` | Tekrar alışveriş oranı | `usp_GetRepeatCustomerRate` |
| GET | `/api/sales-intelligence/top-customers` | Ciroya göre ilk 20 müşteri (F9-A) | `usp_GetTopCustomers` |
| GET | `/api/sales-intelligence/category-trend` | İlk 5 kategorinin aylık cirosu (F9-A) | `usp_GetCategoryMonthlySales` |
| GET | `/api/sales-intelligence/period-comparison` | İki tarih aralığının karşılaştırması (F9-A) | `usp_GetDashboardKpis` + `usp_GetRepeatCustomerRate` (×2) ∥ `usp_GetDataCoverage` |
| GET | `/api/dashboard/data-coverage` | Verinin ilk/son tarihi ve sipariş sayısı (F7) | `usp_GetDataCoverage` |
| GET | `/api/dashboard/sales-trend` | 12 aylık aylık satış trendi (F7) | `usp_GetMonthlySalesTrend` |
| GET | `/api/dashboard/top-cities` | Ciroya göre ilk 10 il (F7) | `usp_GetTopCities` |
| GET | `/api/dashboard/order-status-distribution` | Sipariş durumu dağılımı (F7) | `usp_GetOrderStatusDistribution` |
| GET | `/api/dashboard/top-products` | Ciroya göre ilk 10 ürün (F7) | `usp_GetTopProducts` |
| GET | `/api/dashboard/top-products-by-units` | Satış adedine göre ilk 10 ürün (D11) | `usp_GetTopProductsByUnits` |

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

Sıralama sabit: `orderDate` azalan, sonra `orderId` azalan. Toplam kayıt sayısı, isteğe bağlı filtreler ve kolon sıralaması bu uçta **yok**; Sipariş Yönetimi ekranı `/api/orders/explore`'u kullanır (F8, TD12 çözüldü). Bu ucun sözleşmesi F8'de değişmedi (test).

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

### 2.10.1 `GET /api/dashboard/top-products-by-units` (F10-B1 · D11)

```
GET /api/dashboard/top-products-by-units?startDate=2025-01-01&endDate=2025-12-31
200 [{"productId":1991,"sku":"SKU-TEL-0108","productName":"Klasik Akıllı Telefon 0108","categoryName":"Telefon & Aksesuar",
     "unitsSold":27407,"revenue":787360472.41,"revenueSharePct":10.48}, … 10 satır]
```

En fazla 10 satır, `unitsSold` azalan, eşitlikte `productId`. `revenue`, `revenueSharePct` ve iptal/iade filtresi mevcut ciro sıralamasıyla aynı R1 tanımını kullanır; bu uç `/top-products` sıralamasını değiştirmez.

### 2.11 F7 uçlarının ortak davranışı

| Durum | Yanıt |
|---|---|
| Boş aralık (ör. Aralık 2026) | **200** — `[]`; trend'de penceredeki diğer aylar; durum dağılımında 5 sıfır satır |
| Ters / eksik / > 1.100 gün / ayrıştırılamayan tarih | **400** (§3, §4); veritabanına gidilmez |
| Veritabanına ulaşılamıyor | **503** · zaman aşımı **504** (ayrıntısız) |
| GET dışı yöntem | **405** |

### 2.12 `GET /api/orders/explore` (F8)

| Parametre | Tip | Zorunlu | Kural |
|---|---|---|---|
| `startDate`, `endDate` | §2.1 | ✓ | |
| `cityId` | 1–81 | — | Teslimat ili (plaka kodu); boş = bütün iller |
| `status` | 1–5 | — | Boş = bütün durumlar |
| `search` | metin | — | 2–100 karakter, kontrol karakteri yok. **Türü metinden:** `ZN-…` → sipariş no öneki, `CUST-…` → müşteri no öneki (≥ 3, yalnız `A–Z 0–9 -`, büyük harfe çevrilir), diğer → müşteri adında "içerir" (`% _ [ \` harf olarak aranır) |
| `minAmount`, `maxAmount` | decimal | — | `TotalAmount` (R1, müşterinin ödediği), iki uç dahil; 0–1.000.000.000, en fazla 2 ondalık, min ≤ max |
| `sortBy` | `date` · `amount` · `orderNo` · `customer` | — | Varsayılan `date` (beyaz liste) |
| `sortDir` | `asc` · `desc` | — | Varsayılan `desc`. Eşitlikte ikinci anahtar `orderId` (aynı yön) |
| `pageNumber` | int | — | 1–100.000, varsayılan 1 |
| `pageSize` | int | — | **yalnız** 25, 50, 100; varsayılan 50 |

```
GET /api/orders/explore?startDate=2025-01-01&endDate=2025-12-31&cityId=34&status=3&sortBy=amount&sortDir=desc&pageSize=25
200 {"items":[{"orderId":…,"orderNo":"ZN-2025-…","customerId":…,"customerNo":"CUST-…","customerName":"…","customerEmail":"…@example.com",
               "customerSegment":1,"cityId":34,"cityName":"İstanbul","orderDate":"2025-…","totalAmount":…,"paymentMethod":1,"status":3}, …],
     "pageNumber":1,"pageSize":25,"totalCount":…,"totalPages":…,
     "summary":{"totalCount":…,"totalAmount":…,"averageAmount":…,"deliveredCount":…,"cancelledCount":0,"returnedCount":0,"completionRate":100.0}}
```

| Özet alanı | Anlam |
|---|---|
| `totalCount` | Filtreyle eşleşen sipariş (her durum) |
| `totalAmount` | Σ `TotalAmount`, **bütün durumlar** — ciro değildir (ciro R1: Σ LineTotal, iptal/iade hariç) |
| `averageAmount` | `totalAmount / totalCount`, 2 hane; küme boşsa `null` |
| `deliveredCount` · `cancelledCount` · `returnedCount` | Durum 3 · 4 · 5 |
| `completionRate` | **R11:** Teslim ÷ (Teslim + İade + İptal) × 100, 1 hane; payda 0 → `null` |

Son sayfadan sonrası **200** + boş `items`. Sayfa ve özet aynı filtre tanımından (D105) ve **paralel** gelir (D106).

### 2.13 `GET /api/orders/{orderId}` (F8)

`orderId` int (rota kısıtı; `abc` → 404). < 1 → **400** `InvalidOrderId`; yoksa **404** ProblemDetails.

Alanlar: sipariş (`orderNo`, `orderDate`, `status`, `shippedAt`, `deliveredAt`, `subtotal`, `discountAmount`, `shippingFee`, `totalAmount` =
ara toplam − indirim + kargo), sipariş anındaki teslimat adresi (`shipAddressLine`, `shipCityId`, `shipCityName`, `shipRegion`), müşteri
(`customerNo`, `customerName`, `customerEmail`, `customerSegment` 1 Bireysel · 2 Kurumsal), `payment` (`method`, `status` 1 Beklemede ·
2 Tahsil Edildi · 3 İade Edildi · 4 İptal, `amount`, `paidAt`, `refundedAt`; yoksa `null`) ve `lines` (`lineNumber`, `sku`, `productName`,
`categoryName`, `quantity`, `unitPrice`, `lineTotal`; Σ `lineTotal` = `subtotal`). **Durum geçmişi yalnız bu zaman damgalarıdır**; iptal/iade
anı, kargo firması ve takip numarası şemada yoktur, uydurulmaz.

### 2.14 `GET /api/orders/export` (F8)

Parametreler §2.12 ile aynı, **sayfa parametreleri yok**. Sıralama ekranla aynı: dosyanın ilk satırları listenin ilk sayfasıdır (test).

| Konu | Kural |
|---|---|
| Biçim | `text/csv; charset=utf-8`, **UTF-8 BOM**, ayırıcı `;`, satır sonu CRLF, ondalık virgül (binlik yok: `12345,60`), tarih `yyyy-MM-dd HH:mm:ss` |
| Kolonlar | Sipariş No · Sipariş Tarihi · Müşteri No · Müşteri · Segment · İl Kodu · İl · Sipariş Durumu · Ödeme Yöntemi · Ödeme Durumu · Ara Toplam · İndirim · Kargo · Toplam Tutar (kodlar Türkçe adıyla, ekrandakiyle aynı kelime — test) |
| Güvenlik (S5) | `= + - @` TAB CR ile başlayan hücreye `'` öneki; `; " CR LF` içeren hücre tırnaklanır |
| Sınır | **En fazla 10.000 satır**; `X-Export-Row-Limit: 10000` başlığı. Satırlar belleğe toplanmaz |
| Dosya adı | `Content-Disposition: attachment; filename=zonurix-siparisler_yyyyMMdd-yyyyMMdd.csv` (ASCII) |
| Önbellek | `Cache-Control: no-store`, `X-Content-Type-Options: nosniff` |
| Hız sınırı (S10, D113) | İstemci IP'si başına **60 sn'de 10** (sabit pencere, kuyruk yok; `RateLimiting:CsvExport` ile ayarlanır). Aşımda **429** + `Retry-After` (sn) + ProblemDetails. Liste/detay uçları sınırsız |
| Hata | Doğrulama, bağlantı ve zaman aşımı hataları **akış başlamadan** 400/503/504 olarak döner (SQL çalışmış, ilk satır okunmuş). Akış sırasında hata olursa bağlantı kesilir (eksik dosya) |

### 2.15 `GET /api/sales-intelligence/top-customers` (F9-A, D117)

```
GET /api/sales-intelligence/top-customers?startDate=2025-01-01&endDate=2025-12-31
200 [{"customerId":74996,"customerNo":"CUST-074996","customerName":"Dicle Otomotiv Ltd. Şti.","segment":2,"cityId":34,"cityName":"İstanbul",
      "revenue":3921942.30,"orderCount":30,"averageBasket":130731.41,"revenueSharePct":0.05,"lastOrderDate":"2025-12-30"}, … 20 satır]
```

En fazla 20 satır, ciro azalan, eşitlikte `customerId`; sayfalama yok (R10). `revenue` R1 cirosu, `orderCount` ciroya giren sipariş, `averageBasket` = `revenue / orderCount`, `revenueSharePct` paydası aralığın toplam cirosu, `lastOrderDate` ciroya giren son sipariş. `segment` 1 Bireysel · 2 Kurumsal. `cityId`/`cityName` müşterinin **güncel** ili. **E-posta yok.**

### 2.16 `GET /api/sales-intelligence/category-trend` (F9-A, D118)

```
GET /api/sales-intelligence/category-trend?startDate=2025-01-01&endDate=2025-12-31
200 {"startDate":"2025-01-01","endDate":"2025-12-31",
     "months":[{"year":2025,"month":1,"isPartialMonth":false}, … 12 ay],
     "series":[{"categoryId":3,"categoryName":"Telefon & Aksesuar","rank":1,"categoryRevenue":1808349035.77,"categoryRevenueSharePct":24.06,
                "revenue":[103835467.14,94739675.84, …],"unitsSold":[14732,13265, …]}, … 5 seri]}
```

`series` en fazla 5, `rank` sırasıyla; `revenue[i]` ve `unitsSold[i]` `months[i]`'ye karşılık gelir. `months` yalnız verisi olan aylar; bu ayda satışı olmayan kategori `0`. `isPartialMonth` aralık ayı kesiyorsa `true`. Boş aralık → `months: []`, `series: []`.

### 2.17 `GET /api/sales-intelligence/period-comparison` (F9-A, D119)

| Parametre | Kural |
|---|---|
| `startDate`, `endDate` | Ana dönem (§2.1) |
| `compareStartDate`, `compareEndDate` | Karşılaştırma dönemi; **aynı kurallar** (zorunlu, sıra, ≤ 1.100 gün). Hata alanı bu adlarla, mesaj "Karşılaştırma dönemi: …" önekiyle döner |

```
GET /api/sales-intelligence/period-comparison?startDate=2025-01-01&endDate=2025-12-31&compareStartDate=2024-01-01&compareEndDate=2024-12-31
200 {"current":{"startDate":"2025-01-01","endDate":"2025-12-31","days":365,"isWithinDataCoverage":true,"totalOrders":671898,
                "revenue":7515908889.11,"revenueOrders":597667,"averageBasket":12575.41,"purchasingCustomers":67406,"repeatCustomers":46269,
                "repeatRatePct":68.64,"revenuePerCustomer":111502.08},
     "comparison":{"startDate":"2024-01-01","endDate":"2024-12-31","days":366, … "revenue":5241287173.71, … "revenuePerCustomer":79571.38},
     "changeStatus":0,"sameLength":false,
     "change":{"totalOrdersPct":6.6,"revenuePct":43.4,"averageBasketPct":34.6,"purchasingCustomersPct":2.3,"revenuePerCustomerPct":40.1,
               "repeatRatePointChange":0.03}}
```

(Değerler 05.12.2026'da SP'lerden; 2025 ana dönem rakamları entegrasyon testinde F3 referansıyla aynı.) Metrikler Genel Bakış KPI'larıyla ve tekrar oranı ucuyla **aynı kaynaktan**. `…Pct` = (ana − karşılaştırma) ÷ karşılaştırma × 100, 1 hane (D86); `repeatRatePointChange` puan farkı. `changeStatus` 0 = hesaplandı · 1 = dönemlerden biri veri kapsamının dışına taşıyor → `change` alanlarının hepsi `null`. Karşılaştırma değeri 0 ise o alan `null`. `revenuePerCustomer` satın alan müşteri yoksa `null`.

F9-A uçlarında boş aralık, 400, 503/504 ve 405 davranışı §2.11 ile aynı.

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
| `InvalidCity` | `cityId` | 1–81 dışı (`/api/orders`'ta yalnız uygulama kuralı; `explore`/`export`'ta SP de denetler) | — · 50725 |
| `InvalidSort` | `sortBy` / `sortDir` | Beyaz liste dışı (F8) | 50720 |
| `InvalidAmount` | `minAmount` / `maxAmount` | Negatif, > 1.000.000.000, > 2 ondalık ya da min > max (F8) | 50721 |
| `InvalidSearch` | `search` | Uzunluk, kontrol karakteri, numara öneki biçimi (F8) | 50722 |
| `InvalidOrderId` | `orderId` | < 1 (F8) | 50723 |
| `InvalidExportLimit` | — | Yalnız sözleşme kayması (uygulama hep 10.000 gönderir) | 50724 |

SP'nin kendi reddi (Business'ı geçen bir girdinin SP'de reddedilmesi = sözleşme kayması) aynı koda çevrilir ve sunucuda uyarı loglanır.

## 4. Hata yanıtları

| Durum | Ne zaman | Gövde |
|---|---|---|
| **400** | §3 | `errors` (alan → mesajlar) + `errorCodes` (alan + kod) |
| **404** | Bilinmeyen yol · olmayan sipariş (`/api/orders/{orderId}`) | ProblemDetails |
| **429** | CSV hız sınırı (`/api/orders/export`) | ProblemDetails + `Retry-After` |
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
- ~~Toplam kayıt sayısı, isteğe bağlı filtreler, kolon sıralaması, CSV ve hız sınırı~~ — **F8'de eklendi** (§2.12–2.14).
- **Satış Analitiği uçları (F9-A/F9-B):** `category-trend` "Tüm veri" aralığında ~437 ms (SQL medyanı), 365 günde ~180 ms; `period-comparison` için HTTP ve eşzamanlı yük ölçülmedi. Bellek tahsisi TD18 kalıbındadır ([performance.md](performance.md) §15).
- **Tarih dışı sıralamalar (TD20):** sipariş no sıralaması ilk sayfada ~261 ms, tutar sıralamasında sayfa 1000 ~212 ms (SQL medyanı; hedef yalnız tarih sıralaması için tanımlı).
