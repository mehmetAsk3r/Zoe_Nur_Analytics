namespace ZoeNurAnalytics.Entity.Dashboard;

/// <summary>
/// İlk 10 ürün — <c>dbo.usp_GetTopProducts</c> sonuç kolonlarıyla aynı ad ve sırada. Sıralama SQL'de: Revenue DESC, ProductId.
/// Stok bilgisi veritabanında YOKTUR (D23); tasarımdaki "Durum (Stokta)" kolonu yerine ciro payı gelir (R3).
/// </summary>
public sealed record TopProductDto(
    int ProductId,            // int
    string Sku,               // varchar(12)
    string ProductName,       // nvarchar(150)
    string CategoryName,      // nvarchar(60)
    int UnitsSold,            // int — Σ Quantity
    decimal Revenue,          // decimal(38,2) — Σ LineTotal, durum 4/5 hariç
    decimal RevenueSharePct); // decimal(5,2) — aralığın toplam cirosu içindeki pay (5.000 ürün)
