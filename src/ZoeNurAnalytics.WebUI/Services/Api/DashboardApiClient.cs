using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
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
    public const string TopCategoriesPath = "api/sales-intelligence/top-categories";
    public const string RepeatCustomerRatePath = "api/sales-intelligence/repeat-customer-rate";

    // API: System.Text.Json web varsayılanları (camelCase); enum'lar sayı.
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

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

    private async Task<ApiResult<T>> GetAsync<T>(string path, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await _httpClient.GetAsync(path, cancellationToken);

            switch (response.StatusCode)
            {
                case HttpStatusCode.OK:
                    var body = await response.Content.ReadFromJsonAsync<T>(Json, cancellationToken);
                    if (body is null)
                    {
                        _logger.LogWarning("API yanıtı boş: {Path}", PathOnly(path));
                        return ApiResult<T>.Fail(ApiResultStatus.Error, "Sunucu yanıtı okunamadı.");
                    }
                    return ApiResult<T>.Ok(body);

                case HttpStatusCode.BadRequest:
                    return ApiResult<T>.Fail(ApiResultStatus.BadRequest, await ReadProblemMessageAsync(response, cancellationToken));

                case HttpStatusCode.ServiceUnavailable:
                    _logger.LogWarning("API veri kaynağına ulaşamadı (503): {Path}", PathOnly(path));
                    return ApiResult<T>.Fail(ApiResultStatus.Unavailable, "Veri kaynağına şu an ulaşılamıyor.");

                case HttpStatusCode.GatewayTimeout:
                    _logger.LogWarning("API sorgusu zaman aşımına uğradı (504): {Path}", PathOnly(path));
                    return ApiResult<T>.Fail(ApiResultStatus.Timeout, "Sorgu zamanında tamamlanmadı.");

                default:
                    _logger.LogWarning("API beklenmeyen durum kodu döndü: {StatusCode} {Path}", (int)response.StatusCode, PathOnly(path));
                    return ApiResult<T>.Fail(ApiResultStatus.Error, $"Sunucu beklenmeyen bir yanıt verdi (HTTP {(int)response.StatusCode}).");
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw; // çağıran (tarayıcı) vazgeçti: yutulmaz
        }
        catch (TaskCanceledException ex)
        {
            _logger.LogWarning(ex, "API isteği zaman aşımına uğradı ({Timeout}): {Path}", _httpClient.Timeout, PathOnly(path));
            return ApiResult<T>.Fail(ApiResultStatus.Timeout, "API zamanında yanıt vermedi.");
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "API'ye ulaşılamadı: {Path}", PathOnly(path));
            return ApiResult<T>.Fail(ApiResultStatus.Unavailable, "API'ye ulaşılamıyor.");
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            _logger.LogWarning(ex, "API yanıtı okunamadı: {Path}", PathOnly(path));
            return ApiResult<T>.Fail(ApiResultStatus.Error, "Sunucu yanıtı okunamadı.");
        }
    }

    /// <summary>ProblemDetails'ten yalnız kullanıcıya yönelik Türkçe mesajlar (errors); teknik ayrıntı taşınmaz.</summary>
    private static async Task<string> ReadProblemMessageAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        const string fallback = "İstek parametreleri geçersiz.";
        try
        {
            using var document = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
            if (document.RootElement.TryGetProperty("errors", out var errors) && errors.ValueKind == JsonValueKind.Object)
            {
                var messages = errors.EnumerateObject()
                    .SelectMany(e => e.Value.ValueKind == JsonValueKind.Array ? e.Value.EnumerateArray() : Enumerable.Empty<JsonElement>())
                    .Where(m => m.ValueKind == JsonValueKind.String)
                    .Select(m => m.GetString())
                    .OfType<string>()
                    .Distinct()
                    .ToList();
                if (messages.Count > 0)
                {
                    return string.Join(" ", messages);
                }
            }
        }
        catch (JsonException)
        {
            // gövde ProblemDetails değil: genel mesaj
        }
        return fallback;
    }

    private static string PathOnly(string path) => path.Split('?')[0];
}
