/* =====================================================================
   Q01 — Dashboard KPI Summary · OPTIMIZED (F4, aşama B)
   Tanımlar baseline ile AYNI (R1, D39). Fark yalnız hesap yolunda:

   1) Sipariş düzeyinde toplama (D46): Ciro = Σ LineTotal, burada sipariş başına saklanan
      Orders.Subtotal (= Σ LineTotal; 07_consistency_checks C07 her üretimde 0 ihlal) üzerinden toplanır.
      → OrderDetails hiç okunmaz, kalem JOIN'inin sipariş çoğaltması ortadan kalkar.
   2) COUNT(DISTINCT …) yok: önce müşteri başına gruplanır (iç sorgu), dış sorguda
      müşteri sayısı = grup sayısı. Tek geçiş, Table Spool yok.

   Parametreler: @StartDate date, @EndDate date (bitiş günü dahil)
   ===================================================================== */
DECLARE @Q01B_Sql nvarchar(max) = N'/*SP:Q01B*/
SELECT SUM(c.Orders)                                                   AS TotalOrders,
       SUM(c.Revenue)                                                  AS Revenue,
       COUNT(*)                                                        AS CustomerCount,
       SUM(c.RevenueOrders)                                            AS RevenueOrders,
       CAST(SUM(c.Revenue) / NULLIF(SUM(c.RevenueOrders), 0) AS decimal(18,2)) AS AverageBasket
FROM (
    SELECT o.CustomerId,
           COUNT(*)                                                     AS Orders,
           SUM(CASE WHEN o.Status NOT IN (4, 5) THEN o.Subtotal ELSE 0 END) AS Revenue,
           SUM(CASE WHEN o.Status NOT IN (4, 5) THEN 1 ELSE 0 END)          AS RevenueOrders
    FROM dbo.Orders o
    WHERE o.OrderDate >= @StartDate
      AND o.OrderDate <  DATEADD(day, 1, @EndDate)
    GROUP BY o.CustomerId
) c;';
