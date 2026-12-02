/* =====================================================================
   Q02 — Order Explorer · OPTIMIZED (F4, aşama B) — "deferred join"
   Kurallar baseline ile AYNI (D41): teslimat ili, TotalAmount, OrderDate DESC + OrderId DESC, OFFSET/FETCH.

   1) İç sorgu yalnız Orders'tan sayfanın OrderId'lerini seçer (filtre + sıralama + OFFSET/FETCH).
   2) Müşteri / il / ödeme JOIN'leri yalnız bu 50 satıra uygulanır
      (baseline'da derin sayfada atlanan 50.000 satırın hepsine uygulanıyordu).
   3) Dış ORDER BY aynı benzersiz anahtarla → satır sırası baseline ile aynı.

   Parametreler: @StartDate date, @EndDate date, @CityId tinyint, @Status tinyint, @PageNumber int, @PageSize int
   ===================================================================== */
DECLARE @Q02B_Sql nvarchar(max) = N'/*SP:Q02B*/
SELECT o.OrderId,
       o.OrderNo,
       c.Name       AS CustomerName,
       ci.Name      AS CityName,
       o.OrderDate,
       o.TotalAmount,
       p.Method     AS PaymentMethod,
       o.Status
FROM (
    SELECT po.OrderId
    FROM dbo.Orders po
    WHERE po.OrderDate >= @StartDate
      AND po.OrderDate <  DATEADD(day, 1, @EndDate)
      AND po.ShipCityId = @CityId
      AND po.Status     = @Status
    ORDER BY po.OrderDate DESC, po.OrderId DESC
    OFFSET (@PageNumber - 1) * @PageSize ROWS
    FETCH NEXT @PageSize ROWS ONLY
) pg
JOIN dbo.Orders o    ON o.OrderId    = pg.OrderId
JOIN dbo.Customers c ON c.CustomerId = o.CustomerId
JOIN dbo.Cities ci   ON ci.CityId    = o.ShipCityId
JOIN dbo.Payments p  ON p.OrderId    = o.OrderId
ORDER BY o.OrderDate DESC, o.OrderId DESC;';
