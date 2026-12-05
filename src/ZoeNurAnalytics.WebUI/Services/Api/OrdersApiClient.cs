using System.Globalization;
using System.Net;
using ZoeNurAnalytics.Entity.Orders;

namespace ZoeNurAnalytics.WebUI.Services.Api;

/// <summary>
/// Sipariş Yönetimi'nin API uçları (Typed HttpClient, F8). Diğer istemciler gibi istisna fırlatmaz: <see cref="ApiResult{T}"/>
/// döner; çağıranın iptali yukarı iletilir. 404 (detay) ve 429 (CSV sınırı) bu istemcide ayrı durumdur.
/// </summary>
public interface IOrdersApiClient
{
    /// <param name="query">API sorgu dizesi (<c>startDate=…&amp;endDate=…&amp;…&amp;pageNumber=…</c>), <c>OrdersQuery.ToApiQuery</c> üretir.</param>
    Task<ApiResult<OrderExplorePage>> ExploreAsync(string query, CancellationToken cancellationToken);

    Task<ApiResult<OrderDetailDto>> GetDetailAsync(int orderId, CancellationToken cancellationToken);

    /// <summary>
    /// CSV akışını AÇAR (yalnız başlıklar okunur, gövde bellekte tutulmaz — <see cref="HttpCompletionOption.ResponseHeadersRead"/>).
    /// Başarıda dönen <see cref="OrdersCsvDownload"/> çağıran tarafından yanıta kopyalanıp atılmalıdır.
    /// </summary>
    Task<ApiResult<OrdersCsvDownload>> OpenExportAsync(string query, CancellationToken cancellationToken);
}

/// <summary>Açık CSV yanıtı: dosya adı, satır sınırı ve gövde akışı. Atılınca HTTP yanıtı kapanır.</summary>
public sealed class OrdersCsvDownload : IAsyncDisposable
{
    private readonly HttpResponseMessage _response;

    internal OrdersCsvDownload(HttpResponseMessage response, Stream body)
    {
        _response = response;
        Body = body;
        FileName = response.Content.Headers.ContentDisposition?.FileNameStar
                   ?? response.Content.Headers.ContentDisposition?.FileName?.Trim('"')
                   ?? "zonurix-siparisler.csv";
        ContentType = response.Content.Headers.ContentType?.ToString() ?? "text/csv; charset=utf-8";
        RowLimit = response.Headers.TryGetValues(RowLimitHeader, out var values)
                   && int.TryParse(values.FirstOrDefault(), NumberStyles.None, CultureInfo.InvariantCulture, out var limit)
            ? limit
            : null;
    }

    public const string RowLimitHeader = "X-Export-Row-Limit";

    public Stream Body { get; }
    public string FileName { get; }
    public string ContentType { get; }
    public int? RowLimit { get; }

    public async ValueTask DisposeAsync()
    {
        await Body.DisposeAsync();
        _response.Dispose();
    }
}

public sealed class OrdersApiClient : IOrdersApiClient
{
    public const string ExplorePath = "api/orders/explore";
    public const string DetailPath = "api/orders/";
    public const string ExportPath = "api/orders/export";

    private readonly HttpClient _httpClient;
    private readonly ILogger<OrdersApiClient> _logger;

    public OrdersApiClient(HttpClient httpClient, ILogger<OrdersApiClient> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    public Task<ApiResult<OrderExplorePage>> ExploreAsync(string query, CancellationToken cancellationToken) =>
        ApiCall.GetJsonAsync<OrderExplorePage>(_httpClient, _logger, ExplorePath + "?" + query, cancellationToken);

    public async Task<ApiResult<OrderDetailDto>> GetDetailAsync(int orderId, CancellationToken cancellationToken)
    {
        var path = DetailPath + orderId.ToString(CultureInfo.InvariantCulture);
        try
        {
            // 404 ayrı bir durumdur ("sipariş yok"); geri kalanı ortak sözleşme.
            using var probe = new HttpRequestMessage(HttpMethod.Get, path);
            using var response = await _httpClient.SendAsync(probe, cancellationToken);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return ApiResult<OrderDetailDto>.Fail(ApiResultStatus.NotFound, "Sipariş bulunamadı.");
            }
            if (response.StatusCode != HttpStatusCode.OK)
            {
                return await ApiCall.FailureAsync<OrderDetailDto>(response, _logger, path, cancellationToken);
            }
            var body = await System.Net.Http.Json.HttpContentJsonExtensions.ReadFromJsonAsync<OrderDetailDto>(response.Content, ApiCall.Json, cancellationToken);
            return body is null
                ? ApiResult<OrderDetailDto>.Fail(ApiResultStatus.Error, "Sunucu yanıtı okunamadı.")
                : ApiResult<OrderDetailDto>.Ok(body);
        }
        catch (Exception ex) when (ApiCall.TryTranslate(ex, _httpClient, _logger, path, cancellationToken, out ApiResult<OrderDetailDto>? failure))
        {
            return failure!;
        }
    }

    public async Task<ApiResult<OrdersCsvDownload>> OpenExportAsync(string query, CancellationToken cancellationToken)
    {
        var path = ExportPath + "?" + query;
        HttpResponseMessage? response = null;
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, path);
            request.Headers.Accept.Clear();
            request.Headers.Accept.ParseAdd("text/csv");
            request.Headers.Accept.ParseAdd("application/problem+json");
            response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);

            if (response.StatusCode == HttpStatusCode.OK)
            {
                var body = await response.Content.ReadAsStreamAsync(cancellationToken);
                var download = new OrdersCsvDownload(response, body);
                response = null; // sahiplik indirmeye geçti
                return ApiResult<OrdersCsvDownload>.Ok(download);
            }
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                _logger.LogWarning("CSV dışa aktarma sınırı aşıldı (429).");
                var retry = response.Headers.RetryAfter?.Delta;
                return ApiResult<OrdersCsvDownload>.Fail(ApiResultStatus.TooManyRequests, retry is { } r
                    ? string.Create(CultureInfo.InvariantCulture, $"Kısa sürede çok fazla dışa aktarma istendi. {Math.Ceiling(r.TotalSeconds):0} saniye sonra tekrar deneyin.")
                    : "Kısa sürede çok fazla dışa aktarma istendi. Biraz sonra tekrar deneyin.");
            }
            return await ApiCall.FailureAsync<OrdersCsvDownload>(response, _logger, ExportPath, cancellationToken);
        }
        catch (Exception ex) when (ApiCall.TryTranslate(ex, _httpClient, _logger, ExportPath, cancellationToken, out ApiResult<OrdersCsvDownload>? failure))
        {
            return failure!;
        }
        finally
        {
            response?.Dispose();
        }
    }
}
