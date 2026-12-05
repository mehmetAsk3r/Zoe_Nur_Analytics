namespace ZoeNurAnalytics.Entity.Orders;

/// <summary>
/// Tek siparişin ayrıntısı — <c>dbo.usp_GetOrderDetail</c> (başlık + kalemler).
/// Durum geçmişi YALNIZ veritabanındaki gerçek zaman damgalarından kurulur
/// (OrderDate, ShippedAt, DeliveredAt, PaidAt, RefundedAt); kargo firması, takip numarası, "hazırlandı" anı şemada yoktur ve uydurulmaz.
/// </summary>
public sealed record OrderDetailDto(
    int OrderId,
    string OrderNo,
    DateTime OrderDate,
    OrderStatus Status,
    DateTime? ShippedAt,
    DateTime? DeliveredAt,
    decimal Subtotal,               // = Σ LineTotal
    decimal DiscountAmount,
    decimal ShippingFee,
    decimal TotalAmount,            // = Subtotal − DiscountAmount + ShippingFee
    string ShipAddressLine,         // sipariş anındaki adres (D20)
    byte ShipCityId,
    string ShipCityName,
    string ShipRegion,
    int CustomerId,
    string CustomerNo,
    string CustomerName,
    string CustomerEmail,
    CustomerSegment CustomerSegment,
    OrderPaymentDto? Payment,       // her siparişin tek ödemesi vardır; yoksa null (veri hatası sayılmaz, gösterilmez)
    IReadOnlyList<OrderLineDto> Lines);

/// <summary>Siparişin ödeme kaydı (<c>Payments</c>, sipariş başına en fazla bir).</summary>
public sealed record OrderPaymentDto(
    PaymentMethod Method,
    PaymentStatus Status,
    decimal Amount,
    DateTime? PaidAt,
    DateTime? RefundedAt);

/// <summary>Sipariş kalemi (<c>OrderDetails</c>); LineTotal = Quantity × UnitPrice.</summary>
public sealed record OrderLineDto(
    byte LineNumber,
    int ProductId,
    string Sku,
    string ProductName,
    string CategoryName,
    short Quantity,
    decimal UnitPrice,
    decimal LineTotal);
