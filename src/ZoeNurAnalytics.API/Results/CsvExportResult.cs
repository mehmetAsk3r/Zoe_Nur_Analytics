using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;
using ZoeNurAnalytics.Business.Export;

namespace ZoeNurAnalytics.API.Results;

/// <summary>
/// Hazırlanmış CSV'yi yanıta AKIŞ olarak yazar (satırlar belleğe toplanmaz). Başlıklar ancak SQL başarıyla çalışıp
/// ilk satır okunduktan sonra yazılır (hazırlık controller'da). Yazma sırasında bir hata olursa yanıt çoktan başlamıştır:
/// bağlantı yarıda kesilir — istemci eksik dosyayı "tamamlandı" sanmaz (HTTP/1.1 chunked sonu gelmez).
/// </summary>
public sealed class CsvExportResult : IActionResult
{
    public const string RowLimitHeader = "X-Export-Row-Limit";

    private readonly OrderCsvExport _export;

    public CsvExportResult(OrderCsvExport export) => _export = export;

    public async Task ExecuteResultAsync(ActionContext context)
    {
        var http = context.HttpContext;
        var response = http.Response;

        response.StatusCode = StatusCodes.Status200OK;
        response.ContentType = _export.ContentType;
        response.Headers.ContentDisposition = new ContentDispositionHeaderValue("attachment") { FileName = _export.FileName }.ToString();
        response.Headers.CacheControl = "no-store";
        response.Headers.XContentTypeOptions = "nosniff";
        response.Headers[RowLimitHeader] = _export.RowLimit.ToString(System.Globalization.CultureInfo.InvariantCulture);

        try
        {
            await _export.WriteToAsync(response.Body, http.RequestAborted);
        }
        catch (Exception ex) when (!http.RequestAborted.IsCancellationRequested)
        {
            var logger = http.RequestServices.GetRequiredService<ILogger<CsvExportResult>>();
            logger.LogWarning("CSV yazımı yarıda kaldı ({ExceptionType}); bağlantı kesildi.", ex.GetType().Name);
            http.Abort();
        }
    }
}
