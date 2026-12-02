/* =====================================================================
   Q03 — Top 10 Categories by Revenue · OPTIMIZED (F4, aşama B) — ön toplama
   Tanımlar baseline ile AYNI (R1): Revenue = Σ LineTotal (iptal/iade hariç), UnitsSold = Σ Quantity,
   OrderCount = kategoriden kalem içeren tekil sipariş; sıralama Revenue DESC, CategoryId.

   1) İç sorgu (sipariş, kategori) düzeyinde toplar → her grup bir sipariş-kategori çifti.
   2) Dış sorguda OrderCount = COUNT(*) (grup sayısı) → COUNT(DISTINCT …) ve Table Spool yok.
   3) Kalem tutarı LineTotal'ın TANIMIYLA hesaplanır: CAST(Quantity * UnitPrice AS decimal(18,2)) (D47).
      Sonuç birebir aynıdır; LineTotal hesaplanan kolon olduğundan columnstore indekse alınamaz,
      bu ifade columnstore (aşama E) dahil her erişim yolunun kullanılabilmesini sağlar.

   Parametreler: @StartDate date, @EndDate date
   ===================================================================== */
DECLARE @Q03B_Sql nvarchar(max) = N'/*SP:Q03B*/
SELECT TOP (10)
       k.CategoryId,
       k.Name            AS CategoryName,
       SUM(oc.Revenue)   AS Revenue,
       SUM(oc.Units)     AS UnitsSold,
       COUNT(*)          AS OrderCount
FROM (
    SELECT d.OrderId,
           p.CategoryId,
           SUM(CAST(d.Quantity * d.UnitPrice AS decimal(18,2))) AS Revenue,
           SUM(d.Quantity)   AS Units
    FROM dbo.Orders o
    JOIN dbo.OrderDetails d ON d.OrderId   = o.OrderId
    JOIN dbo.Products p     ON p.ProductId = d.ProductId
    WHERE o.OrderDate >= @StartDate
      AND o.OrderDate <  DATEADD(day, 1, @EndDate)
      AND o.Status NOT IN (4, 5)
    GROUP BY d.OrderId, p.CategoryId
) oc
JOIN dbo.Categories k ON k.CategoryId = oc.CategoryId
GROUP BY k.CategoryId, k.Name
ORDER BY Revenue DESC, k.CategoryId;';
