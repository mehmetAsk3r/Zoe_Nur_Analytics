/* =====================================================================
   Q04 — Repeat Customer Rate · OPTIMIZED (F4, aşama B) — tek geçiş
   Tanımlar baseline ile AYNI (D40): satın alma = ciroya giren sipariş (iptal 4 / iade 5 hariç);
   tekrar eden = dönemde ≥ 2 satın alma.

   1) Orders dönem aralığında TEK kez okunur, müşteri başına gruplanır (GROUP BY).
   2) Durum filtresi WHERE'den HAVING'e taşınır: HAVING "en az bir satın alması olan müşteri"yi seçer
      (yalnız iptal/iade siparişi olan müşteriler elenir) → baseline'daki iki ayrı taramanın yerine geçer.
   3) Tekrar eden müşteri, aynı grupta koşullu sayımla (satın alma ≥ 2) bulunur.

   Parametreler: @StartDate date, @EndDate date
   ===================================================================== */
DECLARE @Q04B_Sql nvarchar(max) = N'/*SP:Q04B*/
SELECT COUNT(*)                                             AS PurchasingCustomers,
       SUM(CASE WHEN g.Purchases >= 2 THEN 1 ELSE 0 END)    AS RepeatCustomers,
       CAST(100.0 * SUM(CASE WHEN g.Purchases >= 2 THEN 1 ELSE 0 END) / NULLIF(COUNT(*), 0) AS decimal(5,2)) AS RepeatRatePct
FROM (
    SELECT o.CustomerId,
           SUM(CASE WHEN o.Status NOT IN (4, 5) THEN 1 ELSE 0 END) AS Purchases
    FROM dbo.Orders o
    WHERE o.OrderDate >= @StartDate
      AND o.OrderDate <  DATEADD(day, 1, @EndDate)
    GROUP BY o.CustomerId
    HAVING SUM(CASE WHEN o.Status NOT IN (4, 5) THEN 1 ELSE 0 END) >= 1
) g;';
