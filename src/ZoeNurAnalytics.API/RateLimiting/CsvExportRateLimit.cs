using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace ZoeNurAnalytics.API.RateLimiting;

/// <summary>
/// CSV dışa aktarma ucunun hız sınırı (S10 · D113). Paket YOK: ASP.NET Core'un yerleşik RateLimiter'ı.
/// Sabit pencere, kuyruk yok: pencere dolunca istek BEKLETİLMEZ, hemen 429 + <c>Retry-After</c> + ProblemDetails döner.
/// Bölüm anahtarı istemci IP'sidir; API yalnız localhost dinlediği için pratikte tek bölüm (WebUI) — yani uç başına toplam sınır.
/// </summary>
public sealed class CsvExportRateLimitOptions
{
    public const string SectionName = "RateLimiting:CsvExport";

    /// <summary>Penceredeki en fazla istek. Varsayılan 10.</summary>
    public int PermitLimit { get; set; } = 10;

    /// <summary>Pencere süresi (saniye). Varsayılan 60.</summary>
    public int WindowSeconds { get; set; } = 60;
}

public static class CsvExportRateLimit
{
    public const string PolicyName = "csv-export";

    public static IServiceCollection AddCsvExportRateLimiting(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<CsvExportRateLimitOptions>()
            .Bind(configuration.GetSection(CsvExportRateLimitOptions.SectionName))
            .Validate(o => o.PermitLimit > 0 && o.WindowSeconds > 0, "CSV hız sınırı pozitif olmalıdır.")
            .ValidateOnStart();

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(PolicyName, http =>
            {
                var limits = http.RequestServices.GetRequiredService<IOptions<CsvExportRateLimitOptions>>().Value;
                return RateLimitPartition.GetFixedWindowLimiter(
                    http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = limits.PermitLimit,
                        Window = TimeSpan.FromSeconds(limits.WindowSeconds),
                        QueueLimit = 0,
                        AutoReplenishment = true,
                    });
            });
            options.OnRejected = WriteRejectionAsync;
        });

        return services;
    }

    private static async ValueTask WriteRejectionAsync(OnRejectedContext context, CancellationToken cancellationToken)
    {
        var http = context.HttpContext;
        var retryAfter = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var wait)
            ? (int)Math.Ceiling(wait.TotalSeconds)
            : (int?)null;
        if (retryAfter is { } seconds)
        {
            http.Response.Headers.RetryAfter = seconds.ToString(CultureInfo.InvariantCulture);
        }

        var problems = http.RequestServices.GetRequiredService<IProblemDetailsService>();
        await problems.WriteAsync(new ProblemDetailsContext
        {
            HttpContext = http,
            ProblemDetails = new ProblemDetails
            {
                Status = StatusCodes.Status429TooManyRequests,
                Title = "Çok fazla dışa aktarma isteği",
                Detail = retryAfter is { } s
                    ? $"CSV dışa aktarma sınırına ulaşıldı. {s} saniye sonra tekrar deneyin."
                    : "CSV dışa aktarma sınırına ulaşıldı. Biraz sonra tekrar deneyin.",
            },
        });
    }
}
