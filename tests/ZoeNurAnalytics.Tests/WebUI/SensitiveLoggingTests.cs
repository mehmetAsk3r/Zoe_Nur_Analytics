using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;
using ZoeNurAnalytics.DataAccess.Errors;
using ZoeNurAnalytics.DataAccess.Repositories;
using ZoeNurAnalytics.Tests.Api;
using ZoeNurAnalytics.Tests.Business;

namespace ZoeNurAnalytics.Tests.WebUI;

/// <summary>
/// F8.2-B · Hassas bilginin günlüğe sızmaması — uygulamanın GERÇEK appsettings "Logging" düzeyleriyle (test sunucuları
/// varsayılan olarak yapılandırmayı temizler; burada dosyadaki bölüm yeniden yüklenir). Aranan müşteri adı/numarası (sorgu dizesi),
/// bağlantı dizesi ve şifre hiçbir kayıtta görünmemeli; uygulamanın kendi uyarıları yalnız yol ve tür adı yazar.
/// </summary>
public class SensitiveLoggingTests
{
    private const string SearchedName = "Ayşe Gizlitest";
    private const string Secret = "Password=SizintiTesti-7713";

    private static string ProjectDirectory(string project) =>
        Path.Combine(Directory.GetParent(TestWebUiHost.WebUiProjectDirectory)!.FullName, project);

    /// <summary>appsettings.json (+ ortam dosyası) içindeki Logging bölümü — uygulama çalışırken kullanılanın aynısı.</summary>
    private static IConfigurationSection LoggingSection(string project, string environment) =>
        new ConfigurationBuilder()
            .AddJsonFile(Path.Combine(ProjectDirectory(project), "appsettings.json"), optional: false)
            .AddJsonFile(Path.Combine(ProjectDirectory(project), $"appsettings.{environment}.json"), optional: true)
            .Build()
            .GetSection("Logging");

    private static IEnumerable<string> Forms(string text) =>
        [text, Uri.EscapeDataString(text), Uri.EscapeDataString(text).Replace("%20", "+", StringComparison.Ordinal), "Gizlitest"];

    [Theory]
    [InlineData("Production")]
    [InlineData("Development")]
    public async Task OrderSearch_DoesNotWriteTheSearchedTextOrSecrets_ToAnyLog(string environment)
    {
        var apiLogs = new CapturingLoggerProvider();
        var webLogs = new CapturingLoggerProvider();
        var orders = new FakeOrderRepository();
        await using var api = await TestApiHost.StartAsync(TestApiHost.UnreachableConnectionString, environment, services =>
        {
            services.AddSingleton<IOrderRepository>(orders);
            services.AddSingleton<IDashboardRepository>(new FakeDashboardRepository());
            services.AddSingleton<ISalesIntelligenceRepository>(new FakeSalesIntelligenceRepository());
            services.AddLogging(l => l.AddConfiguration(LoggingSection("ZoeNurAnalytics.API", environment)));
            services.AddSingleton<ILoggerProvider>(apiLogs);
        });
        await using var web = await TestWebUiHost.StartAsync(
            environment,
            apiClient: CountingSystemApiClient.Connected(),
            apiBaseUrl: $"http://localhost:{api.Client.BaseAddress!.Port}/",
            configureBuilder: b =>
            {
                b.Logging.AddConfiguration(LoggingSection("ZoeNurAnalytics.WebUI", environment));
                b.Services.AddSingleton<ILoggerProvider>(webLogs);
            });

        var query = Uri.EscapeDataString(SearchedName);
        Assert.Equal(System.Net.HttpStatusCode.OK, (await web.Client.GetAsync($"/Orders?q={query}")).StatusCode);
        await web.Client.GetAsync($"/Orders/Export?q={query}");
        Assert.Equal(SearchedName, orders.LastCriteria!.CustomerName);          // arama gerçekten API'ye ve repository'ye ulaştı

        foreach (var (name, text) in new[] { ("API", apiLogs.AllText), ("WebUI", webLogs.AllText) })
        {
            foreach (var form in Forms(SearchedName))
            {
                Assert.False(text.Contains(form, StringComparison.OrdinalIgnoreCase), $"{name} günlüğünde aranan metin var ({form}):\n{text}");
            }
            Assert.DoesNotContain("search=", text, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public async Task DatabaseUnavailable_LogsOnlyTheExceptionType_NotTheConnectionDetails()
    {
        var logs = new CapturingLoggerProvider();
        var orders = new FakeOrderRepository
        {
            ThrowOnExplore = new DataSourceUnavailableException(new InvalidOperationException($"Server=gizli;{Secret}")),
        };
        await using var api = await TestApiHost.StartAsync(TestApiHost.UnreachableConnectionString, "Production", services =>
        {
            services.AddSingleton<IOrderRepository>(orders);
            services.AddSingleton<IDashboardRepository>(new FakeDashboardRepository());
            services.AddSingleton<ISalesIntelligenceRepository>(new FakeSalesIntelligenceRepository());
            services.AddSingleton<ILoggerProvider>(logs);   // yapılandırmasız → Information ve üstü HER kayıt yakalanır (en sıkı)
        });

        var response = await api.Client.GetAsync($"/api/orders/explore?startDate=2025-01-01&endDate=2025-12-31&search={Uri.EscapeDataString(SearchedName)}");

        Assert.Equal(System.Net.HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Contains(logs.Entries, e => e.Contains("Veri kaynağına ulaşılamadı", StringComparison.Ordinal));
        Assert.DoesNotContain(Secret, logs.AllText);
        Assert.DoesNotContain("Server=gizli", logs.AllText);
        Assert.DoesNotContain(Secret, await response.Content.ReadAsStringAsync());
    }
}
