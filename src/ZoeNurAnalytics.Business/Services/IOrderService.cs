using ZoeNurAnalytics.Business.Validation;
using ZoeNurAnalytics.Entity.Common;
using ZoeNurAnalytics.Entity.Orders;

namespace ZoeNurAnalytics.Business.Services;

public interface IOrderService
{
    /// <exception cref="RequestValidationException">Tarih, il, durum veya sayfalama geçersiz.</exception>
    Task<PagedResult<OrderListItemDto>> SearchAsync(OrderSearchRequest request, CancellationToken cancellationToken);
}
