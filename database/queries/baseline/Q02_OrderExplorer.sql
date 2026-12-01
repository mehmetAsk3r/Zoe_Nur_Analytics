/* =====================================================================
   Q02 — Order Explorer (sunucu taraflı sayfalama) · BASELINE (F3, aşama A)
   Case §05: sipariş no, müşteri, şehir, tarih, tutar, ödeme yöntemi, durum

   Kurallar:
     Şehir filtresi  = teslimat ili (Orders.ShipCityId, sipariş anı adresi — D20)
     Tutar           = Orders.TotalAmount (müşterinin ödediği — R1)
     Sıralama        = OrderDate DESC, OrderId DESC  (OrderId benzersiz ikinci anahtar → deterministik)
     Sayfalama       = OFFSET/FETCH (case §07)
     Ödeme yöntemi   = Payments.Method kodu (1 Kredi Kartı · 2 Banka Kartı · 3 Havale/EFT · 4 Kapıda · 5 Dijital Cüzdan)
   Her siparişin tam bir ödemesi ve müşterisi vardır (07: C02, C03) → JOIN satır çoğaltmaz.

   Parametreler: @StartDate date, @EndDate date, @CityId tinyint, @Status tinyint, @PageNumber int, @PageSize int
   ===================================================================== */
DECLARE @Q02_Sql nvarchar(max) = N'/*SP:Q02*/
SELECT o.OrderId,
       o.OrderNo,
       c.Name       AS CustomerName,
       ci.Name      AS CityName,
       o.OrderDate,
       o.TotalAmount,
       p.Method     AS PaymentMethod,
       o.Status
FROM dbo.Orders o
JOIN dbo.Customers c ON c.CustomerId = o.CustomerId
JOIN dbo.Cities ci   ON ci.CityId    = o.ShipCityId
JOIN dbo.Payments p  ON p.OrderId    = o.OrderId
WHERE o.OrderDate >= @StartDate
  AND o.OrderDate <  DATEADD(day, 1, @EndDate)
  AND o.ShipCityId = @CityId
  AND o.Status     = @Status
ORDER BY o.OrderDate DESC, o.OrderId DESC
OFFSET (@PageNumber - 1) * @PageSize ROWS
FETCH NEXT @PageSize ROWS ONLY;';
