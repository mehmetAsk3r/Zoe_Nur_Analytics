using System.Globalization;
using ZoeNurAnalytics.Entity.Dashboard;
using ZoeNurAnalytics.Entity.SalesIntelligence;

namespace ZoeNurAnalytics.WebUI.Services.Api;

/// <summary>Typed HttpClient: BaseAddress ve Timeout DI kaydında ayarlanır (SystemApiClient ile aynı).</summary>
public sealed class DashboardApiClient : IDashboardApiClient
{
    public const string DataCoveragePath = "api/dashboard/data-coverage";
    public const string KpisPath = "api/dashboard/kpis";
    public const string SalesTrendPath = "api/dashboard/sales-trend";
    public const string TopCitiesPath = "api/dashboard/top-cities";
    public const string StatusDistributionPath = "api/dashboard/order-status-distribution";
    public const string TopProductsPath = "api/dashboard/top-products";
    public const string TopProductsByUnitsPath = "api/dashboard/top-products-by-units";
    public const string TopCategoriesPath = "api/sales-intelligence/top-categories";
    public const string RepeatCustomerRatePath = "api/sales-intelligence/repeat-customer-rate";

    private readonly HttpClient _httpClient;
    private readonly ILogger<DashboardApiClient> _logger;

    public DashboardApiClient(HttpClient httpClient, ILogger<DashboardApiClient> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    public Task<ApiResult<DataCoverageDto>> GetDataCoverageAsync(CancellationToken cancellationToken) =>
        GetAsync<DataCoverageDto>(DataCoveragePath, cancellationToken);

    public Task<ApiResult<DashboardKpiDto>> GetKpisAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken) =>
        GetAsync<DashboardKpiDto>(WithRange(KpisPath, startDate, endDate), cancellationToken);

    public Task<ApiResult<MonthlySalesTrendDto>> GetSalesTrendAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken) =>
        GetAsync<MonthlySalesTrendDto>(WithRange(SalesTrendPath, startDate, endDate), cancellationToken);

    public Task<ApiResult<IReadOnlyList<TopCategoryDto>>> GetTopCategoriesAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken) =>
        GetListAsync<TopCategoryDto>(WithRange(TopCategoriesPath, startDate, endDate), cancellationToken);

    public Task<ApiResult<IReadOnlyList<TopCityDto>>> GetTopCitiesAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken) =>
        GetListAsync<TopCityDto>(WithRange(TopCitiesPath, startDate, endDate), cancellationToken);

    public Task<ApiResult<IReadOnlyList<OrderStatusShareDto>>> GetOrderStatusDistributionAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken) =>
        GetListAsync<OrderStatusShareDto>(WithRange(StatusDistributionPath, startDate, endDate), cancellationToken);

    public Task<ApiResult<IReadOnlyList<TopProductDto>>> GetTopProductsAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken) =>
        GetListAsync<TopProductDto>(WithRange(TopProductsPath, startDate, endDate), cancellationToken);

    public Task<ApiResult<IReadOnlyList<TopProductByUnitsDto>>> GetTopProductsByUnitsAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken) =>
        GetListAsync<TopProductByUnitsDto>(WithRange(TopProductsByUnitsPath, startDate, endDate), cancellationToken);

    public Task<ApiResult<RepeatCustomerRateDto>> GetRepeatCustomerRateAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken) =>
        GetAsync<RepeatCustomerRateDto>(WithRange(RepeatCustomerRatePath, startDate, endDate), cancellationToken);

    /// <summary>Tarihler yalnız yyyy-MM-dd (kültürden bağımsız); başka değer sorguya girmez.</summary>
    public static string WithRange(string path, DateOnly startDate, DateOnly endDate) =>
        string.Create(CultureInfo.InvariantCulture, $"{path}?startDate={startDate:yyyy-MM-dd}&endDate={endDate:yyyy-MM-dd}");

    private async Task<ApiResult<IReadOnlyList<T>>> GetListAsync<T>(string path, CancellationToken cancellationToken)
    {
        var result = await GetAsync<List<T>>(path, cancellationToken);
        return result.IsSuccess
            ? ApiResult<IReadOnlyList<T>>.Ok(result.Value!)
            : result.As<IReadOnlyList<T>>();
    }

    // Yanıt sözleşmesi (durum kodu → ApiResultStatus, istisna yok) F8'de ApiCall'a taşındı; davranış aynı.
    private Task<ApiResult<T>> GetAsync<T>(string path, CancellationToken cancellationToken) =>
        ApiCall.GetJsonAsync<T>(_httpClient, _logger, path, cancellationToken);
}
