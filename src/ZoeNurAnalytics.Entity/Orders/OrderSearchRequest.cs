using ZoeNurAnalytics.Entity.Common;

namespace ZoeNurAnalytics.Entity.Orders;

/// <summary>
/// Order Explorer filtresi — <c>dbo.usp_SearchOrders</c> sözleşmesi.
/// İl ve durum şimdilik ZORUNLUDUR, sıralama sabittir (OrderDate DESC, OrderId DESC);
/// isteğe bağlı filtreler, toplam sayım ve kolon sıralaması F8'de (TD12).
/// </summary>
public sealed class OrderSearchRequest : DateRangeRequest
{
    /// <summary>Teslimat ili (plaka kodu 1–81, <c>Orders.ShipCityId</c> tinyint). Zorunlu.</summary>
    /// <example>34</example>
    public byte? CityId { get; init; }

    /// <summary>Sipariş durumu: 1 Hazırlanıyor · 2 Kargoda · 3 Teslim Edildi · 4 İptal · 5 İade. Zorunlu.</summary>
    /// <example>3</example>
    public OrderStatus? Status { get; init; }

    /// <summary>Sayfa numarası, 1–100.000. Varsayılan 1.</summary>
    /// <example>1</example>
    public int PageNumber { get; init; } = 1;

    /// <summary>Yalnız 25, 50 veya 100 (beyaz liste). Varsayılan 50.</summary>
    /// <example>50</example>
    public int PageSize { get; init; } = 50;
}
