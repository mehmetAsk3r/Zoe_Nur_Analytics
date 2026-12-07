namespace ZoeNurAnalytics.Entity.Dashboard;

/// <summary>
/// Satış adedine göre ilk 10 ürün (Case §04 D11).
/// Ciro ve ciro payı, mevcut ürün raporuyla aynı R1 tanımını kullanır;
/// sıralama SQL'de UnitsSold DESC, ProductId olarak yapılır.
/// </summary>
public sealed record TopProductByUnitsDto(
    int ProductId,
    string Sku,
    string ProductName,
    string CategoryName,
    int UnitsSold,
    decimal Revenue,
    decimal RevenueSharePct);
