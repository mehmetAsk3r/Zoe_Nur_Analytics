using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using ZoeNurAnalytics.DataAccess.Errors;
using ZoeNurAnalytics.DataAccess.Repositories;
using ZoeNurAnalytics.Entity.SalesIntelligence;
using ZoeNurAnalytics.Tests.Business;

namespace ZoeNurAnalytics.Tests.Api;

/// <summary>
/// F9-A'nın üç yeni ucu gerçek HTTP ile (veritabanı gerekmez; repository test çiftleri): 200 gövde biçimi, 400/503/504,
/// yalnız GET ve Swagger kaydı. Mevcut uçların sözleşmesi değişmedi (ApiHttpTests aynen geçer).
/// </summary>
public class SalesIntelligenceF9ApiTests
{
    private const string Range2025 = "startDate=2025-01-01&endDate=2025-12-31";
    private const string Compare2024 = "&compareStartDate=2024-01-01&compareEndDate=2024-12-31";

    public static TheoryData<string> RangeEndpoints => new()
    {
        "/api/sales-intelligence/top-customers",
        "/api/sales-intelligence/category-trend",
    };

    private static Task<TestApiHost> Start(
        FakeSalesIntelligenceRepository? repository = null, FakeDashboardRepository? dashboard = null, string environment = "Production") =>
        TestApiHost.StartAsync(TestApiHost.UnreachableConnectionString, environment, services =>
        {
            services.AddSingleton<ISalesIntelligenceRepository>(repository ?? new FakeSalesIntelligenceRepository());
            services.AddSingleton<IDashboardRepository>(dashboard ?? new FakeDashboardRepository());
            services.AddSingleton<IOrderRepository>(new FakeOrderRepository());
        });

    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();

