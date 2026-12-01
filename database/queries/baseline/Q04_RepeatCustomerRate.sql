/* =====================================================================
   Q04 — Repeat Customer Rate · BASELINE (F3, aşama A)
   Case §06: tekrar alışveriş yapan müşteri oranı (GROUP BY + HAVING — case §07)

   Satın alma        = ciroya giren sipariş (iptal 4 ve iade 5 hariç; R1 ile tutarlı — D40)
   PurchasingCustomers = dönemde en az 1 satın alması olan tekil müşteri
   RepeatCustomers     = dönemde en az 2 satın alması olan müşteri (HAVING COUNT(*) >= 2)
   RepeatRatePct       = 100 × RepeatCustomers / PurchasingCustomers

   Parametreler: @StartDate date, @EndDate date
   ===================================================================== */
DECLARE @Q04_Sql nvarchar(max) = N'/*SP:Q04*/
SELECT b.PurchasingCustomers,
       r.RepeatCustomers,
       CAST(100.0 * r.RepeatCustomers / NULLIF(b.PurchasingCustomers, 0) AS decimal(5,2)) AS RepeatRatePct
FROM (
    SELECT COUNT(DISTINCT o.CustomerId) AS PurchasingCustomers
    FROM dbo.Orders o
    WHERE o.OrderDate >= @StartDate
      AND o.OrderDate <  DATEADD(day, 1, @EndDate)
      AND o.Status NOT IN (4, 5)
) b
CROSS JOIN (
    SELECT COUNT(*) AS RepeatCustomers
    FROM (
        SELECT o.CustomerId
        FROM dbo.Orders o
        WHERE o.OrderDate >= @StartDate
          AND o.OrderDate <  DATEADD(day, 1, @EndDate)
          AND o.Status NOT IN (4, 5)
        GROUP BY o.CustomerId
        HAVING COUNT(*) >= 2
    ) x
) r;';
