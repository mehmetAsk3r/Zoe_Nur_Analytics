/* =====================================================================
   SalesPulse (ZoeNur Analytics) — 07_consistency_checks.sql
   F2 · Tablolar arası finansal ve ilişkisel tutarlılık (D28). VERİ DEĞİŞTİRMEZ.

   Çalıştırma:
     sqlcmd -S "MEHMET\SQLEXPRESS" -E -I -C -b -f 65001 -d ZoeNurAnalyticsDb -i database\07_consistency_checks.sql

   Her HATA kuralının beklenen ihlal sayısı 0'dır; biri bile 0 değilse script hata kodu döner.
   BİLGİ satırları raporlanır, sınanmaz. Referans tarih: son tamamlanan SeedRuns.AnchorDate.
   ===================================================================== */

:on error exit
SET NOCOUNT ON;
GO

IF DB_NAME() NOT IN (N'ZoeNurAnalyticsDb', N'ZoeNurAnalyticsTestDb')
    THROW 50200, N'Kontroller yalnız ZoeNurAnalyticsDb veya ZoeNurAnalyticsTestDb üzerinde çalışır.', 1;
GO

DECLARE @Anchor datetime2(0) = (SELECT TOP (1) CAST(AnchorDate AS datetime2(0)) FROM dbo.SeedRuns WHERE Status = 'Completed' ORDER BY SeedRunId DESC);
IF @Anchor IS NULL THROW 50201, N'Tamamlanmış bir SeedRuns kaydı yok.', 1;

DECLARE @R TABLE (Id int IDENTITY, RuleId nvarchar(12), Kind nvarchar(6), Description nvarchar(200), Value decimal(19,2));

/* ---------- İlişkisel ---------- */
INSERT @R SELECT N'C01', N'HATA', N'Kalemi olmayan sipariş', COUNT(*) FROM dbo.Orders o WHERE NOT EXISTS (SELECT 1 FROM dbo.OrderDetails d WHERE d.OrderId = o.OrderId);
INSERT @R SELECT N'C02', N'HATA', N'Ödemesi olmayan sipariş', COUNT(*) FROM dbo.Orders o WHERE NOT EXISTS (SELECT 1 FROM dbo.Payments p WHERE p.OrderId = o.OrderId);
INSERT @R SELECT N'C03', N'HATA', N'Yetim kayıt (kalem→sipariş/ürün, ödeme→sipariş, sipariş→müşteri/il, müşteri→il, ürün→kategori)',
    (SELECT COUNT(*) FROM dbo.OrderDetails d WHERE NOT EXISTS (SELECT 1 FROM dbo.Orders o WHERE o.OrderId = d.OrderId))
  + (SELECT COUNT(*) FROM dbo.OrderDetails d WHERE NOT EXISTS (SELECT 1 FROM dbo.Products p WHERE p.ProductId = d.ProductId))
  + (SELECT COUNT(*) FROM dbo.Payments p WHERE NOT EXISTS (SELECT 1 FROM dbo.Orders o WHERE o.OrderId = p.OrderId))
  + (SELECT COUNT(*) FROM dbo.Orders o WHERE NOT EXISTS (SELECT 1 FROM dbo.Customers c WHERE c.CustomerId = o.CustomerId))
  + (SELECT COUNT(*) FROM dbo.Orders o WHERE NOT EXISTS (SELECT 1 FROM dbo.Cities c WHERE c.CityId = o.ShipCityId))
  + (SELECT COUNT(*) FROM dbo.Customers c WHERE NOT EXISTS (SELECT 1 FROM dbo.Cities ci WHERE ci.CityId = c.CityId))
  + (SELECT COUNT(*) FROM dbo.Products p WHERE NOT EXISTS (SELECT 1 FROM dbo.Categories k WHERE k.CategoryId = p.CategoryId));
INSERT @R SELECT N'C04', N'HATA', N'Güvenilmeyen veya devre dışı FK/CHECK',
    (SELECT COUNT(*) FROM sys.foreign_keys WHERE is_not_trusted = 1 OR is_disabled = 1)
  + (SELECT COUNT(*) FROM sys.check_constraints WHERE is_not_trusted = 1 OR is_disabled = 1);
INSERT @R SELECT N'C05', N'HATA', N'Yinelenen iş anahtarı (OrderNo, Sku, CustomerNo, Email, Payments.OrderId)',
    (SELECT COUNT(*) FROM (SELECT OrderNo FROM dbo.Orders GROUP BY OrderNo HAVING COUNT(*) > 1) x)
  + (SELECT COUNT(*) FROM (SELECT Sku FROM dbo.Products GROUP BY Sku HAVING COUNT(*) > 1) x)
  + (SELECT COUNT(*) FROM (SELECT CustomerNo FROM dbo.Customers GROUP BY CustomerNo HAVING COUNT(*) > 1) x)
  + (SELECT COUNT(*) FROM (SELECT Email FROM dbo.Customers GROUP BY Email HAVING COUNT(*) > 1) x)
  + (SELECT COUNT(*) FROM (SELECT OrderId FROM dbo.Payments GROUP BY OrderId HAVING COUNT(*) > 1) x);
