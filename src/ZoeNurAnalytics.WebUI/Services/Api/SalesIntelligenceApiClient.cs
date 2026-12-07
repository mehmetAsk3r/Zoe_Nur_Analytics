using System.Globalization;
using ZoeNurAnalytics.Entity.SalesIntelligence;

namespace ZoeNurAnalytics.WebUI.Services.Api;

/// <summary>Typed HttpClient: BaseAddress ve Timeout DI kaydında ayarlanır.</summary>
public sealed class SalesIntelligenceApiClient : ISalesIntelligenceApiClient
{
    public const string TopCategoriesPath = "api/sales-intelligence/top-categories";
    public const string RepeatCustomerRatePath = "api/sales-intelligence/repeat-customer-rate";
    public const string TopCustomersPath = "api/sales-intelligence/top-customers";
    public const string CategoryTrendPath = "api/sales-intelligence/category-trend";
    public const string PeriodComparisonPath = "api/sales-intelligence/period-comparison";

    private readonly HttpClient _httpClient;
    private readonly ILogger<SalesIntelligenceApiClient> _logger;

    public SalesIntelligenceApiClient(HttpClient httpClient, ILogger<SalesIntelligenceApiClient> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    public Task<ApiResult<IReadOnlyList<TopCategoryDto>>> GetTopCategoriesAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken) =>
        GetListAsync<TopCategoryDto>(DashboardApiClient.WithRange(TopCategoriesPath, startDate, endDate), cancellationToken);

    public Task<ApiResult<RepeatCustomerRateDto>> GetRepeatCustomerRateAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken) =>
        GetAsync<RepeatCustomerRateDto>(DashboardApiClient.WithRange(RepeatCustomerRatePath, startDate, endDate), cancellationToken);

    public Task<ApiResult<IReadOnlyList<TopCustomerDto>>> GetTopCustomersAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken) =>
        GetListAsync<TopCustomerDto>(DashboardApiClient.WithRange(TopCustomersPath, startDate, endDate), cancellationToken);

    public Task<ApiResult<CategoryTrendDto>> GetCategoryTrendAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken) =>
        GetAsync<CategoryTrendDto>(DashboardApiClient.WithRange(CategoryTrendPath, startDate, endDate), cancellationToken);

    public Task<ApiResult<PeriodComparisonDto>> ComparePeriodsAsync(DateOnly startDate, DateOnly endDate, DateOnly compareStartDate, DateOnly compareEndDate, CancellationToken cancellationToken) =>
        GetAsync<PeriodComparisonDto>(WithComparison(PeriodComparisonPath, startDate, endDate, compareStartDate, compareEndDate), cancellationToken);

    public static string WithComparison(string path, DateOnly startDate, DateOnly endDate, DateOnly compareStartDate, DateOnly compareEndDate) =>
        string.Create(CultureInfo.InvariantCulture,
            $"{path}?startDate={startDate:yyyy-MM-dd}&endDate={endDate:yyyy-MM-dd}&compareStartDate={compareStartDate:yyyy-MM-dd}&compareEndDate={compareEndDate:yyyy-MM-dd}");

    private async Task<ApiResult<IReadOnlyList<T>>> GetListAsync<T>(string path, CancellationToken cancellationToken)
    {
        var result = await GetAsync<List<T>>(path, cancellationToken);
        return result.IsSuccess ? ApiResult<IReadOnlyList<T>>.Ok(result.Value!) : result.As<IReadOnlyList<T>>();
    }

    private Task<ApiResult<T>> GetAsync<T>(string path, CancellationToken cancellationToken) =>
        ApiCall.GetJsonAsync<T>(_httpClient, _logger, path, cancellationToken);
}
