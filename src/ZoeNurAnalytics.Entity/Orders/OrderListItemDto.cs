namespace ZoeNurAnalytics.Entity.Orders;

/// <summary>
/// Order Explorer satırı — <c>dbo.usp_SearchOrders</c> sonuç kolonlarıyla aynı ad ve sırada.
/// </summary>
public sealed record OrderListItemDto(
    int OrderId,                  // int
    string OrderNo,               // varchar(15)
    string CustomerName,          // nvarchar(150)
    string CityName,              // nvarchar(50) — sipariş anındaki teslimat ili
    DateTime OrderDate,           // datetime2(0)
    decimal TotalAmount,          // decimal(18,2) — hesaplanan kolon; NULL gelirse veri hatası sayılır
    PaymentMethod PaymentMethod,  // tinyint 1–5
    OrderStatus Status);          // tinyint 1–5
