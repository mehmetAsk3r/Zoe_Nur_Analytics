namespace ZoeNurAnalytics.Entity.Orders;

/// <summary>
/// Order Explorer yanıtı: istenen sayfa + filtrenin toplam kayıt/sayfa sayısı + özet.
/// <see cref="TotalPages"/> = ⌈TotalCount ÷ PageSize⌉ (boş kümede 0). Son sayfadan sonrası boş liste döner (hata değil).
/// </summary>
public sealed record OrderExplorePage(
    IReadOnlyList<OrderExploreItemDto> Items,
    int PageNumber,
    int PageSize,
    int TotalCount,
    int TotalPages,
    OrderExploreSummaryDto Summary);
