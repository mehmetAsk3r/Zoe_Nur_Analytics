using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Dapper;
using Microsoft.AspNetCore.HostFiltering;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using Xunit.Abstractions;
using ZoeNurAnalytics.Business.Services;
using ZoeNurAnalytics.DataAccess.Repositories;
using ZoeNurAnalytics.Entity.Dashboard;
using ZoeNurAnalytics.Tests.Api;
using ZoeNurAnalytics.Tests.WebUI;
using ZoeNurAnalytics.WebUI.Services.Dashboard;

namespace ZoeNurAnalytics.Tests.Integration;

/// <summary>
/// F7 ölçümü (performance.md §12): Genel Bakış'ın uçları üç AYRI metrikle —
/// <list type="number">
/// <item><b>Dapper:</b> repository çağrısı (bağlantı + SP + eşleme).</item>
/// <item><b>HTTP:</b> API'ye istek → gövdenin tamamı (Kestrel + MVC + Business + Dapper + JSON).</item>
/// <item><b>Sayfa:</b> gerçek WebUI → gerçek API → gerçek DB; "veri" = <see cref="IDashboardPageService.BuildAsync"/> (8 paralel çağrı),
///       "sayfa" = tarayıcı isteği → HTML'nin tamamı; Razor çizimi ≈ sayfa − veri (türetilmiş, ayrı satır).</item>
/// <item><b>Eşzamanlılık:</b> N sayfa aynı anda; SQL Express bellek tahsisi (<c>dm_exec_query_memory_grants</c>) örneklenir,
///       <c>RESOURCE_SEMAPHORE</c> beklemesi önce/sonra okunur (veri değiştirmeyen DMV sorgusu; hiçbir şey sıfırlanmaz).</item>
/// </list>
/// Her ölçülen yanıt doğrulanır (365 gün = bağımsız referans hash'i; sayfa = 4 KPI + 5 bölüm Ready). Eşik iddiası yok.
/// CSV: <c>ZOENUR_F7_PERF_OUTPUT</c> bir klasör gösterirse ham ölçümler oraya yazılır.
/// </summary>
[Collection(DatabaseCollection.Name)]
[Trait("Category", "Performance")]
public class DashboardF7PerformanceTests
{
    private const int Runs = 7;
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static readonly (string Label, DateOnly Start, DateOnly End)[] Ranges =
    [
        ("1d", new(2025, 12, 31), new(2025, 12, 31)),
        ("30d", new(2025, 12, 2), new(2025, 12, 31)),
        ("365d", new(2025, 1, 1), new(2025, 12, 31)),
        ("ALL", new(2023, 12, 1), new(2026, 11, 30)),
        ("EMPTY", new(2026, 12, 1), new(2026, 12, 31)),
    ];

    private readonly DatabaseFixture _fixture;
    private readonly ITestOutputHelper _output;
    private readonly StringBuilder _csv = new("Layer,Case,Range,Run,ElapsedMs,Status,Bytes\n");

    public DashboardF7PerformanceTests(DatabaseFixture fixture, ITestOutputHelper output)
    {
        _fixture = fixture;
        _output = output;
    }

    private async Task<double[]> Measure(string layer, string name, string range, Func<Task<(int Status, int Bytes)>> call)
    {
        await call(); // ısınma (ölçülmez)
        var samples = new double[Runs];
        for (var run = 0; run < Runs; run++)
        {
            var started = Stopwatch.GetTimestamp();
            var (status, bytes) = await call();
            samples[run] = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            _csv.Append(Inv, $"{layer},{name},{range},{run + 1},{samples[run]:F2},{status},{bytes}\n");
        }
        Array.Sort(samples);
        _output.WriteLine(string.Format(Inv, "{0,-6} {1,-10} {2,-6} min {3,8:F2}  median {4,8:F2}  max {5,8:F2}",
            layer, name, range, samples[0], samples[Runs / 2], samples[^1]));
        return samples;
    }

