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
}
