using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ZoeNurAnalytics.API.Controllers;
using ZoeNurAnalytics.API.Extensions;

namespace ZoeNurAnalytics.Tests.Api;

/// <summary>
/// API'yi test içinde GERÇEK Kestrel sunucusuyla, rastgele bir yerel portta (127.0.0.1) başlatır.
/// Uygulamanın kendi <c>AddApiServices</c> + <c>UseApiPipeline</c> kodunu kullanır; istekler gerçek HTTP'dir.
/// Yeni NuGet paketi gerektirmez (Microsoft.AspNetCore.Mvc.Testing yerine). İsteğe bağlı olarak
/// servis kayıtları test çiftleriyle değiştirilebilir. Host başlığı "localhost": AllowedHosts kuralı da sınanır.
/// </summary>
internal sealed class TestApiHost : IAsyncDisposable
{
    /// <summary>Şifresiz; hiçbir dinleyicinin olmadığı port 1 → bağlantı hemen reddedilir (gerçek SqlClient hatası).</summary>
    public const string UnreachableConnectionString =
        "Server=tcp:127.0.0.1,1;Database=Unused;Integrated Security=True;TrustServerCertificate=True;Connect Timeout=3;Pooling=false";

    private readonly WebApplication _app;

    private TestApiHost(WebApplication app, HttpClient client)
    {
        _app = app;
        Client = client;
    }

    public HttpClient Client { get; }

    public IServiceProvider Services => _app.Services;

    public static async Task<TestApiHost> StartAsync(
        string connectionString,
        string environment = "Production",
        Action<IServiceCollection>? configureServices = null)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = environment,
            ApplicationName = typeof(SystemController).Assembly.GetName().Name, // controller keşfi API derlemesinden
            ContentRootPath = AppContext.BaseDirectory,
        });

        // Yapılandırma yalnız buradan: makinedeki appsettings/secret'lar karışmaz.
        builder.Configuration.Sources.Clear();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:ZoeNurAnalyticsDb"] = connectionString,
            ["DataAccess:CommandTimeoutSeconds"] = "30",
            ["AllowedHosts"] = "localhost",
        });
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();

        builder.Services.AddApiServices(builder.Configuration);
        configureServices?.Invoke(builder.Services);

        var app = builder.Build();
        app.UseApiPipeline();
        await app.StartAsync();

        var address = new Uri(app.Urls.First());
        var client = new HttpClient { BaseAddress = address, Timeout = TimeSpan.FromSeconds(60) };
        client.DefaultRequestHeaders.Host = $"localhost:{address.Port}";
        return new TestApiHost(app, client);
    }

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await _app.StopAsync();
        await _app.DisposeAsync();
    }
}
