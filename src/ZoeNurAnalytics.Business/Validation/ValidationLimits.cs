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

    /// <summary>F8 · arama metni (10_order_explorer_procedures.sql ile aynı): ad en az 2, numara öneki en az 3 karakter.</summary>
    public const int MinSearchLength = 2;
    public const int MaxSearchLength = 100;
    public const int MinNumberPrefixLength = 3;
    public const int MaxOrderNoLength = 15;     // Orders.OrderNo varchar(15)
    public const int MaxCustomerNoLength = 11;  // Customers.CustomerNo varchar(11)
    public const string OrderNoPrefix = "ZN-";
    public const string CustomerNoPrefix = "CUST-";

    /// <summary>F8 · tutar filtresi üst sınırı (₺). En büyük sipariş ~1,9 milyon; decimal(18,2) taşmasının çok altında.</summary>
    public const decimal MaxAmount = 1_000_000_000m;

    /// <summary>F8 · CSV dışa aktarma satır sınırı (S5). SQL de aynı sınırı uygular (50724).</summary>
    public const int MaxExportRows = 10_000;

    /// <summary>Sipariş kimliği: Orders.OrderId int, CHECK &gt; 0.</summary>
    public const int MinOrderId = 1;
}
