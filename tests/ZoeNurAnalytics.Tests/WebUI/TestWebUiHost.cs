using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ZoeNurAnalytics.WebUI.Controllers;
using ZoeNurAnalytics.WebUI.Extensions;
using ZoeNurAnalytics.WebUI.Services.Api;

namespace ZoeNurAnalytics.Tests.WebUI;

/// <summary>
/// WebUI'yi test içinde GERÇEK Kestrel ile (127.0.0.1, rastgele port) başlatır; uygulamanın kendi
/// <c>RegisterServices</c> + <c>UseWebUiPipeline</c> kodu ve derlenmiş Razor görünümleri kullanılır.
/// İçerik kökü gerçek WebUI klasörüdür (wwwroot'taki yerel CSS/JS/font dosyaları sunulur). Yeni NuGet paketi yok.
/// </summary>
internal sealed class TestWebUiHost : IAsyncDisposable
{
    /// <summary>Dinleyicisi olmayan adres: API "kapalı" senaryosu gerçek HttpClient ile.</summary>
    public const string UnreachableApi = "https://127.0.0.1:1/";

    private readonly WebApplication _app;

    private TestWebUiHost(WebApplication app, HttpClient client)
    {
        _app = app;
        Client = client;
    }

    public HttpClient Client { get; }

    public IServiceProvider Services => _app.Services;

    public static string WebUiProjectDirectory
    {
        get
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "ZoeNurAnalytics.sln")))
            {
                dir = dir.Parent;
            }
            return Path.Combine(dir?.FullName ?? throw new InvalidOperationException("ZoeNurAnalytics.sln bulunamadı."),
                "src", "ZoeNurAnalytics.WebUI");
        }
    }

    public static async Task<TestWebUiHost> StartAsync(
        string environment = "Production",
        ISystemApiClient? apiClient = null,
        string apiBaseUrl = UnreachableApi,
        bool withComponentTestController = false,
        IDashboardApiClient? dashboardApiClient = null,
        int apiTimeoutSeconds = 5,
        IOrdersApiClient? ordersApiClient = null,
        Action<WebApplicationBuilder>? configureBuilder = null)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = environment,
            ApplicationName = typeof(HomeController).Assembly.GetName().Name,
            ContentRootPath = WebUiProjectDirectory,
        });

        builder.Configuration.Sources.Clear();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Api:BaseUrl"] = apiBaseUrl,
            ["Api:TimeoutSeconds"] = apiTimeoutSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["AllowedHosts"] = "localhost",
        });
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();

        builder.Services.RegisterServices(builder.Configuration);
        if (apiClient is not null)
        {
            builder.Services.AddSingleton(apiClient); // typed client kaydından sonra: bu kazanır
        }
        if (dashboardApiClient is not null)
        {
            // Verilmezse gerçek Typed HttpClient kullanılır (apiBaseUrl; varsayılan ulaşılamayan adres → "Bağlantı yok" durumları).
            builder.Services.AddSingleton(dashboardApiClient);
        }
        if (ordersApiClient is not null)
        {
            builder.Services.AddSingleton(ordersApiClient); // F8: Sipariş Yönetimi API çifti
        }
        if (withComponentTestController)
        {
            builder.Services.AddControllersWithViews().AddApplicationPart(typeof(ComponentTestController).Assembly);
        }
        configureBuilder?.Invoke(builder); // F8.2-B: günlük yakalama + gerçek Logging yapılandırması

        var app = builder.Build();
        app.UseWebUiPipeline();
        await app.StartAsync();

        var address = new Uri(app.Urls.First());
        var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { BaseAddress = address, Timeout = TimeSpan.FromSeconds(30) };
        client.DefaultRequestHeaders.Host = $"localhost:{address.Port}";
        return new TestWebUiHost(app, client);
    }

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await _app.StopAsync();
        await _app.DisposeAsync();
    }
}
