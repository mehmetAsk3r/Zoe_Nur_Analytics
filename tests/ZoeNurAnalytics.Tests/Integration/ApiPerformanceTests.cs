using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using Xunit;
using Xunit.Abstractions;
using ZoeNurAnalytics.Entity.Common;
using ZoeNurAnalytics.Entity.Dashboard;
using ZoeNurAnalytics.Entity.Orders;
using ZoeNurAnalytics.Entity.SalesIntelligence;

namespace ZoeNurAnalytics.Tests.Integration;

/// <summary>
/// HTTP yanıt süresi (F5b): istemcinin isteği göndermesinden yanıt gövdesinin tamamı okunana kadar geçen süre —
/// Kestrel + MVC + model bağlama + Business + Dapper + SQL + JSON. SQL süresi (F4, sunucu DMV) ve Dapper süresi
/// (F5, repository çağrısı) ile AYNI ŞEY DEĞİLDİR; ayrı tabloda raporlanır (performance.md §9).
/// Yerel geri döngü (127.0.0.1, HTTP, keep-alive), Production ortamı. 1 ısınma + 7 ölçüm; her yanıt referansla doğrulanır.
/// Eşik iddiası yok. Çalıştırma: dotnet test --filter "Category=Performance" (tek başına).
/// CSV: ZOENUR_API_PERF_OUTPUT ortam değişkeni bir dosya yolu gösterirse ham ölçümler oraya yazılır.
/// </summary>
[Collection(DatabaseCollection.Name)]
[Trait("Category", "Performance")]
public class ApiPerformanceTests : IClassFixture<RealApiServerFixture>
{
    private const int Runs = 7;

    private readonly HttpClient _client;
    private readonly ITestOutputHelper _output;

    public ApiPerformanceTests(RealApiServerFixture server, ITestOutputHelper output)
    {
        _client = server.Host.Client;
        _output = output;
    }

    [Fact]
    public async Task MeasureHttpResponses_FiveReferenceScenarios()
    {
        var json = RealApiServerFixture.Json;
        var scenarios = new (string Case, string Url, Func<string, string> Fingerprint, string Expected)[]
        {
            ("Q01", RealApiServerFixture.KpisUrl,
                b => ReferenceResults.Format(JsonSerializer.Deserialize<DashboardKpiDto>(b, json)!), ReferenceResults.Kpis),
            ("Q02-P1", RealApiServerFixture.OrdersUrl(1),
                b => ReferenceResults.Hash(JsonSerializer.Deserialize<PagedResult<OrderListItemDto>>(b, json)!.Items), ReferenceResults.OrdersPage1Sha256),
            ("Q02-P1000", RealApiServerFixture.OrdersUrl(1000),
                b => ReferenceResults.Hash(JsonSerializer.Deserialize<PagedResult<OrderListItemDto>>(b, json)!.Items), ReferenceResults.OrdersPage1000Sha256),
            ("Q03", RealApiServerFixture.TopCategoriesUrl,
                b => ReferenceResults.Hash(JsonSerializer.Deserialize<List<TopCategoryDto>>(b, json)!), ReferenceResults.TopCategoriesSha256),
            ("Q04", RealApiServerFixture.RepeatRateUrl,
                b => ReferenceResults.Format(JsonSerializer.Deserialize<RepeatCustomerRateDto>(b, json)!), ReferenceResults.RepeatCustomerRate),
        };

        var inv = CultureInfo.InvariantCulture;
        var csv = new StringBuilder("Case,Run,ElapsedMs,Status,ResponseBytes\n");
        _output.WriteLine("Case        min ms   median ms   max ms   status   bytes");

        foreach (var (name, url, fingerprint, expected) in scenarios)
        {
            var (_, _, warmBody) = await Send(url); // ısınma (ölçülmez)
            Assert.Equal(expected, fingerprint(warmBody));

            var samples = new double[Runs];
            var status = 0;
            var bytes = 0;
            for (var run = 0; run < Runs; run++)
            {
                var (elapsed, response, body) = await Send(url);
                samples[run] = elapsed;
                status = (int)response;
                bytes = Encoding.UTF8.GetByteCount(body);

                Assert.Equal(HttpStatusCode.OK, response);
                Assert.Equal(expected, fingerprint(body)); // doğrulama süreye dahil değil
                csv.Append(inv, $"{name},{run + 1},{elapsed:F2},{status},{bytes}\n");
            }

            Array.Sort(samples);
            _output.WriteLine(string.Format(inv, "{0,-10} {1,7:F2} {2,10:F2} {3,9:F2} {4,8} {5,7}",
                name, samples[0], samples[Runs / 2], samples[^1], status, bytes));
        }

        var outputPath = Environment.GetEnvironmentVariable("ZOENUR_API_PERF_OUTPUT");
        if (!string.IsNullOrWhiteSpace(outputPath))
        {
            await File.WriteAllTextAsync(outputPath, csv.ToString());
        }
    }

    /// <summary>Süre = istek gönderimi → gövdenin tamamı okundu.</summary>
    private async Task<(double ElapsedMs, HttpStatusCode Status, string Body)> Send(string url)
    {
        var started = Stopwatch.GetTimestamp();
        using var response = await _client.GetAsync(url, HttpCompletionOption.ResponseContentRead);
        var body = await response.Content.ReadAsStringAsync();
        var elapsed = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
        return (elapsed, response.StatusCode, body);
    }
}
