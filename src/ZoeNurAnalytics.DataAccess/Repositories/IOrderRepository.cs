using ZoeNurAnalytics.Entity.Orders;

namespace ZoeNurAnalytics.DataAccess.Repositories;

public interface IOrderRepository
{
    /// <summary>
    /// <c>dbo.usp_SearchOrders</c>: yalnız istenen sayfa (en fazla <paramref name="pageSize"/> satır) belleğe gelir.
    /// Sıralama SQL'de sabittir: OrderDate DESC, OrderId DESC. (F4 sözleşmesi — F8'de DEĞİŞMEDİ.)
    /// </summary>
    Task<IReadOnlyList<OrderListItemDto>> SearchAsync(
        DateOnly startDate,
        DateOnly endDate,
        byte cityId,
        OrderStatus status,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken);

    /// <summary>
    /// <c>dbo.usp_ExploreOrders</c>: isteğe bağlı filtreler + beyaz listeli sıralama + OFFSET/FETCH.
    /// Yalnız istenen sayfa (en fazla <paramref name="pageSize"/> satır) belleğe gelir.
    /// </summary>
    Task<IReadOnlyList<OrderExploreItemDto>> ExploreAsync(
        OrderExploreCriteria criteria,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken);

    /// <summary><c>dbo.usp_ExploreOrdersSummary</c>: aynı filtrenin toplamları (tam 1 satır; boş kümede sıfırlar).</summary>
    Task<OrderExploreTotals> GetExploreTotalsAsync(OrderExploreCriteria criteria, CancellationToken cancellationToken);

    /// <summary><c>dbo.usp_GetOrderDetail</c>: başlık + kalemler; sipariş yoksa <c>null</c>.</summary>
    Task<OrderDetailDto?> GetDetailAsync(int orderId, CancellationToken cancellationToken);

    /// <summary>
    /// <c>dbo.usp_ExportOrders</c>: aynı filtre ve sıralama, en fazla <paramref name="maxRows"/> satır, AKIŞ hâlinde
    /// (satırlar belleğe toplanmaz). Bağlantı numaralandırma süresince açıktır.
    /// </summary>
    IAsyncEnumerable<OrderExportRowDto> ExportAsync(OrderExploreCriteria criteria, int maxRows, CancellationToken cancellationToken);
}
