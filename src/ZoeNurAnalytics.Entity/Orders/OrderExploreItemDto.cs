namespace ZoeNurAnalytics.Entity.Orders;

/// <summary>
/// Order Explorer satırı — <c>dbo.usp_ExploreOrders</c> sonuç kolonlarıyla aynı ad ve sırada.
/// Telefon yoktur (şemada yok, D22); e-posta sentetiktir (<c>@example.*</c>, <c>.test</c>).
/// </summary>
public sealed record OrderExploreItemDto(
    int OrderId,                      // int
    string OrderNo,                   // varchar(15)
    int CustomerId,                   // int
    string CustomerNo,                // varchar(11)
    string CustomerName,              // nvarchar(150)
    string CustomerEmail,             // varchar(254)
    CustomerSegment CustomerSegment,  // tinyint 1–2
    byte CityId,                      // tinyint — plaka kodu (sipariş anındaki teslimat ili)
    string CityName,                  // nvarchar(50)
    DateTime OrderDate,               // datetime2(0)
    decimal TotalAmount,              // decimal(18,2) — R1: Order Explorer "Tutar"
    PaymentMethod PaymentMethod,      // tinyint 1–5
    OrderStatus Status);              // tinyint 1–5
