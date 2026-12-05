using Microsoft.OpenApi;
using ZoeNurAnalytics.API.Errors;
using ZoeNurAnalytics.API.RateLimiting;
using ZoeNurAnalytics.Business.Extensions;
using ZoeNurAnalytics.DataAccess.Extensions;

namespace ZoeNurAnalytics.API.Extensions;

public static class ServiceRegistrations
{
    /// <summary>
    /// API'nin bütün kayıtları tek yerde: Program.cs yalnız bu metodu ve <see cref="PipelineExtensions.UseApiPipeline"/>'ı çağırır.
    /// </summary>
    public static IServiceCollection AddApiServices(this IServiceCollection services, IConfiguration configuration)
    {
        // Bilinen Business hataları → 400/503/504 (ApiExceptionFilter). Bilinmeyenler → UseExceptionHandler → 500.
        services.AddControllers(options =>
            {
                options.Filters.Add<ApiExceptionFilter>();

                // Biçim (model bağlama) hataları Türkçe; kullanıcının değeri yankılanır, iç ayrıntı yok.
                var messages = options.ModelBindingMessageProvider;
                messages.SetAttemptedValueIsInvalidAccessor((value, field) => $"'{value}' değeri {field} için geçerli değil.");
                messages.SetValueIsInvalidAccessor(value => $"'{value}' geçerli bir değer değil.");
                messages.SetValueMustBeANumberAccessor(field => $"{field} bir sayı olmalıdır.");
                messages.SetUnknownValueIsInvalidAccessor(field => $"{field} için verilen değer geçerli değil.");
            })
            .AddJsonOptions(options =>
                // ValidationProblemDetails.errors anahtarları da camelCase (startDate, cityId) — iki hata yolu aynı biçimde.
                options.JsonSerializerOptions.DictionaryKeyPolicy = System.Text.Json.JsonNamingPolicy.CamelCase)
            .ConfigureApiBehaviorOptions(options =>
                options.InvalidModelStateResponseFactory = ApiExceptionFilter.CreateModelStateProblem);
        services.AddProblemDetails();
        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc("v1", new OpenApiInfo
            {
                Title = "Zonurix Analytics API",
                Version = "v1",
                Description =
                    "Salt okunur e-ticaret analitiği. Bütün uçlar GET'tir; veri yazma yoktur. " +
                    "Tarihler yyyy-MM-dd ve iki uç dahil. Hatalar RFC 9457 ProblemDetails biçimindedir. " +
                    "Sözleşme: docs/api.md",
            });

            // XML yorumları: controller açıklamaları (API) + istek/yanıt modelleri ve örnekler (Entity).
            foreach (var xml in new[] { "ZoeNurAnalytics.API.xml", "ZoeNurAnalytics.Entity.xml" })
            {
                var path = Path.Combine(AppContext.BaseDirectory, xml);
                if (File.Exists(path))
                {
                    options.IncludeXmlComments(path, includeControllerXmlComments: true);
                }
            }
        });

        // S10 · D113: CSV ucunun hız sınırı (yerleşik RateLimiter, paket yok).
        services.AddCsvExportRateLimiting(configuration);

        services.AddSingleton(TimeProvider.System);

        services.AddDataAccessServices(configuration);
        services.AddBusinessServices();

        return services;
    }
}
