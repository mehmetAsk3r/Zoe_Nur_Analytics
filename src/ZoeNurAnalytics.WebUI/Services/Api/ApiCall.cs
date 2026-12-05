using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace ZoeNurAnalytics.WebUI.Services.Api;

/// <summary>
/// Bütün Typed HttpClient'ların ORTAK yanıt sözleşmesi (F7'de DashboardApiClient içindeydi; F8'de OrdersApiClient de kullandığı
/// için buraya taşındı, davranış değişmedi): durum kodu → <see cref="ApiResultStatus"/>; istisna fırlatılmaz,
/// yalnız çağıranın iptali yukarı iletilir. Loglarda sorgu dizesi yazılmaz (arama metni kişisel veri olabilir).
/// </summary>
internal static class ApiCall
{
    /// <summary>API: System.Text.Json web varsayılanları (camelCase); enum'lar sayı.</summary>
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static async Task<ApiResult<T>> GetJsonAsync<T>(HttpClient client, ILogger logger, string path, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await client.GetAsync(path, cancellationToken);
            if (response.StatusCode == HttpStatusCode.OK)
            {
                var body = await response.Content.ReadFromJsonAsync<T>(Json, cancellationToken);
                if (body is null)
                {
                    logger.LogWarning("API yanıtı boş: {Path}", PathOnly(path));
                    return ApiResult<T>.Fail(ApiResultStatus.Error, "Sunucu yanıtı okunamadı.");
                }
                return ApiResult<T>.Ok(body);
            }
            return await FailureAsync<T>(response, logger, path, cancellationToken);
        }
        catch (Exception ex) when (TryTranslate(ex, client, logger, path, cancellationToken, out ApiResult<T>? failure))
        {
            return failure!;
        }
    }

    /// <summary>
    /// 200 dışındaki yanıtın sonucu (gövde yalnız 400'de okunur, kullanıcıya yönelik mesaj için). 404 ve 429 burada
    /// "beklenmeyen" sayılır (F7 sözleşmesi); bu kodları bekleyen uç (sipariş detayı, CSV) onları kendisi ayırır.
    /// </summary>
    public static async Task<ApiResult<T>> FailureAsync<T>(HttpResponseMessage response, ILogger logger, string path, CancellationToken cancellationToken)
    {
        switch (response.StatusCode)
        {
            case HttpStatusCode.BadRequest:
                return ApiResult<T>.Fail(ApiResultStatus.BadRequest, await ReadProblemMessageAsync(response, "İstek parametreleri geçersiz.", cancellationToken));

            case HttpStatusCode.ServiceUnavailable:
                logger.LogWarning("API veri kaynağına ulaşamadı (503): {Path}", PathOnly(path));
                return ApiResult<T>.Fail(ApiResultStatus.Unavailable, "Veri kaynağına şu an ulaşılamıyor.");

            case HttpStatusCode.GatewayTimeout:
                logger.LogWarning("API sorgusu zaman aşımına uğradı (504): {Path}", PathOnly(path));
                return ApiResult<T>.Fail(ApiResultStatus.Timeout, "Sorgu zamanında tamamlanmadı.");

            default:
                logger.LogWarning("API beklenmeyen durum kodu döndü: {StatusCode} {Path}", (int)response.StatusCode, PathOnly(path));
                return ApiResult<T>.Fail(ApiResultStatus.Error, $"Sunucu beklenmeyen bir yanıt verdi (HTTP {(int)response.StatusCode}).");
        }
    }

    /// <summary>
    /// Ağ/zaman aşımı/gövde hatalarını sonuca çevirir. Çağıranın iptali ÇEVRİLMEZ (false → istisna yukarı gider).
    /// </summary>
    public static bool TryTranslate<T>(Exception ex, HttpClient client, ILogger logger, string path, CancellationToken cancellationToken, out ApiResult<T>? result)
    {
        result = null;
        switch (ex)
        {
            case OperationCanceledException when cancellationToken.IsCancellationRequested:
                return false; // çağıran (tarayıcı) vazgeçti: yutulmaz
            case TaskCanceledException:
                logger.LogWarning(ex, "API isteği zaman aşımına uğradı ({Timeout}): {Path}", client.Timeout, PathOnly(path));
                result = ApiResult<T>.Fail(ApiResultStatus.Timeout, "API zamanında yanıt vermedi.");
                return true;
            case HttpRequestException:
                logger.LogWarning(ex, "API'ye ulaşılamadı: {Path}", PathOnly(path));
                result = ApiResult<T>.Fail(ApiResultStatus.Unavailable, "API'ye ulaşılamıyor.");
                return true;
            case JsonException or NotSupportedException:
                logger.LogWarning(ex, "API yanıtı okunamadı: {Path}", PathOnly(path));
                result = ApiResult<T>.Fail(ApiResultStatus.Error, "Sunucu yanıtı okunamadı.");
                return true;
            default:
                return false;
        }
    }

    /// <summary>ProblemDetails'ten yalnız kullanıcıya yönelik Türkçe mesajlar (errors, yoksa detail); teknik ayrıntı taşınmaz.</summary>
    public static async Task<string> ReadProblemMessageAsync(HttpResponseMessage response, string fallback, CancellationToken cancellationToken)
    {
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

    public static string PathOnly(string path) => path.Split('?')[0];
}
