using ZoeNurAnalytics.Business.Validation;
using ZoeNurAnalytics.Entity.Common;
using ZoeNurAnalytics.Entity.SalesIntelligence;

namespace ZoeNurAnalytics.Business.Services;

public interface ISalesIntelligenceService
{
    /// <exception cref="RequestValidationException">Tarih aralığı geçersiz.</exception>
    Task<IReadOnlyList<TopCategoryDto>> GetTopCategoriesAsync(DateRangeRequest request, CancellationToken cancellationToken);

    /// <exception cref="RequestValidationException">Tarih aralığı geçersiz.</exception>
    Task<RepeatCustomerRateDto> GetRepeatCustomerRateAsync(DateRangeRequest request, CancellationToken cancellationToken);

    /// <summary>S1 · Ciroya göre ilk 20 müşteri.</summary>
    /// <exception cref="RequestValidationException">Tarih aralığı geçersiz.</exception>
    Task<IReadOnlyList<TopCustomerDto>> GetTopCustomersAsync(DateRangeRequest request, CancellationToken cancellationToken);

    /// <summary>S3 · İlk 5 kategorinin seçili aralıktaki aylık cirosu.</summary>
    /// <exception cref="RequestValidationException">Tarih aralığı geçersiz.</exception>
    Task<CategoryTrendDto> GetCategoryTrendAsync(DateRangeRequest request, CancellationToken cancellationToken);

    /// <summary>S6 · İki dönemin metrikleri ve değişimi.</summary>
    /// <exception cref="RequestValidationException">Dönemlerden biri geçersiz.</exception>
    Task<PeriodComparisonDto> ComparePeriodsAsync(PeriodComparisonRequest request, CancellationToken cancellationToken);
}
