namespace ZoeNurAnalytics.Entity.SalesIntelligence;

/// <summary>
/// İlk 10 kategori satırı — <c>dbo.usp_GetTopCategories</c> sonuç kolonlarıyla aynı ad ve sırada.
/// Sıralama SQL'de: Revenue DESC, CategoryId.
/// </summary>
public sealed record TopCategoryDto(
    short CategoryId,     // smallint
    string CategoryName,  // nvarchar(60)
    decimal Revenue,      // decimal(38,2) — durum 4/5 hariç
    int UnitsSold,        // int
    int OrderCount);      // int — kategoriden en az bir kalem içeren sipariş
