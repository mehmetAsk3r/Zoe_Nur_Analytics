using Microsoft.Extensions.Logging;
using ZoeNurAnalytics.Business.Validation;
using ZoeNurAnalytics.DataAccess.Repositories;
using ZoeNurAnalytics.Entity.Common;
using ZoeNurAnalytics.Entity.SalesIntelligence;

namespace ZoeNurAnalytics.Business.Services;

public sealed class SalesIntelligenceService : ISalesIntelligenceService
{
    /// <summary>SP sözleşmesi: TOP (10).</summary>
    public const int TopCategoryLimit = 10;

    /// <summary>SP sözleşmesi: TOP (20) (Case §06 S1; sayfalama yok, R10).</summary>
    public const int TopCustomerLimit = 20;

    private readonly ISalesIntelligenceRepository _repository;
    private readonly IDashboardRepository _dashboardRepository;
    private readonly ILogger<SalesIntelligenceService> _logger;

    public SalesIntelligenceService(
        ISalesIntelligenceRepository repository, IDashboardRepository dashboardRepository, ILogger<SalesIntelligenceService> logger)
    {
        _repository = repository;
        _dashboardRepository = dashboardRepository;
        _logger = logger;
    }

    public async Task<IReadOnlyList<TopCustomerDto>> GetTopCustomersAsync(DateRangeRequest request, CancellationToken cancellationToken)
    {
        var range = AnalyticsRequestValidator.ValidateDateRange(request);

        var items = await StoredProcedureErrorTranslator.RunAsync(
            () => _repository.GetTopCustomersAsync(range.StartDate, range.EndDate, cancellationToken),
            _logger, nameof(GetTopCustomersAsync));

        if (items.Count > TopCustomerLimit)
        {
            throw new InvalidDataException("İlk 20 müşteri sözleşmesinden fazla satır döndü.");
        }

        return items;
    }

    public async Task<CategoryTrendDto> GetCategoryTrendAsync(DateRangeRequest request, CancellationToken cancellationToken)
    {
        var range = AnalyticsRequestValidator.ValidateDateRange(request);

        var rows = await StoredProcedureErrorTranslator.RunAsync(
            () => _repository.GetCategoryMonthlySalesAsync(range.StartDate, range.EndDate, cancellationToken),
            _logger, nameof(GetCategoryTrendAsync));

        return CategoryTrendBuilder.Build(range.StartDate, range.EndDate, rows);
    }

    public async Task<PeriodComparisonDto> ComparePeriodsAsync(PeriodComparisonRequest request, CancellationToken cancellationToken)
    {
        var (current, comparison) = AnalyticsRequestValidator.ValidatePeriodComparison(request);

        // Beş bağımsız okuma (her biri kendi bağlantısıyla) paralel; hata çevirisi her çağrıda aynı.
        var coverageTask = Run(() => _dashboardRepository.GetDataCoverageAsync(cancellationToken));
        var currentKpisTask = Run(() => _dashboardRepository.GetKpisAsync(current.StartDate, current.EndDate, cancellationToken));
        var currentRepeatTask = Run(() => _repository.GetRepeatCustomerRateAsync(current.StartDate, current.EndDate, cancellationToken));
        var comparisonKpisTask = Run(() => _dashboardRepository.GetKpisAsync(comparison.StartDate, comparison.EndDate, cancellationToken));
        var comparisonRepeatTask = Run(() => _repository.GetRepeatCustomerRateAsync(comparison.StartDate, comparison.EndDate, cancellationToken));
        await Task.WhenAll(coverageTask, currentKpisTask, currentRepeatTask, comparisonKpisTask, comparisonRepeatTask);

        var coverage = await coverageTask;
        return PeriodComparisonCalculator.Compare(
            PeriodComparisonCalculator.Metrics(current.StartDate, current.EndDate, await currentKpisTask, await currentRepeatTask, coverage),
            PeriodComparisonCalculator.Metrics(comparison.StartDate, comparison.EndDate, await comparisonKpisTask, await comparisonRepeatTask, coverage));

        Task<T> Run<T>(Func<Task<T>> call) => StoredProcedureErrorTranslator.RunAsync(call, _logger, nameof(ComparePeriodsAsync));
    }

    public async Task<IReadOnlyList<TopCategoryDto>> GetTopCategoriesAsync(DateRangeRequest request, CancellationToken cancellationToken)
    {
        var range = AnalyticsRequestValidator.ValidateDateRange(request);

        var items = await StoredProcedureErrorTranslator.RunAsync(
            () => _repository.GetTopCategoriesAsync(range.StartDate, range.EndDate, cancellationToken),
            _logger, nameof(GetTopCategoriesAsync));

        if (items.Count > TopCategoryLimit)
        {
            throw new InvalidDataException("İlk 10 kategori sözleşmesinden fazla satır döndü.");
        }

        return items;
    }

    public Task<RepeatCustomerRateDto> GetRepeatCustomerRateAsync(DateRangeRequest request, CancellationToken cancellationToken)
    {
        var range = AnalyticsRequestValidator.ValidateDateRange(request);

        return StoredProcedureErrorTranslator.RunAsync(
            () => _repository.GetRepeatCustomerRateAsync(range.StartDate, range.EndDate, cancellationToken),
            _logger, nameof(GetRepeatCustomerRateAsync));
    }
}
