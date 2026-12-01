/* =====================================================================
   Q03 — Top 10 Categories by Revenue · BASELINE (F3, aşama A)
   Case §04: kategori performansı — ciroya göre ilk 10

   Revenue    = Σ LineTotal, iptal (4) ve iade (5) hariç (R1; Q01 ile aynı tanım)
   UnitsSold  = Σ Quantity (aynı filtre)
   OrderCount = kategoriden en az bir kalem içeren TEKİL sipariş (COUNT DISTINCT: bir sipariş aynı kategoriden birden çok kalem içerebilir)
   Sıralama   = Revenue DESC, CategoryId (eşitlikte deterministik)

   Parametreler: @StartDate date, @EndDate date
   ===================================================================== */
DECLARE @Q03_Sql nvarchar(max) = N'/*SP:Q03*/
SELECT TOP (10)
       k.CategoryId,
       k.Name                     AS CategoryName,
       SUM(d.LineTotal)           AS Revenue,
       SUM(d.Quantity)            AS UnitsSold,
       COUNT(DISTINCT o.OrderId)  AS OrderCount
FROM dbo.OrderDetails d
JOIN dbo.Orders o     ON o.OrderId    = d.OrderId
JOIN dbo.Products p   ON p.ProductId  = d.ProductId
JOIN dbo.Categories k ON k.CategoryId = p.CategoryId
WHERE o.OrderDate >= @StartDate
  AND o.OrderDate <  DATEADD(day, 1, @EndDate)
  AND o.Status NOT IN (4, 5)
GROUP BY k.CategoryId, k.Name
ORDER BY Revenue DESC, k.CategoryId;';