INSERT @R SELECT N'C06', N'HATA', N'SKU öneki ≠ kategori kodu', COUNT(*)
    FROM dbo.Products p JOIN dbo.Categories k ON k.CategoryId = p.CategoryId WHERE SUBSTRING(p.Sku, 5, 3) <> k.Code;

/* ---------- Finansal ---------- */
INSERT @R SELECT N'C07', N'HATA', N'Subtotal ≠ Σ LineTotal', COUNT(*)
    FROM dbo.Orders o JOIN (SELECT OrderId, SUM(LineTotal) AS S FROM dbo.OrderDetails GROUP BY OrderId) d ON d.OrderId = o.OrderId
    WHERE o.Subtotal <> d.S;
INSERT @R SELECT N'C08', N'HATA', N'TotalAmount ≠ Subtotal − DiscountAmount + ShippingFee', COUNT(*)
    FROM dbo.Orders WHERE TotalAmount <> Subtotal - DiscountAmount + ShippingFee;
INSERT @R SELECT N'C09', N'HATA', N'Geçersiz tutar (indirim > ara toplam, negatif tutar, LineTotal ≠ adet × fiyat)',
    (SELECT COUNT(*) FROM dbo.Orders WHERE DiscountAmount > Subtotal OR DiscountAmount < 0 OR ShippingFee < 0 OR Subtotal <= 0)
  + (SELECT COUNT(*) FROM dbo.OrderDetails WHERE LineTotal <> Quantity * UnitPrice OR UnitPrice <= 0 OR Quantity <= 0)
  + (SELECT COUNT(*) FROM dbo.Payments WHERE Amount < 0);
INSERT @R SELECT N'C10', N'HATA', N'Ödeme tutarı ≠ sipariş TotalAmount', COUNT(*)
    FROM dbo.Payments p JOIN dbo.Orders o ON o.OrderId = p.OrderId WHERE p.Amount <> o.TotalAmount;
INSERT @R SELECT N'C11', N'HATA', N'Sipariş–ödeme durum eşleşmesi ihlali (database-schema.md §4)', COUNT(*)
    FROM dbo.Payments p JOIN dbo.Orders o ON o.OrderId = p.OrderId
    WHERE NOT (   (o.Status IN (1, 2) AND (p.Status = 2 OR (p.Status = 1 AND p.Method = 4)))
               OR (o.Status = 3 AND p.Status = 2)
               OR (o.Status = 4 AND p.Status IN (3, 4))
               OR (o.Status = 5 AND p.Status = 3));
INSERT @R SELECT N'C12', N'HATA', N'İptal/iade siparişte başarılı tahsilat (Captured)', COUNT(*)
    FROM dbo.Payments p JOIN dbo.Orders o ON o.OrderId = p.OrderId WHERE o.Status IN (4, 5) AND p.Status = 2;

/* ---------- Tarih ---------- */
INSERT @R SELECT N'C13', N'HATA', N'Kronoloji ihlali (kargo < sipariş, teslim < kargo, ödeme < sipariş, iade < ödeme)',
    (SELECT COUNT(*) FROM dbo.Orders WHERE ShippedAt < OrderDate OR DeliveredAt < ShippedAt)
  + (SELECT COUNT(*) FROM dbo.Payments p JOIN dbo.Orders o ON o.OrderId = p.OrderId WHERE p.PaidAt < o.OrderDate OR p.RefundedAt < p.PaidAt);
INSERT @R SELECT N'C14', N'HATA', N'Kapıda ödeme tahsil edildi ama PaidAt ≠ DeliveredAt', COUNT(*)
    FROM dbo.Payments p JOIN dbo.Orders o ON o.OrderId = p.OrderId
    WHERE p.Method = 4 AND p.Status IN (2, 3) AND (o.DeliveredAt IS NULL OR p.PaidAt <> o.DeliveredAt);
INSERT @R SELECT N'C15', N'HATA', N'Referans tarihten (AnchorDate) sonraki tarih',
    (SELECT COUNT(*) FROM dbo.Orders WHERE OrderDate >= @Anchor OR ShippedAt >= @Anchor OR DeliveredAt >= @Anchor)
  + (SELECT COUNT(*) FROM dbo.Payments WHERE PaidAt >= @Anchor OR RefundedAt >= @Anchor);
INSERT @R SELECT N'C16', N'HATA', N'Durum–tarih tutarsızlığı', COUNT(*) FROM dbo.Orders
    WHERE NOT (   (Status IN (1, 4) AND ShippedAt IS NULL AND DeliveredAt IS NULL)
               OR (Status = 2 AND ShippedAt IS NOT NULL AND DeliveredAt IS NULL)
               OR (Status IN (3, 5) AND ShippedAt IS NOT NULL AND DeliveredAt IS NOT NULL));
INSERT @R SELECT N'C17', N'HATA', N'Sipariş no yılı ≠ sipariş yılı', COUNT(*) FROM dbo.Orders WHERE SUBSTRING(OrderNo, 4, 4) <> CONVERT(char(4), YEAR(OrderDate));

