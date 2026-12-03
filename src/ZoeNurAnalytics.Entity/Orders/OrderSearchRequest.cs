using ZoeNurAnalytics.Entity.Common;

namespace ZoeNurAnalytics.Entity.Orders;

/// <summary>
/// Order Explorer filtresi — <c>dbo.usp_SearchOrders</c> sözleşmesi.
/// İl ve durum şimdilik ZORUNLUDUR, sıralama sabittir (OrderDate DESC, OrderId DESC);
/// isteğe bağlı filtreler, toplam sayım ve kolon sıralaması F8'de (TD12).
/// </summary>
public sealed class OrderSearchRequest : DateRangeRequest
{
    /// <summary>Teslimat ili (plaka kodu 1–81, <c>Orders.ShipCityId</c> tinyint).</summary>
    public byte? CityId { get; init; }

    public OrderStatus? Status { get; init; }

    public int PageNumber { get; init; } = 1;

    /// <summary>Yalnız 25, 50 veya 100 (beyaz liste).</summary>
    public int PageSize { get; init; } = 50;
}
