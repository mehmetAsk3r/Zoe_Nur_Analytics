namespace ZoeNurAnalytics.Entity.Orders;

/// <summary>
/// <c>Customers.Segment</c> (tinyint, CHECK 1–2). Değerler veritabanıyla birebir aynıdır.
/// </summary>
public enum CustomerSegment : byte
{
    Individual = 1, // Bireysel
    Corporate = 2,  // Kurumsal
}