    [Fact]
    public async Task MeasureDashboard_DapperHttpPageAndConcurrency()
    {
        var ct = CancellationToken.None;

        // ---------- 1. Dapper ----------
        await using (var scope = _fixture.Services.CreateAsyncScope())
        {
            var repo = scope.ServiceProvider.GetRequiredService<IDashboardRepository>();
            await Measure("Dapper", "coverage", "-", async () => { await repo.GetDataCoverageAsync(ct); return (0, 0); });
            foreach (var (label, s, e) in Ranges)
            {
                var (ws, we) = SalesTrendWindow.For(e); // uygulama trendi pencereyle ister (D85)
                await Measure("Dapper", "kpis", label, async () => { await repo.GetKpisAsync(s, e, ct); return (0, 0); });
                await Measure("Dapper", "trend", label, async () => { await repo.GetMonthlySalesAsync(ws, we, ct); return (0, 0); });
                await Measure("Dapper", "cities", label, async () => { await repo.GetTopCitiesAsync(s, e, ct); return (0, 0); });
                await Measure("Dapper", "status", label, async () => { await repo.GetOrderStatusDistributionAsync(s, e, ct); return (0, 0); });
                await Measure("Dapper", "products", label, async () => { await repo.GetTopProductsAsync(s, e, ct); return (0, 0); });
            }

            // Doğrulama (süreye dahil değil): Dapper sonucu bağımsız referansla aynı
            var y = Ranges[2];
            var cities = await repo.GetTopCitiesAsync(y.Start, y.End, ct);
            Assert.Equal(DashboardF7IntegrationTests.CitiesSha256, DashboardF7IntegrationTests.Sha256(
                cities.Select(c => DashboardF7IntegrationTests.Join(c.CityId, c.CityName, c.Revenue, c.OrderCount, c.RevenueSharePct))));
        }

        // ---------- 2. HTTP (API) ----------
        var (_, connectionString) = await DatabaseFixture.ResolveAsync();
        await using var api = await TestApiHost.StartAsync(connectionString, "Production",
            services => services.Configure<HostFilteringOptions>(o => o.AllowedHosts = ["localhost", "127.0.0.1"]));
        var json = new JsonSerializerOptions(JsonSerializerDefaults.Web);

        async Task<(int, int)> Http(string url, Action<string>? verify = null)
        {
            using var response = await api.Client.GetAsync(url, HttpCompletionOption.ResponseContentRead);
            var body = await response.Content.ReadAsStringAsync();
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            verify?.Invoke(body);
            return ((int)response.StatusCode, Encoding.UTF8.GetByteCount(body));
        }

        await Measure("Http", "coverage", "-", () => Http("/api/dashboard/data-coverage"));
        foreach (var (label, s, e) in Ranges)
        {
            var q = $"startDate={s:yyyy-MM-dd}&endDate={e:yyyy-MM-dd}";
            Action<string>? products = label == "365d"
                ? b => Assert.Equal(DashboardF7IntegrationTests.ProductsSha256, DashboardF7IntegrationTests.Sha256(
                    JsonSerializer.Deserialize<List<TopProductDto>>(b, json)!.Select(p => DashboardF7IntegrationTests.Join(
                        p.ProductId, p.Sku, p.ProductName, p.CategoryName, p.UnitsSold, p.Revenue, p.RevenueSharePct))))
                : null;
            await Measure("Http", "kpis", label, () => Http("/api/dashboard/kpis?" + q));
            await Measure("Http", "trend", label, () => Http("/api/dashboard/sales-trend?" + q));
            await Measure("Http", "cities", label, () => Http("/api/dashboard/top-cities?" + q));
            await Measure("Http", "status", label, () => Http("/api/dashboard/order-status-distribution?" + q));
            await Measure("Http", "products", label, () => Http("/api/dashboard/top-products?" + q, products));
            await Measure("Http", "categories", label, () => Http("/api/sales-intelligence/top-categories?" + q));
            await Measure("Http", "repeat", label, () => Http("/api/sales-intelligence/repeat-customer-rate?" + q));
        }

        // ---------- 3. Sayfa (gerçek WebUI → gerçek API → DB) ----------
        // Zaman aşımı üretimdeki gibi 10 sn (appsettings Api:TimeoutSeconds, S8)
        await using var web = await TestWebUiHost.StartAsync(apiBaseUrl: $"http://127.0.0.1:{api.Client.BaseAddress!.Port}/", apiTimeoutSeconds: 10);
        var pageService = web.Services.GetRequiredService<IDashboardPageService>();
        var pages = new (string Label, string Query, DashboardQuery Model)[]
        {
            ("today", "range=today", new("today", null, null)),
            ("30d", "range=30d", new("30d", null, null)),
            ("ytd", "range=ytd", new("ytd", null, null)),
            ("365d", "range=365d", new("365d", null, null)),
            ("all", "range=all", new("all", null, null)),
            ("custom2025", "range=custom&start=2025-01-01&end=2025-12-31", new("custom", new(2025, 1, 1), new(2025, 12, 31))),
            ("emptyDec26", "range=custom&start=2026-12-01&end=2026-12-31", new("custom", new(2026, 12, 1), new(2026, 12, 31))),
        };

        async Task<(int, int)> Page(string query, bool expectData)
        {
            using var response = await web.Client.GetAsync("/?" + query, HttpCompletionOption.ResponseContentRead);
            var html = await response.Content.ReadAsStringAsync();
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            if (expectData)
            {
                Assert.Equal(4, Regex.Matches(html, "data-kpi-state=\"Ready\"").Count);
                Assert.Equal(6, Regex.Matches(html, "data-zn-section data-state=\"Ready\"").Count);
            }
            return ((int)response.StatusCode, Encoding.UTF8.GetByteCount(html));
        }

        foreach (var (label, query, model) in pages)
        {
            var expectData = label != "emptyDec26";
            await Measure("Data", "page-data", label, async () =>
            {
                await using var scope = web.Services.CreateAsyncScope();
                var vm = await scope.ServiceProvider.GetRequiredService<IDashboardPageService>().BuildAsync(model, ct);
                return (0, vm.Kpis.Count);
            });
            await Measure("Page", "page", label, () => Page(query, expectData));
        }

        // ---------- 4. Eşzamanlılık + SQL Express bellek tahsisi ----------
        _csv.Append("\nLayer,Concurrency,Round,Load,ElapsedMs\n");
        var monitor = new SqlConnectionStringBuilder(connectionString) { ApplicationName = "ZN-F7-perf-monitor", Pooling = false }.ConnectionString;
        _output.WriteLine("");
        _output.WriteLine("N  rounds  page median  page max   grant peak MB  waiting peak  RESOURCE_SEMAPHORE Δwaits  Δms");
        var concurrencyReport = new StringBuilder("Concurrency,Rounds,PageMedianMs,PageMaxMs,PeakGrantedMb,PeakRequestedMb,PeakWaitingGrants,SemaphoreWaitsDelta,SemaphoreWaitMsDelta\n");
        foreach (var n in new[] { 1, 2, 4, 8 })
        {
            const int rounds = 3;
            var before = await SemaphoreWaits(monitor);
            using var stop = new CancellationTokenSource();
            var sampler = SampleGrants(monitor, stop.Token);
            var times = new ConcurrentBag<double>();
            for (var round = 1; round <= rounds; round++)
            {
                var r = round;
                await Task.WhenAll(Enumerable.Range(1, n).Select(async load =>
                {
                    var started = Stopwatch.GetTimestamp();
                    await Page("range=365d", expectData: true);
                    var ms = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
                    times.Add(ms);
                    lock (_csv) { _csv.Append(Inv, $"Concurrent,{n},{r},{load},{ms:F2}\n"); }
                }));
            }
            stop.Cancel();
            var (peakGranted, peakRequested, peakWaiting) = await sampler;
            var after = await SemaphoreWaits(monitor);
            var sorted = times.OrderBy(t => t).ToArray();
            var median = sorted[sorted.Length / 2];
            _output.WriteLine(string.Format(Inv, "{0,-2} {1,6} {2,12:F1} {3,9:F1} {4,14:F1} {5,13} {6,25} {7,5}",
                n, rounds, median, sorted[^1], peakGranted, peakWaiting, after.Count - before.Count, after.WaitMs - before.WaitMs));
            concurrencyReport.Append(Inv, $"{n},{rounds},{median:F1},{sorted[^1]:F1},{peakGranted:F1},{peakRequested:F1},{peakWaiting},{after.Count - before.Count},{after.WaitMs - before.WaitMs}\n");
        }

        var outputDir = Environment.GetEnvironmentVariable("ZOENUR_F7_PERF_OUTPUT");
        if (!string.IsNullOrWhiteSpace(outputDir))
        {
            Directory.CreateDirectory(outputDir);
            await File.WriteAllTextAsync(Path.Combine(outputDir, "F7_app_runs.csv"), _csv.ToString());
            await File.WriteAllTextAsync(Path.Combine(outputDir, "F7_concurrency.csv"), concurrencyReport.ToString());
        }
    }