/* ---------- Hacim ---------- */
DECLARE @Last TABLE (OrdersCount int, OrderDetailsCount int, PaymentsCount int, CustomersCount int, ProductsCount int);
INSERT @Last SELECT TOP (1) OrdersCount, OrderDetailsCount, PaymentsCount, CustomersCount, ProductsCount FROM dbo.SeedRuns WHERE Status = 'Completed' ORDER BY SeedRunId DESC;
INSERT @R SELECT N'C18', N'HATA', N'Son SeedRuns sayıları ≠ gerçek satır sayıları',
    (SELECT COUNT(*) FROM @Last l WHERE l.OrdersCount <> (SELECT COUNT(*) FROM dbo.Orders) OR l.OrderDetailsCount <> (SELECT COUNT(*) FROM dbo.OrderDetails)
                                     OR l.PaymentsCount <> (SELECT COUNT(*) FROM dbo.Payments) OR l.CustomersCount <> (SELECT COUNT(*) FROM dbo.Customers)
                                     OR l.ProductsCount <> (SELECT COUNT(*) FROM dbo.Products));
IF DB_NAME() = N'ZoeNurAnalyticsDb'
    INSERT @R SELECT N'C19', N'HATA', N'Case hacimleri (Orders ≥ 2M; 100K müşteri; 5K ürün; 30 kategori; 81 il; ödeme = sipariş; kalem 3,2M–3,8M)',
        CASE WHEN (SELECT COUNT(*) FROM dbo.Orders) >= 2000000 THEN 0 ELSE 1 END
      + CASE WHEN (SELECT COUNT(*) FROM dbo.Customers) = 100000 THEN 0 ELSE 1 END
      + CASE WHEN (SELECT COUNT(*) FROM dbo.Products) = 5000 THEN 0 ELSE 1 END
      + CASE WHEN (SELECT COUNT(*) FROM dbo.Categories) = 30 THEN 0 ELSE 1 END
      + CASE WHEN (SELECT COUNT(*) FROM dbo.Cities) = 81 THEN 0 ELSE 1 END
      + CASE WHEN (SELECT COUNT(*) FROM dbo.Payments) = (SELECT COUNT(*) FROM dbo.Orders) THEN 0 ELSE 1 END
      + CASE WHEN (SELECT COUNT(*) FROM dbo.OrderDetails) BETWEEN 3200000 AND 3800000 THEN 0 ELSE 1 END;

/* ---------- Bilgi ---------- */
INSERT @R SELECT N'I01', N'BİLGİ', N'Ciro (Σ LineTotal, iptal/iade hariç) ₺', SUM(d.LineTotal)
    FROM dbo.OrderDetails d JOIN dbo.Orders o ON o.OrderId = d.OrderId WHERE o.Status NOT IN (4, 5);
INSERT @R SELECT N'I02', N'BİLGİ', N'Net tahsilat (Captured) ₺', SUM(Amount) FROM dbo.Payments WHERE Status = 2;
INSERT @R SELECT N'I03', N'BİLGİ', N'Bekleyen tahsilat (kapıda ödeme) ₺', ISNULL(SUM(Amount), 0) FROM dbo.Payments WHERE Status = 1;
INSERT @R SELECT N'I04', N'BİLGİ', N'İade edilen tutar ₺', ISNULL(SUM(Amount), 0) FROM dbo.Payments WHERE Status = 3;
INSERT @R SELECT N'I05', N'BİLGİ', N'Müşterinin güncel adresinden farklı adrese giden sipariş', COUNT(*)
    FROM dbo.Orders o JOIN dbo.Customers c ON c.CustomerId = o.CustomerId WHERE o.ShipAddressLine <> c.AddressLine OR o.ShipCityId <> c.CityId;
INSERT @R SELECT N'I06', N'BİLGİ', N'Satış fiyatı ≠ güncel liste fiyatı olan kalem %', 100.0 * SUM(CASE WHEN d.UnitPrice <> p.ListPrice THEN 1 ELSE 0 END) / NULLIF(COUNT(*), 0)
    FROM dbo.OrderDetails d JOIN dbo.Products p ON p.ProductId = d.ProductId;

SELECT RuleId, Kind, CASE WHEN Kind = N'HATA' THEN CASE WHEN Value = 0 THEN N'PASS' ELSE N'FAIL' END ELSE N'—' END AS Result,
       Value, Description
FROM @R ORDER BY Id;

DECLARE @Failed int = (SELECT COUNT(*) FROM @R WHERE Kind = N'HATA' AND Value <> 0);
DECLARE @Total  int = (SELECT COUNT(*) FROM @R WHERE Kind = N'HATA');
PRINT CONCAT(N'Tutarlılık kuralları: ', @Total, N' · Başarılı: ', @Total - @Failed, N' · Başarısız: ', @Failed, N' · Referans tarih: ', CONVERT(varchar(10), @Anchor, 23));
IF @Failed > 0 THROW 50202, N'Tutarlılık kontrolleri BAŞARISIZ.', 1;
GO
