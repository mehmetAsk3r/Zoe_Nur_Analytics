using Microsoft.Extensions.Logging;
using ZoeNurAnalytics.Business.Validation;
using ZoeNurAnalytics.DataAccess.Repositories;
using ZoeNurAnalytics.Entity.Common;
using ZoeNurAnalytics.Entity.Orders;

namespace ZoeNurAnalytics.Business.Services;

public sealed class OrderService : IOrderService
{
    private readonly IOrderRepository _repository;
    private readonly ILogger<OrderService> _logger;

    public OrderService(IOrderRepository repository, ILogger<OrderService> logger)
    {
        _repository = repository;
        _logger = logger;
    }

    public async Task<PagedResult<OrderListItemDto>> SearchAsync(OrderSearchRequest request, CancellationToken cancellationToken)
    {
        var search = AnalyticsRequestValidator.ValidateOrderSearch(request);

        var items = await StoredProcedureErrorTranslator.RunAsync(
            () => _repository.SearchAsync(
                search.StartDate, search.EndDate, search.CityId, search.Status,
                search.PageNumber, search.PageSize, cancellationToken),
            _logger, nameof(SearchAsync));

        // SQL sayfadan fazla satır döndürmemeli; döndürürse sözleşme bozulmuştur, kırpıp gizlemek yerine hata ver.
        if (items.Count > search.PageSize)
        {
            throw new InvalidDataException("Sayfa boyutundan fazla satır döndü.");
        }

        return new PagedResult<OrderListItemDto>(items, search.PageNumber, search.PageSize);
    }
}