    /// <summary>Sunucu genelinde RESOURCE_SEMAPHORE (bellek tahsisi kuyruğu) bekleme sayısı ve süresi — yalnız okunur.</summary>
    private static async Task<(long Count, long WaitMs)> SemaphoreWaits(string connectionString)
    {
        await using var c = new SqlConnection(connectionString);
        return await c.QuerySingleAsync<(long, long)>(
            "SELECT ISNULL(SUM(waiting_tasks_count),0), ISNULL(SUM(wait_time_ms),0) FROM sys.dm_os_wait_stats WHERE wait_type = N'RESOURCE_SEMAPHORE';");
    }

    /// <summary>~50 ms aralıkla bu veritabanındaki sorguların bellek tahsisi: verilen ve istenen toplam (MB), bekleyen tahsis sayısı.</summary>
    private static async Task<(double PeakGrantedMb, double PeakRequestedMb, int PeakWaiting)> SampleGrants(string connectionString, CancellationToken stop)
    {
        double peakGranted = 0, peakRequested = 0;
        var peakWaiting = 0;
        await using var c = new SqlConnection(connectionString);
        await c.OpenAsync();
        while (!stop.IsCancellationRequested)
        {
            var (granted, requested, waiting) = await c.QuerySingleAsync<(long, long, int)>(
                """
                SELECT ISNULL(SUM(granted_memory_kb),0), ISNULL(SUM(requested_memory_kb),0), COUNT(CASE WHEN grant_time IS NULL THEN 1 END)
                FROM sys.dm_exec_query_memory_grants WHERE session_id <> @@SPID;
                """);
            peakGranted = Math.Max(peakGranted, granted / 1024.0);
            peakRequested = Math.Max(peakRequested, requested / 1024.0);
            peakWaiting = Math.Max(peakWaiting, waiting);
            try { await Task.Delay(50, stop); } catch (OperationCanceledException) { break; }
        }
        return (peakGranted, peakRequested, peakWaiting);
    }
}
