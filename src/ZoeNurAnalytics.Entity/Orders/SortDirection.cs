namespace ZoeNurAnalytics.Entity.Orders;

/// <summary>Sıralama yönü (<c>usp_ExploreOrders @SortDesc</c>: Asc → 0, Desc → 1).</summary>
public enum SortDirection : byte
{
    Asc = 0,
    Desc = 1,
}
