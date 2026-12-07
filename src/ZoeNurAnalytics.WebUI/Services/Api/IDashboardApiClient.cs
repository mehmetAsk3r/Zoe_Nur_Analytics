using ZoeNurAnalytics.Entity.Dashboard;
using ZoeNurAnalytics.Entity.SalesIntelligence;

namespace ZoeNurAnalytics.WebUI.Services.Api;

/// <summary>
/// Dashboard'un kullandığı API uçları (Typed HttpClient). WebUI veritabanına bağlanmaz; veri yalnız API'den gelir.
/// Hiçbir metot bağlantı, zaman aşımı, 4xx/5xx ya da bozuk gövde için istisna fırlatmaz: <see cref="ApiResult{T}"/> döner.
/// Çağıranın iptali (<see cref="CancellationToken"/>) ise yukarı iletilir.
/// </summary>
public interface IDashboardApiClient
{
    Task<ApiResult<DataCoverageDto>> GetDataCoverageAsync(CancellationToken cancellationToken);

    Task<ApiResult<DashboardKpiDto>> GetKpisAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken);

    Task<ApiResult<MonthlySalesTrendDto>> GetSalesTrendAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken);

    Task<ApiResult<IReadOnlyList<TopCategoryDto>>> GetTopCategoriesAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken);

    Task<ApiResult<IReadOnlyList<TopCityDto>>> GetTopCitiesAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken);

    Task<ApiResult<IReadOnlyList<OrderStatusShareDto>>> GetOrderStatusDistributionAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken);

    Task<ApiResult<IReadOnlyList<TopProductDto>>> GetTopProductsAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken);

    Task<ApiResult<IReadOnlyList<TopProductByUnitsDto>>> GetTopProductsByUnitsAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken);

    Task<ApiResult<RepeatCustomerRateDto>> GetRepeatCustomerRateAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken);
}
