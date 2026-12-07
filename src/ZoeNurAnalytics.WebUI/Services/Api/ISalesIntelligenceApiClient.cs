using ZoeNurAnalytics.Entity.SalesIntelligence;

namespace ZoeNurAnalytics.WebUI.Services.Api;

/// <summary>
/// Sales Intelligence API uçları (Typed HttpClient). WebUI veritabanına bağlanmaz; veri yalnız API'den gelir.
/// Hiçbir metot hata durumunda istisna fırlatmaz: <see cref="ApiResult{T}"/> döner. İptal yukarı iletilir.
/// </summary>
public interface ISalesIntelligenceApiClient
{
    Task<ApiResult<IReadOnlyList<TopCategoryDto>>> GetTopCategoriesAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken);
    Task<ApiResult<RepeatCustomerRateDto>> GetRepeatCustomerRateAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken);
    Task<ApiResult<IReadOnlyList<TopCustomerDto>>> GetTopCustomersAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken);
    Task<ApiResult<CategoryTrendDto>> GetCategoryTrendAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken);
    Task<ApiResult<PeriodComparisonDto>> ComparePeriodsAsync(DateOnly startDate, DateOnly endDate, DateOnly compareStartDate, DateOnly compareEndDate, CancellationToken cancellationToken);
}