    [Fact]
    public async Task TopCustomers_Returns200_InCamelCase_WithIsoDate_AndSegmentAsNumber()
    {
        var repository = new FakeSalesIntelligenceRepository { CustomersToReturn = 2 };
        await using var host = await Start(repository);

        var response = await host.Client.GetAsync("/api/sales-intelligence/top-customers?" + Range2025);
        var json = await Json(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal((new DateOnly(2025, 1, 1), new DateOnly(2025, 12, 31)), repository.LastRange);
        Assert.Equal(2, json.GetArrayLength());
        var first = json[0];
        Assert.Equal("CUST-000001", first.GetProperty("customerNo").GetString());
        Assert.Equal(2, first.GetProperty("segment").GetInt32());
        Assert.Equal("2000", first.GetProperty("revenue").GetRawText());
        Assert.Equal("2025-12-01", first.GetProperty("lastOrderDate").GetString());
        Assert.False(first.TryGetProperty("email", out _));                  // e-posta bu raporda yok (D117)
    }

    [Fact]
    public async Task CategoryTrend_Returns200_WithMonthAxisAndAlignedSeries()
    {
        var repository = new FakeSalesIntelligenceRepository
        {
            CategoryMonthRows =
            [
                new CategoryMonthlySalesDto(2025, 1, 3, "Telefon", 100.50m, 4, 1, 220.50m, 60.00m),
                new CategoryMonthlySalesDto(2025, 2, 3, "Telefon", 120m, 5, 1, 220.50m, 60.00m),
                new CategoryMonthlySalesDto(2025, 2, 2, "Bilgisayar", 80m, 2, 2, 80m, 21.77m),
            ],
        };
        await using var host = await Start(repository);

        var json = await Json(await host.Client.GetAsync("/api/sales-intelligence/category-trend?startDate=2025-01-01&endDate=2025-02-28"));

        Assert.Equal("2025-01-01", json.GetProperty("startDate").GetString());
        Assert.Equal(2, json.GetProperty("months").GetArrayLength());
        var series = json.GetProperty("series");
        Assert.Equal(2, series.GetArrayLength());
        Assert.Equal("[100.50,120]", series[0].GetProperty("revenue").GetRawText());
        Assert.Equal("[0,80]", series[1].GetProperty("revenue").GetRawText());   // Ocak'ta satış yok → gerçek 0
        Assert.Equal(2, series[1].GetProperty("rank").GetInt32());
    }

    [Fact]
    public async Task PeriodComparison_Returns200_WithBothPeriodsAndChange()
    {
        await using var host = await Start();

        var response = await host.Client.GetAsync("/api/sales-intelligence/period-comparison?" + Range2025 + Compare2024);
        var json = await Json(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("2025-01-01", json.GetProperty("current").GetProperty("startDate").GetString());
        Assert.Equal("2024-12-31", json.GetProperty("comparison").GetProperty("endDate").GetString());
        Assert.Equal(366, json.GetProperty("comparison").GetProperty("days").GetInt32());
        Assert.Equal(0, json.GetProperty("changeStatus").GetInt32());
        Assert.False(json.GetProperty("sameLength").GetBoolean());
        Assert.Equal(0m, json.GetProperty("change").GetProperty("revenuePct").GetDecimal());          // sahte: iki dönem aynı KPI
        Assert.Equal(10m, json.GetProperty("current").GetProperty("revenuePerCustomer").GetDecimal()); // 1000 / 100
    }

    [Theory]
    [MemberData(nameof(RangeEndpoints))]
    public async Task EmptyResult_Is200_WithEmptyArrayOrEmptySeries(string path)
    {
        await using var host = await Start(new FakeSalesIntelligenceRepository { CustomersToReturn = 0 });

        var json = await Json(await host.Client.GetAsync(path + "?startDate=2026-12-01&endDate=2026-12-31"));

        var array = json.ValueKind == JsonValueKind.Array ? json : json.GetProperty("series");
        Assert.Equal(0, array.GetArrayLength());
    }

    [Theory]
    [MemberData(nameof(RangeEndpoints))]
    public async Task InvalidRange_Returns400_WithoutTouchingTheRepository(string path)
    {
        var repository = new FakeSalesIntelligenceRepository();
        await using var host = await Start(repository);

        var reversed = await host.Client.GetAsync(path + "?startDate=2025-12-31&endDate=2025-01-01");
        var tooLong = await host.Client.GetAsync(path + "?startDate=2020-01-01&endDate=2025-12-31");
        var malformed = await host.Client.GetAsync(path + "?startDate=2025-13-45&endDate=2025-12-31");

        Assert.All(new[] { reversed, tooLong, malformed }, r =>
        {
            Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
            Assert.Equal("application/problem+json", r.Content.Headers.ContentType?.MediaType);
        });
        Assert.Contains("DateOrder", await reversed.Content.ReadAsStringAsync());
        Assert.Contains("DateRangeTooLong", await tooLong.Content.ReadAsStringAsync());
        Assert.Equal(0, repository.Calls);
    }

    [Fact]
    public async Task PeriodComparison_InvalidComparisonPeriod_Returns400_NamingTheCompareFields()
    {
        var repository = new FakeSalesIntelligenceRepository();
        var dashboard = new FakeDashboardRepository();
        await using var host = await Start(repository, dashboard);

        var missing = await host.Client.GetAsync("/api/sales-intelligence/period-comparison?" + Range2025);
        var reversed = await host.Client.GetAsync("/api/sales-intelligence/period-comparison?" + Range2025 + "&compareStartDate=2024-12-31&compareEndDate=2024-01-01");
        var malformed = await host.Client.GetAsync("/api/sales-intelligence/period-comparison?" + Range2025 + "&compareStartDate=x&compareEndDate=2024-01-01");

        Assert.All(new[] { missing, reversed, malformed }, r => Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode));
        var missingBody = await missing.Content.ReadAsStringAsync();
        Assert.Contains("compareStartDate", missingBody);
        Assert.Contains("compareEndDate", missingBody);
        Assert.Contains("DateOrder", await reversed.Content.ReadAsStringAsync());
        Assert.Equal(0, repository.Calls);
        Assert.Equal(0, dashboard.Calls);
    }

    [Fact]
    public async Task DataSourceErrors_Map_To503And504_WithoutDetails()
    {
        await using var down = await Start(new FakeSalesIntelligenceRepository { ThrowOnCall = new DataSourceUnavailableException(new Exception("gizli-ayrinti")) });
        await using var slow = await Start(new FakeSalesIntelligenceRepository { ThrowOnCall = new DataSourceTimeoutException(30, new Exception("gizli-ayrinti")) });
        await using var compareDown = await Start(dashboard: new FakeDashboardRepository { ThrowOnCall = new DataSourceUnavailableException(new Exception("gizli-ayrinti")) });

        var responses = new[]
        {
            (HttpStatusCode.ServiceUnavailable, await down.Client.GetAsync("/api/sales-intelligence/top-customers?" + Range2025)),
            (HttpStatusCode.ServiceUnavailable, await down.Client.GetAsync("/api/sales-intelligence/category-trend?" + Range2025)),
            (HttpStatusCode.GatewayTimeout, await slow.Client.GetAsync("/api/sales-intelligence/top-customers?" + Range2025)),
            (HttpStatusCode.ServiceUnavailable, await compareDown.Client.GetAsync("/api/sales-intelligence/period-comparison?" + Range2025 + Compare2024)),
        };

        foreach (var (expected, response) in responses)
        {
            Assert.Equal(expected, response.StatusCode);
            Assert.DoesNotContain("gizli-ayrinti", await response.Content.ReadAsStringAsync());
        }
    }

    [Theory]
    [InlineData("POST", "/api/sales-intelligence/top-customers")]
    [InlineData("DELETE", "/api/sales-intelligence/category-trend")]
    [InlineData("PUT", "/api/sales-intelligence/period-comparison")]
    public async Task NewEndpoints_AreReadOnly(string method, string path)
    {
        await using var host = await Start();

        var response = await host.Client.SendAsync(new HttpRequestMessage(new HttpMethod(method), path + "?" + Range2025));

        Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
    }

    [Fact]
    public async Task Swagger_DocumentsTheNewEndpoints_AndTheirSources()
    {
        await using var host = await Start(environment: "Development");

        var body = await (await host.Client.GetAsync("/swagger/v1/swagger.json")).Content.ReadAsStringAsync();
        var paths = JsonDocument.Parse(body).RootElement.GetProperty("paths");

        foreach (var path in new[] { "/api/sales-intelligence/top-customers", "/api/sales-intelligence/category-trend", "/api/sales-intelligence/period-comparison" })
        {
            Assert.True(paths.TryGetProperty(path, out _), $"Swagger'da {path} yok");
        }
        Assert.Contains("usp_GetTopCustomers", body);
        Assert.Contains("usp_GetCategoryMonthlySales", body);
        Assert.Contains("compareStartDate", body);
    }
}
