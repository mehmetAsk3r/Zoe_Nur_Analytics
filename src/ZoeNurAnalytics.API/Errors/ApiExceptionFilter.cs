using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using ZoeNurAnalytics.Business.Errors;
using ZoeNurAnalytics.Business.Validation;

namespace ZoeNurAnalytics.API.Errors;

/// <summary>
/// Business katmanının BİLİNEN hata tiplerini HTTP durum koduna çevirir (D64). Bilinmeyen hatalar burada
/// ele alınmaz; <c>UseExceptionHandler</c> + ProblemDetails onları ayrıntısız 500'e çevirir.
/// Yanıt gövdesinde SQL ayrıntısı, bağlantı bilgisi, istisna tipi ya da stack trace bulunmaz.
/// </summary>
public sealed class ApiExceptionFilter : IExceptionFilter
{
    /// <summary>İstemci bağlantıyı kapattı (standart dışı, yaygın kullanılan kod; gövde yazılmaz).</summary>
    public const int ClientClosedRequest = 499;

    private readonly ProblemDetailsFactory _problemDetailsFactory;
    private readonly ILogger<ApiExceptionFilter> _logger;

    public ApiExceptionFilter(ProblemDetailsFactory problemDetailsFactory, ILogger<ApiExceptionFilter> logger)
    {
        _problemDetailsFactory = problemDetailsFactory;
        _logger = logger;
    }

    public void OnException(ExceptionContext context)
    {
        var http = context.HttpContext;

        switch (context.Exception)
        {
            case RequestValidationException ex:
                context.Result = ValidationProblem(http, ex);
                break;

            case AnalyticsUnavailableException ex:
                // Log: yalnız tip ve iç istisnanın tipi; SQL mesajı ve bağlantı bilgisi yazılmaz.
                _logger.LogWarning("Veri kaynağına ulaşılamadı ({InnerType}).", ex.InnerException?.InnerException?.GetType().Name);
                context.Result = Problem(http, StatusCodes.Status503ServiceUnavailable, "Hizmet geçici olarak kullanılamıyor", ex.Message);
                break;

            case AnalyticsTimeoutException ex:
                _logger.LogWarning("Veritabanı sorgusu zaman aşımına uğradı ({Path}).", http.Request.Path.Value);
                context.Result = Problem(http, StatusCodes.Status504GatewayTimeout, "Veri kaynağı zamanında yanıt vermedi", ex.Message);
                break;

            case OperationCanceledException when http.RequestAborted.IsCancellationRequested:
                // İstemci gitti: yazılacak kimse yok.
                _logger.LogDebug("İstek istemci tarafından iptal edildi ({Path}).", http.Request.Path.Value);
                context.Result = new StatusCodeResult(ClientClosedRequest);
                break;

            default:
                return; // bilinmeyen → middleware → 500
        }

        context.ExceptionHandled = true;
    }

    /// <summary>Kod: model bağlama aşamasında reddedilen değer (yanlış tarih biçimi, sayı olmayan il, tanımsız durum…).</summary>
    public const string InvalidFormatCode = "InvalidFormat";

    /// <summary>
    /// [ApiController]'ın otomatik 400'ü (biçim hataları) Business doğrulamasıyla AYNI biçimde döner:
    /// <c>errors</c> + <c>errorCodes</c> (kod: <see cref="InvalidFormatCode"/>). İstek servise hiç ulaşmaz.
    /// </summary>
    public static IActionResult CreateModelStateProblem(ActionContext context)
    {
        var factory = context.HttpContext.RequestServices.GetRequiredService<ProblemDetailsFactory>();
        var problem = factory.CreateValidationProblemDetails(
            context.HttpContext, context.ModelState, StatusCodes.Status400BadRequest, "İstek parametreleri geçersiz.");
        problem.Extensions["errorCodes"] = context.ModelState
            .Where(entry => entry.Value is { Errors.Count: > 0 })
            .Select(entry => new { field = JsonNamingPolicy.CamelCase.ConvertName(entry.Key), code = InvalidFormatCode })
            .ToArray();

        return ProblemResult(problem);
    }

    private ObjectResult ValidationProblem(HttpContext http, RequestValidationException ex)
    {
        // Alan adları JSON/sorgu parametresi biçiminde (camelCase): startDate, cityId …
        var modelState = new ModelStateDictionary();
        foreach (var failure in ex.Failures)
        {
            modelState.AddModelError(JsonNamingPolicy.CamelCase.ConvertName(failure.Field), failure.Message);
        }

        var problem = _problemDetailsFactory.CreateValidationProblemDetails(
            http, modelState, StatusCodes.Status400BadRequest, "İstek parametreleri geçersiz.");
        problem.Extensions["errorCodes"] = ex.Failures
            .Select(f => new { field = JsonNamingPolicy.CamelCase.ConvertName(f.Field), code = f.Code })
            .ToArray();

        return ProblemResult(problem);
    }

    private ObjectResult Problem(HttpContext http, int status, string title, string detail) =>
        ProblemResult(_problemDetailsFactory.CreateProblemDetails(http, status, title, detail: detail));

    private static ObjectResult ProblemResult(ProblemDetails problem) => new(problem)
    {
        StatusCode = problem.Status,
        ContentTypes = { "application/problem+json" },
    };
}
