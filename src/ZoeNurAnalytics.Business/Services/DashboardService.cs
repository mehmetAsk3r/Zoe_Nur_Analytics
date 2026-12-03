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
}
