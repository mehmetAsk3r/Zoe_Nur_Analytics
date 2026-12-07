namespace ZoeNurAnalytics.Entity.SalesIntelligence;

/// <summary>
/// Bir kategorinin bir aydaki satışı — <c>dbo.usp_GetCategoryMonthlySales</c> sonuç kolonlarıyla aynı ad ve sırada.
/// Yalnız aralığın cirosuna göre ilk 5 kategori; sıralama SQL'de CategoryRank, Year, Month (D118).
/// </summary>
public sealed record CategoryMonthlySalesDto(
    int Year,                         // int
    int Month,                        // int, 1–12
    short CategoryId,                 // smallint
    string CategoryName,              // nvarchar(60)
    decimal Revenue,                  // decimal(38,2) — R1, o ay
    int UnitsSold,                    // int — o ay
    int CategoryRank,                 // int — 1–5, kategorinin aralık cirosuna göre
    decimal CategoryRevenue,          // decimal(38,2) — kategorinin aralık cirosu
    decimal CategoryRevenueSharePct); // decimal(5,2) — aralığın toplam cirosu içindeki pay

/// <summary>Grafiğin bir ayı: seçili aralıkla ilişkisi Business'ta hesaplanır.</summary>
public sealed record CategoryTrendMonthDto(
    int Year,
    int Month,
    bool IsPartialMonth); // ay, seçili aralığın başında ya da sonunda kesildi (ayın tamamı değil)

/// <summary>Bir kategorinin serisi; <see cref="Revenue"/> ve <see cref="UnitsSold"/>, <see cref="CategoryTrendDto.Months"/> ile aynı sırada.</summary>
public sealed record CategorySeriesDto(
    short CategoryId,
    string CategoryName,
    int Rank,
    decimal CategoryRevenue,
    decimal CategoryRevenueSharePct,
    IReadOnlyList<decimal> Revenue,
    IReadOnlyList<int> UnitsSold);

/// <summary>
/// Kategorilerin aylık performansı (Case §06 S3): ilk 5 kategorinin seçili aralıktaki aylık cirosu, çoklu çizgi grafiği için.
/// <see cref="Months"/> en az bir kategorinin satışı olan aylardır; o aylarda satışı olmayan kategori gerçekten 0'dır.
/// Veri olmayan ay listede yoktur (veri kapsamı dışı uydurulmaz, D85 ilkesi).
/// </summary>
public sealed record CategoryTrendDto(
    DateOnly StartDate,
    DateOnly EndDate,
    IReadOnlyList<CategoryTrendMonthDto> Months,
    IReadOnlyList<CategorySeriesDto> Series);
