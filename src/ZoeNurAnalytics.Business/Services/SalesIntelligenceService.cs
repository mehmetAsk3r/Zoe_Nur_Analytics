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

    private readonly ISalesIntelligenceRepository _repository;
    private readonly ILogger<SalesIntelligenceService> _logger;

    public SalesIntelligenceService(ISalesIntelligenceRepository repository, ILogger<SalesIntelligenceService> logger)
    {
        _repository = repository;
        _logger = logger;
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
