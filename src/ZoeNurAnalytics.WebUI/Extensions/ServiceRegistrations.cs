using System.Net.Http.Headers;
using Microsoft.Extensions.Options;
using ZoeNurAnalytics.WebUI.Services.Api;

namespace ZoeNurAnalytics.WebUI.Extensions;

public static class ServiceRegistrations
{
    /// <summary>
    /// WebUI'nin bütün kayıtları. WebUI veriye yalnız API üzerinden ulaşır;
    /// Business ve DataAccess katmanlarına referansı yoktur.
    /// </summary>
    public static IServiceCollection RegisterServices(this IServiceCollection services, IConfiguration configuration)
    {
        // Türkçe harfler (ı, ş, ğ, İ…) HTML'de &#x131; gibi sayısal koda çevrilmesin. Güvenlik değişmez:
        // < > & " ' yine kodlanır; yalnız harf aralıkları "güvenli" sayılır (D74).
        services.AddWebEncoders(options =>
            options.TextEncoderSettings = new System.Text.Encodings.Web.TextEncoderSettings(System.Text.Unicode.UnicodeRanges.All));

        // Paylaşılan parçalar Stitch rehberindeki yerde: Views/Partials/_Ad.cshtml (ad ile çağrılır: "_Badge").
        services.AddControllersWithViews()
            .AddRazorOptions(options => options.ViewLocationFormats.Add("/Views/Partials/{0}.cshtml"));

        services.AddOptions<ApiOptions>()
            .Bind(configuration.GetSection(ApiOptions.SectionName))
            .Validate(o => Uri.TryCreate(o.BaseUrl, UriKind.Absolute, out _), "Api:BaseUrl mutlak bir adres olmalı.")
            .Validate(o => o.TimeoutSeconds is > 0 and <= 100, "Api:TimeoutSeconds 1–100 arasında olmalı.")
            .ValidateOnStart();

        services.AddHttpClient<ISystemApiClient, SystemApiClient>((serviceProvider, client) =>
        {
            var options = serviceProvider.GetRequiredService<IOptions<ApiOptions>>().Value;
            client.BaseAddress = new Uri(options.BaseUrl.TrimEnd('/') + "/");
            client.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds);
            client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        });

        return services;
    }
}
