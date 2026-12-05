namespace ZoeNurAnalytics.Entity.Orders;

/// <summary>
/// CSV dışa aktarma satırı — <c>dbo.usp_ExportOrders</c> sonuç kolonlarıyla aynı ad ve sırada.
/// Satırlar belleğe toplanmaz; veri okuyucusundan tek tek akar (en fazla 10.000, S5).
/// </summary>
public sealed record OrderExportRowDto(
    string OrderNo,
    DateTime OrderDate,
    string CustomerNo,
    string CustomerName,
    CustomerSegment CustomerSegment,
    byte CityId,
    string CityName,
    OrderStatus Status,
    PaymentMethod PaymentMethod,
    PaymentStatus PaymentStatus,
    decimal Subtotal,
    decimal DiscountAmount,
    decimal ShippingFee,
    decimal TotalAmount);
