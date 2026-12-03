namespace ZoeNurAnalytics.Business.Validation;

/// <summary>
/// Girdi sınırları. Stored procedure sınırlarıyla AYNIDIR (05_procedures.sql); il aralığı şemadan
/// (Cities.CityId = plaka kodu 1–81). Bu değerler değişirse SP ile birlikte değişir.
/// </summary>
public static class ValidationLimits
{
    /// <summary>SQL: <c>DATEDIFF(day, StartDate, EndDate) &gt; 1100</c> reddedilir.</summary>
    public const int MaxRangeDays = 1100;

    public const int MinPageNumber = 1;
    public const int MaxPageNumber = 100_000;

    public const byte MinCityId = 1;
    public const byte MaxCityId = 81;

    public static readonly IReadOnlyList<int> AllowedPageSizes = [25, 50, 100];
}
