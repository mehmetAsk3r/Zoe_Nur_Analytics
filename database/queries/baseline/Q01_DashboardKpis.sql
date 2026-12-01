/* =====================================================================
   Q01 — Dashboard KPI Summary · BASELINE (F3, aşama A)
   Case §04: toplam sipariş · toplam ciro · toplam müşteri · ortalama sepet

   KPI tanımları (docs/decisions.md R1, D39):
     TotalOrders    = dönemdeki TÜM siparişler (her durum)
     Revenue        = Σ OrderDetails.LineTotal, iptal (4) ve iade (5) hariç
     CustomerCount  = dönemde sipariş veren TEKİL müşteri (her durum)
     RevenueOrders  = ciroya giren sipariş sayısı (iptal/iade hariç)
     AverageBasket  = Revenue / RevenueOrders
   Kalemlerle JOIN siparişi çoğalttığı için sayımlar COUNT(DISTINCT …) ile yapılır.

   Parametreler (uygulamadaki gibi sp_executesql ile; ortak imza 03_baseline_measure.sql'de):
     @StartDate date, @EndDate date (bitiş günü DAHİL)
   ===================================================================== */
DECLARE @Q01_Sql nvarchar(max) = N'/*SP:Q01*/
SELECT k.TotalOrders,
       k.Revenue,
       k.CustomerCount,
       k.RevenueOrders,
       CAST(k.Revenue / NULLIF(k.RevenueOrders, 0) AS decimal(18,2)) AS AverageBasket
FROM (
    SELECT COUNT(DISTINCT o.OrderId)                                              AS TotalOrders,
           SUM(CASE WHEN o.Status NOT IN (4, 5) THEN d.LineTotal ELSE 0 END)       AS Revenue,
           COUNT(DISTINCT o.CustomerId)                                           AS CustomerCount,
           COUNT(DISTINCT CASE WHEN o.Status NOT IN (4, 5) THEN o.OrderId END)    AS RevenueOrders
    FROM dbo.Orders o
    JOIN dbo.OrderDetails d ON d.OrderId = o.OrderId
    WHERE o.OrderDate >= @StartDate
      AND o.OrderDate <  DATEADD(day, 1, @EndDate)
) k;';
