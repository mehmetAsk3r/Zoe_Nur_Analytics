using System.Diagnostics;
using System.Net.Http.Json;
using System.Text.Json;
using ZoeNurAnalytics.Entity.Diagnostics;

namespace ZoeNurAnalytics.WebUI.Services.Api;

/// <summary>Typed HttpClient: BaseAddress ve Timeout DI kaydında ayarlanır.</summary>
public sealed class SystemApiClient : ISystemApiClient
{
    public const string PingPath = "api/system/ping";

    private readonly HttpClient _httpClient;
    private readonly ILogger<SystemApiClient> _logger;

    public SystemApiClient(HttpClient httpClient, ILogger<SystemApiClient> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    public async Task<ApiPingResult> PingAsync(CancellationToken cancellationToken = default)
    {
        var stopwatch = Stopwatch.StartNew();

        try
        {
            using var response = await _httpClient.GetAsync(PingPath, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("API ping beklenmeyen durum kodu döndü: {StatusCode}", (int)response.StatusCode);
                return Fail(ApiConnectionStatus.InvalidResponse, $"API beklenmeyen bir yanıt verdi (HTTP {(int)response.StatusCode}).", stopwatch);
            }

            var body = await response.Content.ReadFromJsonAsync<SystemPingResponse>(cancellationToken);

            if (body is null || body.Status != SystemPingResponse.OkStatus)
            {
                _logger.LogWarning("API ping yanıtının içeriği beklenen biçimde değil.");
                return Fail(ApiConnectionStatus.InvalidResponse, "API yanıtı beklenen biçimde değil.", stopwatch);
            }

            return new ApiPingResult(ApiConnectionStatus.Connected, "API bağlantısı başarılı.", stopwatch.ElapsedMilliseconds, body);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Çağıran iptal etti (ör. tarayıcı isteği kapattı): yutulmaz, yukarı iletilir.
            throw;
        }
        catch (TaskCanceledException ex)
        {
            // Çağıran iptal etmediyse bu, HttpClient.Timeout süresinin dolmasıdır.
            _logger.LogWarning(ex, "API ping zaman aşımına uğradı ({Timeout}).", _httpClient.Timeout);
            return Fail(ApiConnectionStatus.Timeout, "API zamanında yanıt vermedi.", stopwatch);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "API'ye ulaşılamadı.");
            return Fail(ApiConnectionStatus.Unavailable, "API'ye ulaşılamıyor. API çalışıyor mu?", stopwatch);
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            // Bozuk JSON ya da JSON olmayan içerik türü.
            _logger.LogWarning(ex, "API ping yanıtı okunamadı.");
            return Fail(ApiConnectionStatus.InvalidResponse, "API yanıtı okunamadı.", stopwatch);
        }
    }

    private static ApiPingResult Fail(ApiConnectionStatus status, string message, Stopwatch stopwatch) =>
        new(status, message, stopwatch.ElapsedMilliseconds);
}
