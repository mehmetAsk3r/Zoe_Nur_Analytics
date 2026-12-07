# Veritabanı Şeması

Kaynak script: [database/01_schema.sql](../database/01_schema.sql) · Testler: [database/tests/01_schema_integrity_tests.sql](../database/tests/01_schema_integrity_tests.sql)
Kararlar: [decisions.md](decisions.md) D18–D30 · Performans indeksleri bu fazda **yok** ([performance.md](performance.md), F4).

## 1. Genel

| Özellik | Değer |
|---|---|
| Veritabanı | `ZoeNurAnalyticsDb` · SQL Server 2022 Express |
| Harmanlama | `Turkish_100_CI_AS` (Türkçe büyük/küçük harf eşleşmesi: "istanbul" = "İstanbul") |
| Recovery | `SIMPLE` (veri sentetik ve yeniden üretilebilir) |
| `AUTO_CLOSE` | **OFF** (F6.2, D79 — yalnız `ZoeNurAnalyticsDb`; Express varsayılanı ON'du, boşta DB kapanıp plan önbelleği siliniyordu). Test DB'si ON kalır. Geri dönüş: [F62_rollback_auto_close.sql](../database/rollback/F62_rollback_auto_close.sql) |
| Şema | `dbo`, 8 tablo, 58 kolon, 58 kısıt |
| Anahtarlar | Veri tablolarında IDENTITY yok: kimlikler seed'de deterministik üretilir (D24). Yalnız `SeedRuns` IDENTITY |
| Tarih/saat | `datetime2(0)`, **Türkiye yerel saati** (UTC+3, 2016'dan beri yaz saati yok) (D25) |
| Para | `decimal(18,2)`, TRY |
| Silme | Tüm FK'ler `NO ACTION`: üst kayıt, alt kayıt varken silinemez |

## 2. ER diyagramı

```mermaid
erDiagram
    Cities     ||--o{ Customers    : "CityId (güncel adres)"
    Cities     ||--o{ Orders       : "ShipCityId (sipariş anı)"
    Categories ||--o{ Products     : "CategoryId"
    Customers  ||--o{ Orders       : "CustomerId"
    Orders     ||--|{ OrderDetails : "OrderId"
    Products   ||--o{ OrderDetails : "ProductId"
    Orders     ||--o| Payments     : "OrderId (tek ödeme)"

    Cities {
        tinyint CityId PK "plaka 1-81"
        nvarchar Name UK
        nvarchar Region
    }
    Categories {
        smallint CategoryId PK
        char Code UK "SKU öneki"
        nvarchar Name UK
    }
    Products {
        int ProductId PK
        varchar Sku UK
        nvarchar Name
        smallint CategoryId FK
        decimal ListPrice
    }
    Customers {
        int CustomerId PK
        varchar CustomerNo UK
        nvarchar Name
        varchar Email UK "sentetik alan adı"
        tinyint Segment "1 Bireysel, 2 Kurumsal"
        tinyint CityId FK
        nvarchar AddressLine "güncel adres"
    }
    Orders {
        int OrderId PK
        varchar OrderNo UK "ZN-YYYY-NNNNNNN"
        int CustomerId FK
        datetime2 OrderDate
        tinyint Status
        tinyint ShipCityId FK
        nvarchar ShipAddressLine "sipariş anı"
        decimal Subtotal
        decimal DiscountAmount
        decimal ShippingFee
        decimal TotalAmount "hesaplanan"
        datetime2 ShippedAt
        datetime2 DeliveredAt
    }
    OrderDetails {
        int OrderId PK,FK
        tinyint LineNumber PK
        int ProductId FK
        smallint Quantity
        decimal UnitPrice
        decimal LineTotal "hesaplanan"
    }
    Payments {
        int PaymentId PK
        int OrderId FK,UK
        tinyint Method
        tinyint Status
        decimal Amount
        datetime2 PaidAt
        datetime2 RefundedAt
    }
    SeedRuns {
        int SeedRunId PK "IDENTITY"
        int SeedValue
        date AnchorDate
        tinyint MonthsCovered
        varchar Status
    }
```

`SeedRuns` diğer tablolarla ilişkili değildir; veri üretiminin kaydıdır.

## 3. Tablolar

### Cities — iller (81)
| Kolon | Tip | Null | Kural |
|---|---|---|---|
| `CityId` | tinyint | — | PK · 1–81 · **plaka kodu** (ekranda `FORMAT(CityId,'00')`) |
| `Name` | nvarchar(50) | — | UNIQUE |
| `Region` | nvarchar(20) | — | 7 coğrafi bölgeden biri |

### Categories — kategoriler (30)
| Kolon | Tip | Null | Kural |
|---|---|---|---|
| `CategoryId` | smallint | — | PK · > 0 |
| `Code` | char(3) | — | UNIQUE · 3 büyük harf (SKU öneki) |
| `Name` | nvarchar(60) | — | UNIQUE |

### Products — ürünler (5.000) · stok yönetimi yok (D23)
| Kolon | Tip | Null | Kural |
|---|---|---|---|
| `ProductId` | int | — | PK · > 0 |
| `Sku` | varchar(12) | — | UNIQUE · `SKU-AAA-9999` |
| `Name` | nvarchar(150) | — | |
| `CategoryId` | smallint | — | FK → Categories |
| `ListPrice` | decimal(18,2) | — | > 0 · güncel liste fiyatı |

### Customers — müşteriler (100.000)
| Kolon | Tip | Null | Kural |
|---|---|---|---|
| `CustomerId` | int | — | PK · > 0 |
| `CustomerNo` | varchar(11) | — | UNIQUE · `CUST-NNNNNN` |
| `Name` | nvarchar(150) | — | Kişi veya kurum adı (sentetik) |
| `Email` | varchar(254) | — | UNIQUE · yalnız `@example.com`, `@example.org`, `.test` |
| `Segment` | tinyint | — | 1 Bireysel · 2 Kurumsal |
| `CityId` | tinyint | — | FK → Cities · **güncel** adresin ili |
| `AddressLine` | nvarchar(200) | — | **Güncel** adres |

Telefon tutulmaz (D22).

### Orders — siparişler (≥ 2.000.000)
| Kolon | Tip | Null | Kural |
|---|---|---|---|
| `OrderId` | int | — | PK (clustered) · > 0 |
| `OrderNo` | varchar(15) | — | UNIQUE · `ZN-YYYY-NNNNNNN` · YYYY = `YEAR(OrderDate)` |
| `CustomerId` | int | — | FK → Customers |
| `OrderDate` | datetime2(0) | — | ≥ 2020-01-01 · CreatedAt yerine (D21) |
| `Status` | tinyint | — | 1 Hazırlanıyor · 2 Kargoda · 3 Teslim Edildi · 4 İptal · 5 İade |
| `ShipCityId` | tinyint | — | FK → Cities · **sipariş anındaki** teslimat ili |
| `ShipAddressLine` | nvarchar(200) | — | **Sipariş anındaki** teslimat adresi (D20) |
| `Subtotal` | decimal(18,2) | — | > 0 · = Σ `LineTotal` |
| `DiscountAmount` | decimal(18,2) | — | ≥ 0 · ≤ `Subtotal` |
| `ShippingFee` | decimal(18,2) | — | ≥ 0 |
| `TotalAmount` | decimal(18,2) | hesaplanan | `Subtotal − DiscountAmount + ShippingFee` · PERSISTED |
| `ShippedAt` | datetime2(0) | ✓ | durum kuralına bağlı · ≥ `OrderDate` |
| `DeliveredAt` | datetime2(0) | ✓ | durum kuralına bağlı · ≥ `ShippedAt` |

**Durum–tarih kuralı** (`CK_Orders_StatusDates`):

| Status | ShippedAt | DeliveredAt |
|---|---|---|
| 1 Hazırlanıyor | NULL | NULL |
| 2 Kargoda | dolu | NULL |
| 3 Teslim Edildi | dolu | dolu |
| 4 İptal | NULL (iptal kargodan önce) | NULL |
| 5 İade | dolu | dolu |

### OrderDetails — sipariş kalemleri (~3.500.000)
| Kolon | Tip | Null | Kural |
|---|---|---|---|
| `OrderId` | int | — | **PK (1)** · FK → Orders |
| `LineNumber` | tinyint | — | **PK (2)** · ≥ 1 |
| `ProductId` | int | — | FK → Products |
| `Quantity` | smallint | — | 1–999 |
| `UnitPrice` | decimal(18,2) | — | > 0 · **satış anındaki** fiyat |
| `LineTotal` | decimal(18,2) | hesaplanan | `Quantity × UnitPrice` · PERSISTED |

**Bileşik anahtar `(OrderId, LineNumber)`** clustered'dır. Bir siparişin kalemleri diskte bir arada durur; sipariş detay çekmecesi ve `Orders` JOIN'i tek aralık okumasıyla çalışır. Ayrıca yapay bir kimlik kolonu gerekmez. Bunun karşılığında `ProductId`'ye göre yapılan raporlar için F4'te nonclustered indeks gerekecektir.

### Payments — ödemeler (sipariş başına tek)
| Kolon | Tip | Null | Kural |
|---|---|---|---|
| `PaymentId` | int | — | PK · > 0 |
| `OrderId` | int | — | FK → Orders · **UNIQUE** |
| `Method` | tinyint | — | 1 Kredi Kartı · 2 Banka Kartı · 3 Havale/EFT · 4 Kapıda Ödeme · 5 Dijital Cüzdan |
| `Status` | tinyint | — | 1 Beklemede · 2 Tahsil Edildi · 3 İade Edildi · 4 İptal |
| `Amount` | decimal(18,2) | — | ≥ 0 · = `Orders.TotalAmount` |
| `PaidAt` | datetime2(0) | ✓ | |
| `RefundedAt` | datetime2(0) | ✓ | ≥ `PaidAt` |

**Ödeme durumu kuralları:**

| Status | PaidAt | RefundedAt | Ek kural |
|---|---|---|---|
| 1 Beklemede | NULL | NULL | yalnız **Kapıda Ödeme** |
| 2 Tahsil Edildi | dolu | NULL | |
| 3 İade Edildi | dolu | dolu (≥ PaidAt) | tam iade (kısmi iade yok, D27) |
| 4 İptal | NULL | NULL | hiç tahsil edilmedi |

### SeedRuns — veri üretim kaydı
`SeedRunId` (IDENTITY) · `SeedValue` · `AnchorDate` · `MonthsCovered` (1–120) · `ScriptVersion` · `Status` (`Running`/`Completed`/`Failed`, varsayılan `Running`) · `StartedAt` (varsayılan `SYSUTCDATETIME()`) · `CompletedAt` (Running ise NULL, değilse dolu ve ≥ StartedAt) · tablo başına satır sayıları · `Notes`.

## 4. Finansal hesaplamalar

| Kavram | Tanım | Nerede |
|---|---|---|
| `LineTotal` | `Quantity × UnitPrice` | hesaplanan kolon |
| `Subtotal` | Σ `LineTotal` | saklanan kolon + tutarlılık kontrolü |
| `TotalAmount` | `Subtotal − DiscountAmount + ShippingFee` | hesaplanan kolon |
| `Payments.Amount` | = `TotalAmount` | saklanan kolon + tutarlılık kontrolü |
| **Ciro** | Σ `LineTotal`, `Orders.Status NOT IN (4, 5)` · indirim ve kargo hariç | sorgu (R1) |
| **Net Tahsilat** | Σ `Payments.Amount`, `Payments.Status = 2` | sorgu (D26) |
| Bekleyen tahsilat | Σ `Amount`, `Status = 1` | sorgu |
| İade edilen tutar | Σ `Amount`, `Status = 3` | sorgu |

İptal ve iade edilen siparişler **ciroya da net tahsilata da girmez**: siparişin durumu (4/5) ciroyu dışlar, ödemenin durumu (İptal/İade) tahsilatı dışlar.

**Sipariş durumu ile ödeme durumunun beklenen eşleşmesi** (tablolar arası, 07'de doğrulanır):

| Sipariş | İzin verilen ödeme durumu |
|---|---|
| 1 Hazırlanıyor · 2 Kargoda | Tahsil Edildi (online) · Beklemede (yalnız Kapıda Ödeme) |
| 3 Teslim Edildi | Tahsil Edildi |
| 4 İptal | İptal (tahsil edilmemiş) · İade Edildi (tahsil edilip geri ödenmiş) |
| 5 İade | İade Edildi |

## 5. Veri bütünlüğü ve doğrulama yöntemi

| Katman | Yöntem | Kapsam |
|---|---|---|
| Tek satır | **CHECK** kısıtları | Aralıklar, biçimler, negatif tutar, indirim ≤ ara toplam, durum–tarih ve ödeme durumu kuralları |
| Tek satır | **Hesaplanan PERSISTED** kolonlar | `LineTotal`, `TotalAmount` hiç tutarsız olamaz |
| Tablolar arası anahtar | **FK** (NO ACTION) + **UNIQUE** | İlişki bütünlüğü, sipariş başına tek ödeme |
| Tablolar arası toplam/durum | **`database/07_consistency_checks.sql`** (F2 ✅, 19 HATA kuralı) | Aşağıdaki listede |
| Şema | `01_schema.sql` doğrulama bölümü | Kolon/tip/null/hesaplanan/kısıt adı birebir; güvenilmeyen kısıt yok; beklenmeyen indeks yok |
| Kısıtlar | `database/tests/01_schema_integrity_tests.sql` | 57 test, transaction + ROLLBACK |

**Neden tablolar arası kurallar için trigger yok?** Trigger veya CHECK içinde fonksiyon kullanmak, 2M+ satırlık toplu üretimi satır satır yavaşlatır ve veri salt okunur olduğu için kazanç sağlamaz. Bu kurallar her veri üretiminden sonra set tabanlı sorgularla bir kez doğrulanır (D28).

**07_consistency_checks.sql'in doğruladığı kural grupları (F2'de C01–C19 olarak uygulandı; sonuçlar [data-generation.md](data-generation.md) §5), her biri "ihlal sayısı = 0" olarak:**
1. `Orders.Subtotal = Σ OrderDetails.LineTotal`
2. Her siparişin en az bir kalemi var.
3. Her siparişin tam bir ödemesi var ve `Payments.Amount = Orders.TotalAmount`.
4. Sipariş durumu ile ödeme durumu eşleşmesi (yukarıdaki tablo).
5. `PaidAt ≥ OrderDate`; Kapıda Ödeme tahsil edildiyse `PaidAt = DeliveredAt`.
6. SKU öneki = kategori kodu.
7. Hacimler (D7) ve `SeedRuns` satır sayıları = gerçek sayılar.

## 6. İndeksler, prosedürler ve erişim

**Kısıt indeksleri (F1):** 8 clustered PK + 8 UNIQUE (`Cities.Name`, `Categories.Code`, `Categories.Name`, `Products.Sku`, `Customers.CustomerNo`, `Customers.Email`, `Orders.OrderNo`, `Payments.OrderId`). FK kolonlarında ayrı indeks yoktur.

**Performans indeksleri (F4, [04_indexes.sql](../database/04_indexes.sql) `Profile=FINAL`):**

| İndeks | Tür | Kolonlar | Sorgu |
|---|---|---|---|
| `IX_Orders_ShipCity_Status_OrderDate` | Nonclustered rowstore | `(ShipCityId, Status, OrderDate DESC, OrderId DESC)` | Order Explorer |
| `NCCI_Orders` | Nonclustered columnstore | `OrderId, OrderDate, Status, CustomerId, Subtotal` | KPI, tekrar alışveriş, kategori (sipariş filtresi) |
| `NCCI_OrderDetails` | Nonclustered columnstore | `OrderId, ProductId, Quantity, UnitPrice` | Kategori cirosu |

`LineTotal` hesaplanan kolon olduğu için columnstore'a alınamaz; sorgular tanımını (`Quantity × UnitPrice`) kullanır (D47). Ölçümler ve alınmayan adaylar: [performance.md](performance.md) §7. `01_schema.sql` doğrulaması `IX_%`/`NCCI_%` indekslerini kendi kapsamı dışında sayar (D54).

**Stored procedure'ler (F4, [05_procedures.sql](../database/05_procedures.sql)):**

| Prosedür | Parametreler | Sonuç kolonları |
|---|---|---|
| `dbo.usp_GetDashboardKpis` | `@StartDate date, @EndDate date` | `TotalOrders, Revenue, CustomerCount, RevenueOrders, AverageBasket` |
| `dbo.usp_SearchOrders` | `@StartDate, @EndDate, @CityId tinyint, @Status tinyint, @PageNumber int = 1, @PageSize int = 50` | `OrderId, OrderNo, CustomerName, CityName, OrderDate, TotalAmount, PaymentMethod, Status` |
| `dbo.usp_GetTopCategories` | `@StartDate, @EndDate` | `CategoryId, CategoryName, Revenue, UnitsSold, OrderCount` |
| `dbo.usp_GetRepeatCustomerRate` | `@StartDate, @EndDate` | `PurchasingCustomers, RepeatCustomers, RepeatRatePct` |

**Genel Bakış prosedürleri (F7, D87, [09_dashboard_procedures.sql](../database/09_dashboard_procedures.sql)):** tablo, kolon, indeks ve mevcut 4 prosedür değişmedi; betik yeniden çalıştırılabilir (`CREATE OR ALTER`), `SelfTest=1` geçici `WITHOUT LOGIN` kullanıcıyla yetkiyi sınar (7/7).

| Prosedür | Parametreler | Sonuç kolonları | Kaynak · kural |
|---|---|---|---|
| `dbo.usp_GetDataCoverage` | — | `FirstOrderDate, LastOrderDate, TotalOrders` | `Orders` MIN/MAX/COUNT; boş tabloda tarihler NULL |
| `dbo.usp_GetMonthlySalesTrend` | `@StartDate, @EndDate` | `Year, Month, OrderCount, Revenue, RevenueOrders` | `Orders`, yıl/ay grubu; ciro = `Subtotal` (durum 4/5 hariç; `Subtotal` = Σ `LineTotal`, tutarlılık kuralı) · yalnız verili aylar |
| `dbo.usp_GetTopCities` | `@StartDate, @EndDate` | `CityId, CityName, Revenue, OrderCount, RevenueSharePct` | `Orders.ShipCityId` (teslimat ili) + `Cities`; ilk 10, pay paydası 81 il |
| `dbo.usp_GetOrderStatusDistribution` | `@StartDate, @EndDate` | `Status, OrderCount, SharePct` | Her zaman 5 satır (1–5); bütün siparişler; sipariş yoksa `SharePct` NULL |
| `dbo.usp_GetTopProducts` | `@StartDate, @EndDate` | `ProductId, Sku, ProductName, CategoryName, UnitsSold, Revenue, RevenueSharePct` | `Orders` + `OrderDetails` (Σ `Quantity × UnitPrice`, durum 4/5 hariç) + `Products` + `Categories`; ilk 10 |
| `dbo.usp_GetTopProductsByUnits` | `@StartDate, @EndDate` | `ProductId, Sku, ProductName, CategoryName, UnitsSold, Revenue, RevenueSharePct` | Aynı R1 filtresi ve ciro paydası; `UnitsSold DESC, ProductId` ile bağımsız ilk 10 (D11) |

Tarih alan dördünde 50701–50703 doğrulaması ve `OPTION (OPTIMIZE FOR UNKNOWN)` vardır (D78 dersi). Doğruluk: bağımsız referans sorgularıyla 49/49 ([F7_verify.txt](perf/results/F7_verify.txt)), entegrasyon testlerinde SHA-256.

**Sipariş Yönetimi nesneleri (F8, D105–D109, D112, D114, [10_order_explorer_procedures.sql](../database/10_order_explorer_procedures.sql)):** tablo, kolon ve indeks **değişmedi**, yeni indeks yok; önceki 9 prosedür değişmedi; `CREATE OR ALTER`, `SelfTest=1` (7/7). Dinamik SQL yok.

| Nesne | Parametreler | Sonuç | Kural |
|---|---|---|---|
| `dbo.ufn_FilterOrders` (satır içi TVF) | tarih, sipariş no aralığı, il, durum, sipariş no / müşteri no öneki, kaçışlanmış ad kalıbı, tutar sınırları | `OrderId` + sıralama kolonları | **Tek filtre tanımı** (D105); SP'ler bunu kullanır, rol fonksiyonu doğrudan çağıramaz |
| `dbo.usp_ExploreOrders` | `@StartDate, @EndDate` + `@CityId, @Status, @OrderNo varchar(15), @CustomerNo varchar(11), @CustomerName nvarchar(100), @MinAmount, @MaxAmount decimal(18,2)` (hepsi isteğe bağlı) + `@SortBy tinyint, @SortDesc bit, @PageNumber, @PageSize` | Sayfa satırları (sipariş, müşteri, il, tarih, tutar, ödeme yöntemi, durum) | OFFSET/FETCH; tarih sıralaması `OrderId` ile (D108); `OPTION (RECOMPILE)` |
| `dbo.usp_ExploreOrdersSummary` | aynı filtreler | `TotalCount, TotalAmount, DeliveredCount, CancelledCount, ReturnedCount` | Ortalama ve R11 Business'ta hesaplanır |
| `dbo.usp_ExportOrders` | aynı filtreler + `@SortBy, @SortDesc, @MaxRows int = 10000` | CSV satırları (ödeme durumu, ara toplam, indirim, kargo dahil) | En fazla 10.000; ekranla aynı sıra; `OPTION (RECOMPILE, LOOP JOIN)` (D114) |
| `dbo.usp_GetOrderDetail` | `@OrderId int` | 2 sonuç kümesi: sipariş + müşteri + teslimat adresi + ödeme · kalemler | Yoksa boş küme (API 404) |

Tarih penceresi NCCI üzerinden `OrderId` aralığına çevrilir (D107); tutar sınırları yerel değişkenden geçer (D112, SQL 2022 RTM 8114 hatası).
**D108 kapısı:** tarih sıralaması `OrderId` ile okunur; bu yalnız **mevcut sentetik veride** doğrudur (`OrderId` IDENTITY değil, sırayı zorlayan kısıt yok). Betik, `:on error exit` altında **ilk `CREATE OR ALTER`'dan önce** ters sırayı sayar; 0 değilse 50713 ile durur ve mevcut nesneler değişmez (F8.2-A).
Ölçüm: [performance.md](performance.md) §14. F8 ölçümleri sırasında SQL Server `AUTO_CREATE_STATISTICS` ile `Orders.TotalAmount` üzerinde otomatik istatistik `_WA_Sys_0000000B_4F7CD00D` oluşturdu (veritabanı ayarının doğal sonucu; elle oluşturulmadı, şema değişikliği değil).
**Plan kararlılığı (F6.2, D78):** F4'ün tarih aralığı alan üç rapor prosedürünün (`usp_GetDashboardKpis`, `usp_GetTopCategories`, `usp_GetRepeatCustomerRate`) ana SELECT'inde `OPTION (OPTIMIZE FOR UNKNOWN)` vardır — plan ilk çağrının aralığına göre derlenmez (parameter sniffing, TD15). `usp_SearchOrders`'ta yoktur. F6.2 öncesi tanımların bağımsız yedeği: [F62_rollback_procedures.sql](../database/rollback/F62_rollback_procedures.sql).

**Sales Intelligence prosedürleri (F9-A, D117–D118, [11_sales_intelligence_procedures.sql](../database/11_sales_intelligence_procedures.sql)):** tablo, kolon ve indeks **değişmedi**; önceki 13 prosedür değişmedi (tanım hash'leri önce/sonra aynı); `CREATE OR ALTER`, `SelfTest=1` (5/5). Dinamik SQL yok; 50701–50703 ve `OPTION (OPTIMIZE FOR UNKNOWN)` (TD15).

| Prosedür | Parametreler | Sonuç kolonları | Kaynak · kural |
|---|---|---|---|
| `dbo.usp_GetTopCustomers` | `@StartDate, @EndDate` | `CustomerId, CustomerNo, CustomerName, Segment, CityId, CityName, Revenue, OrderCount, AverageBasket, RevenueSharePct, LastOrderDate` | `Orders` (Σ `Subtotal`, durum 4/5 hariç) + `Customers` + `Cities` (güncel il); ilk 20, pay paydası aralığın toplam cirosu |
| `dbo.usp_GetCategoryMonthlySales` | `@StartDate, @EndDate` | `Year, Month, CategoryId, CategoryName, Revenue, UnitsSold, CategoryRank, CategoryRevenue, CategoryRevenueSharePct` | `Orders` + `OrderDetails` (Σ `Quantity × UnitPrice`) + `Products` + `Categories`; aralık cirosuna göre ilk 5 kategori, yalnız verili (ay, kategori) satırları |

S2, S4, S5 ve S6 yeni prosedür istemedi (D119). Doğruluk: bağımsız referansla 6/6 hash ([F9_verify.txt](perf/results/F9_verify.txt)).

**D11 eklemesi (F10-B1, [12_top_products_by_units.sql](../database/12_top_products_by_units.sql)):** mevcut ciro sıralı prosedür değişmedi; yeni prosedür yalnız satış adedi DESC + `ProductId` eşitlik sıralaması için kullanılır. Şema/indeks değişmez; `SelfTest=1` sonucu 3/3; rol erişimi yalnız `app_salespulse_reader` içindir.

Doğrulama hataları (`THROW`): 50701 tarih zorunlu · 50702 tarih sırası · 50703 aralık > 1.100 gün · 50704 il/durum zorunlu · 50705 durum 1–5 · 50706 PageSize ∉ {25, 50, 100} · 50707 PageNumber 1–100.000 · **F8:** 50713 D108 değişmezi (tarih sıralaması OrderId sırasıyla aynı olmalı) · 50720 sıralama beyaz listesi · 50721 tutar · 50722 arama · 50723 sipariş id · 50724 CSV sınırı · 50725 il.

**Erişim (F4, [08_app_login.sql](../database/08_app_login.sql); F7'de +5, F8'de +4, F9-A'da +2, F10-B1'de +1):** rol `app_salespulse_reader` = yalnız bu **16** prosedürde `EXECUTE` (F4'ün 4'ü + F7'nin 5'i + F8'in 4'ü + F9-A'nın 2'si + D11'in 1'i; fonksiyonda izin yok; F7/F8/F9/D11 izinleri yalnız bu role verildi, yeni login/kullanıcı yok); dbo şemasında `INSERT/UPDATE/DELETE/ALTER` **DENY**; tablolara doğrudan `SELECT` yok (prosedürler sahiplik zinciriyle okur). Login `salespulse_app` onay bekliyor (D52).

## 7. Çalıştırma

```powershell
sqlcmd -S "MEHMET\SQLEXPRESS" -E -I -C -b -f 65001 -v DatabaseName=ZoeNurAnalyticsDb -i database\01_schema.sql
# Kısıt testleri: yalnız BOŞ şemada → test veritabanında
sqlcmd -S "MEHMET\SQLEXPRESS" -E -I -C -b -f 65001 -v DatabaseName=ZoeNurAnalyticsTestDb -i database\01_schema.sql
sqlcmd -S "MEHMET\SQLEXPRESS" -E -I -C -b -f 65001 -d ZoeNurAnalyticsTestDb -i database\tests\01_schema_integrity_tests.sql
```

`-f 65001` zorunludur (Türkçe karakterler). `DatabaseName` zorunludur ve yalnız `ZoeNurAnalyticsDb` veya `ZoeNurAnalyticsTestDb` olabilir (D36). Şema script'i tekrar çalıştırılabilir; şema aynıysa hiçbir şey değiştirmez. Veri üretimi ve kontrol komutları: [README](../README.md#veritabanı).

> Not: Test veritabanında F2 pilotu (90.000 sipariş) kalıcı olarak duruyor. Kısıt testlerini yeniden çalıştırmak için tabloların boş olması gerekir; bu da test veritabanındaki pilot verinin kaldırılmasını gerektirir ve **ayrı onay** ister.
