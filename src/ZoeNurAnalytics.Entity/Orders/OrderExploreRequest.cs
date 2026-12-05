namespace ZoeNurAnalytics.Entity.Orders;

/// <summary>Order Explorer sayfası isteği: filtre + sıralama + sayfa.</summary>
public sealed class OrderExploreRequest : OrderExploreFilter
{
    /// <summary>Sayfa numarası, 1–100.000. Varsayılan 1.</summary>
    /// <example>1</example>
    public int PageNumber { get; init; } = 1;

    /// <summary>Yalnız 25, 50 veya 100 (beyaz liste). Varsayılan 50.</summary>
    /// <example>50</example>
    public int PageSize { get; init; } = 50;
}
