using Microsoft.Extensions.Logging;
using ZoeNurAnalytics.Business.Validation;
using ZoeNurAnalytics.DataAccess.Repositories;
using ZoeNurAnalytics.Entity.Common;
using ZoeNurAnalytics.Entity.Dashboard;

namespace ZoeNurAnalytics.Business.Services;

public sealed class DashboardService : IDashboardService
{
    private readonly IDashboardRepository _repository;
    private readonly ILogger<DashboardService> _logger;

    public DashboardService(IDashboardRepository repository, ILogger<DashboardService> logger)
    {
        _repository = repository;
        _logger = logger;
    }

    public Task<DashboardKpiDto> GetKpisAsync(DateRangeRequest request, CancellationToken cancellationToken)
    {
        var range = AnalyticsRequestValidator.ValidateDateRange(request);

        return StoredProcedureErrorTranslator.RunAsync(
            () => _repository.GetKpisAsync(range.StartDate, range.EndDate, cancellationToken),
            _logger, nameof(GetKpisAsync));
    }

    public Task<DataCoverageDto> GetDataCoverageAsync(CancellationToken cancellationToken) =>
        StoredProcedureErrorTranslator.RunAsync(
            () => _repository.GetDataCoverageAsync(cancellationToken),
            _logger, nameof(GetDataCoverageAsync));

    public async Task<MonthlySalesTrendDto> GetSalesTrendAsync(DateRangeRequest request, CancellationToken cancellationToken)
    {
        var range = AnalyticsRequestValidator.ValidateDateRange(request);
        var (windowStart, windowEnd) = SalesTrendWindow.For(range.EndDate);

        var months = await StoredProcedureErrorTranslator.RunAsync(
            () => _repository.GetMonthlySalesAsync(windowStart, windowEnd, cancellationToken),
            _logger, nameof(GetSalesTrendAsync));

        return SalesTrendWindow.Build(range.StartDate, range.EndDate, months);
    }

    public Task<IReadOnlyList<TopCityDto>> GetTopCitiesAsync(DateRangeRequest request, CancellationToken cancellationToken)
    {
        var range = AnalyticsRequestValidator.ValidateDateRange(request);

        return StoredProcedureErrorTranslator.RunAsync(
            () => _repository.GetTopCitiesAsync(range.StartDate, range.EndDate, cancellationToken),
            _logger, nameof(GetTopCitiesAsync));
    }

    public Task<IReadOnlyList<OrderStatusShareDto>> GetOrderStatusDistributionAsync(DateRangeRequest request, CancellationToken cancellationToken)
    {
        var range = AnalyticsRequestValidator.ValidateDateRange(request);

        return StoredProcedureErrorTranslator.RunAsync(
            () => _repository.GetOrderStatusDistributionAsync(range.StartDate, range.EndDate, cancellationToken),
            _logger, nameof(GetOrderStatusDistributionAsync));
    }

    public Task<IReadOnlyList<TopProductDto>> GetTopProductsAsync(DateRangeRequest request, CancellationToken cancellationToken)
    {
        var range = AnalyticsRequestValidator.ValidateDateRange(request);

        return StoredProcedureErrorTranslator.RunAsync(
            () => _repository.GetTopProductsAsync(range.StartDate, range.EndDate, cancellationToken),
            _logger, nameof(GetTopProductsAsync));
    }

    public Task<IReadOnlyList<TopProductByUnitsDto>> GetTopProductsByUnitsAsync(DateRangeRequest request, CancellationToken cancellationToken)
    {
        var range = AnalyticsRequestValidator.ValidateDateRange(request);

        return StoredProcedureErrorTranslator.RunAsync(
            () => _repository.GetTopProductsByUnitsAsync(range.StartDate, range.EndDate, cancellationToken),
            _logger, nameof(GetTopProductsByUnitsAsync));
    }
}
