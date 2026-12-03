using ZoeNurAnalytics.Entity.Orders;

namespace ZoeNurAnalytics.DataAccess.Repositories;

public interface IOrderRepository
{
    /// <summary>
    /// <c>dbo.usp_SearchOrders</c>: yalnız istenen sayfa (en fazla <paramref name="pageSize"/> satır) belleğe gelir.
    /// Sıralama SQL'de sabittir: OrderDate DESC, OrderId DESC.
    /// </summary>
    Task<IReadOnlyList<OrderListItemDto>> SearchAsync(
        DateOnly startDate,
        DateOnly endDate,
        byte cityId,
        OrderStatus status,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken);
}
