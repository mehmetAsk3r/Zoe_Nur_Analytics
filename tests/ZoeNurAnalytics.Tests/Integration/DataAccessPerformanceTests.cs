using System.Diagnostics;
using System.Globalization;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using Xunit.Abstractions;
using ZoeNurAnalytics.DataAccess.Repositories;
using ZoeNurAnalytics.Entity.Dashboard;
using ZoeNurAnalytics.Entity.Orders;
using ZoeNurAnalytics.Entity.SalesIntelligence;

namespace ZoeNurAnalytics.Tests.Integration;

/// <summary>
/// C# veri erişim süresi (F5): repository çağrısının istemcide ölçülen duvar saati süresi =
/// havuzdan bağlantı + SP çalıştırma + ağ + Dapper eşlemesi. SQL benchmark'ı (F3/F4, sunucu tarafı
/// dm_exec_query_stats) ile AYNI ŞEY DEĞİLDİR; iki tablo karıştırılmaz (performance.md §8).
/// Protokol F3/F4 ile aynı: 1 ısınma + 7 ölçüm, sıcak önbellek, min/medyan/maks.
/// Süre için eşik iddiası YOKTUR (makineye bağlı); her çalıştırmanın sonucu referansla doğrulanır.
/// Çalıştırma: dotnet test --filter "Category=Performance"
/// CSV: ZOENUR_PERF_OUTPUT ortam değişkeni bir dosya yolu gösterirse ham ölçümler oraya yazılır.
/// </summary>
[Collection(DatabaseCollection.Name)]
[Trait("Category", "Performance")]
public class DataAccessPerformanceTests
{
    private const int Runs = 7;

    private readonly DatabaseFixture _fixture;
    private readonly ITestOutputHelper _output;

    public DataAccessPerformanceTests(DatabaseFixture fixture, ITestOutputHelper output)
    {
        _fixture = fixture;
        _output = output;
    }

    [Fact]
    public async Task MeasureRepositoryCalls_FiveReferenceScenarios()
    {
        await using var scope = _fixture.Services.CreateAsyncScope();
        var dashboard = scope.ServiceProvider.GetRequiredService<IDashboardRepository>();
        var orders = scope.ServiceProvider.GetRequiredService<IOrderRepository>();
        var sales = scope.ServiceProvider.GetRequiredService<ISalesIntelligenceRepository>();
        var (start, end) = (ReferenceResults.StartDate, ReferenceResults.EndDate);
        var ct = CancellationToken.None;

        // Fetch = ölçülen repository çağrısı; Fingerprint = doğrulama (süreye dahil DEĞİL).
        var scenarios = new (string Case, Func<Task<object>> Fetch, Func<object, string> Fingerprint, string Expected)[]
        {
            ("Q01", async () => await dashboard.GetKpisAsync(start, end, ct),
                r => ReferenceResults.Format((DashboardKpiDto)r), ReferenceResults.Kpis),
            ("Q02-P1", async () => await orders.SearchAsync(start, end, ReferenceResults.CityId, ReferenceResults.Status, 1, ReferenceResults.PageSize, ct),
                r => ReferenceResults.Hash((IReadOnlyList<OrderListItemDto>)r), ReferenceResults.OrdersPage1Sha256),
            ("Q02-P1000", async () => await orders.SearchAsync(start, end, ReferenceResults.CityId, ReferenceResults.Status, 1000, ReferenceResults.PageSize, ct),
                r => ReferenceResults.Hash((IReadOnlyList<OrderListItemDto>)r), ReferenceResults.OrdersPage1000Sha256),
            ("Q03", async () => await sales.GetTopCategoriesAsync(start, end, ct),
                r => ReferenceResults.Hash((IReadOnlyList<TopCategoryDto>)r), ReferenceResults.TopCategoriesSha256),
            ("Q04", async () => await sales.GetRepeatCustomerRateAsync(start, end, ct),
                r => ReferenceResults.Format((RepeatCustomerRateDto)r), ReferenceResults.RepeatCustomerRate),
        };

        var inv = CultureInfo.InvariantCulture;
        var csv = new StringBuilder("Case,Run,ElapsedMs\n");
        _output.WriteLine("Case        min ms   median ms   max ms");

        foreach (var (name, fetch, fingerprint, expected) in scenarios)
        {
            Assert.Equal(expected, fingerprint(await fetch())); // ısınma (ölçülmez)

            var samples = new double[Runs];
            for (var run = 0; run < Runs; run++)
            {
                var started = Stopwatch.GetTimestamp();
                var result = await fetch();
                samples[run] = Stopwatch.GetElapsedTime(started).TotalMilliseconds;

                Assert.Equal(expected, fingerprint(result)); // ölçülen her çağrı doğru sonucu döndürdü
                csv.Append(inv, $"{name},{run + 1},{samples[run]:F2}\n");
            }

            Array.Sort(samples);
            _output.WriteLine(string.Format(inv, "{0,-10} {1,7:F2} {2,10:F2} {3,9:F2}", name, samples[0], samples[Runs / 2], samples[^1]));
        }

        var outputPath = Environment.GetEnvironmentVariable("ZOENUR_PERF_OUTPUT");
        if (!string.IsNullOrWhiteSpace(outputPath))
        {
            await File.WriteAllTextAsync(outputPath, csv.ToString());
        }
    }
}
