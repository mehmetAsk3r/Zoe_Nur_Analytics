namespace ZoeNurAnalytics.Entity.Orders;

/// <summary>
/// <c>Orders.Status</c> (tinyint, CHECK 1–5). Değerler veritabanıyla birebir aynıdır; değiştirilemez.
/// 4 ve 5 ciroya girmez (R1).
/// </summary>
public enum OrderStatus : byte
{
    Preparing = 1,  // Hazırlanıyor
    Shipped = 2,    // Kargoda
    Delivered = 3,  // Teslim Edildi
    Cancelled = 4,  // İptal
    Returned = 5,   // İade
}
