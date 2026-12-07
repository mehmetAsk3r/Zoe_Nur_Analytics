using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using ZoeNurAnalytics.DataAccess.Errors;
using ZoeNurAnalytics.DataAccess.Repositories;
using ZoeNurAnalytics.Entity.Dashboard;
using ZoeNurAnalytics.Entity.Orders;
using ZoeNurAnalytics.Tests.Business;

namespace ZoeNurAnalytics.Tests.Api;

/// <summary>
/// F7'nin beş yeni ucu gerçek HTTP ile (veritabanı gerekmez; repository test çifti). Mevcut ucların sözleşmesi
/// değişmedi (ApiHttpTests aynen geçiyor); burada yeni uçların 200/400/503/504, gövde biçimi ve Swagger kaydı.
/// </summary>
public class DashboardF7ApiTests
{
    private const string Range2025 = "startDate=2025-01-01&endDate=2025-12-31";

    public static TheoryData<string> RangeEndpoints => new()
    {
        "/api/dashboard/sales-trend",
        "/api/dashboard/top-cities",
        "/api/dashboard/order-status-distribution",
        "/api/dashboard/top-products",
        "/api/dashboard/top-products-by-units",
    };

    private static Task<TestApiHost> Start(IDashboardRepository repository, string environment = "Production") =>
        TestApiHost.StartAsync(TestApiHost.UnreachableConnectionString, environment, services =>
        {
            services.AddSingleton(repository);
            services.AddSingleton<IOrderRepository>(new FakeOrderRepository());
            services.AddSingleton<ISalesIntelligenceRepository>(new FakeSalesIntelligenceRepository());
        });

    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();

    [Fact]
    public async Task DataCoverage_Returns200_WithIsoDates()
    {
        await using var host = await Start(new FakeDashboardRepository());

        var response = await host.Client.GetAsync("/api/dashboard/data-coverage");
        var json = await Json(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("2023-12-01", json.GetProperty("firstOrderDate").GetString());
        Assert.Equal("2026-11-30", json.GetProperty("lastOrderDate").GetString());
        Assert.Equal(2_000_000, json.GetProperty("totalOrders").GetInt32());
    }

    [Fact]
    public async Task SalesTrend_Returns200_WithWindowAndMonthFlags()
    {
        var repository = new FakeDashboardRepository
        {
            MonthlyRows = [new MonthlySalesDto(2026, 10, 10, 1000.50m, 9), new MonthlySalesDto(2026, 11, 5, 500m, 4)],
        };
        await using var host = await Start(repository);

        var response = await host.Client.GetAsync("/api/dashboard/sales-trend?startDate=2026-11-01&endDate=2026-11-15");
        var json = await Json(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal((new DateOnly(2025, 12, 1), new DateOnly(2026, 11, 15)), repository.LastRange);  // D85 penceresi
        Assert.Equal("2025-12-01", json.GetProperty("windowStart").GetString());
        Assert.Equal("2026-11-01", json.GetProperty("selectedStart").GetString());
        var months = json.GetProperty("months");
        Assert.Equal(2, months.GetArrayLength());
        Assert.False(months[0].GetProperty("isInSelectedRange").GetBoolean());
        Assert.True(months[1].GetProperty("isInSelectedRange").GetBoolean());
        Assert.True(months[1].GetProperty("isPartialMonth").GetBoolean());
        Assert.Equal("1000.50", months[0].GetProperty("revenue").GetRawText());
    }

    [Fact]
    public async Task TopCities_StatusAndProducts_Return200_InCamelCase_StatusAsNumber()
    {
        var repository = new FakeDashboardRepository
        {
            CityRows = [new TopCityDto(34, "İstanbul", 100.10m, 3, 100.00m)],
            StatusRows = [new OrderStatusShareDto(OrderStatus.Delivered, 7, 100.00m)],
            ProductRows = [new TopProductDto(1, "ZN-1", "Ürün", "Kategori", 2, 10.00m, 100.00m)],
            ProductByUnitsRows = [new TopProductByUnitsDto(2, "ZN-2", "Çok Satan Ürün", "Kategori", 9, 20.00m, 100.00m)],
        };
        await using var host = await Start(repository);

        var city = (await Json(await host.Client.GetAsync("/api/dashboard/top-cities?" + Range2025)))[0];
        var status = (await Json(await host.Client.GetAsync("/api/dashboard/order-status-distribution?" + Range2025)))[0];
        var product = (await Json(await host.Client.GetAsync("/api/dashboard/top-products?" + Range2025)))[0];
        var productByUnits = (await Json(await host.Client.GetAsync("/api/dashboard/top-products-by-units?" + Range2025)))[0];

        Assert.Equal("İstanbul", city.GetProperty("cityName").GetString());
        Assert.Equal("100.00", city.GetProperty("revenueSharePct").GetRawText());
        Assert.Equal(3, status.GetProperty("status").GetInt32());
        Assert.Equal("ZN-1", product.GetProperty("sku").GetString());
        Assert.Equal(2, product.GetProperty("unitsSold").GetInt32());
        Assert.Equal("ZN-2", productByUnits.GetProperty("sku").GetString());
        Assert.Equal(9, productByUnits.GetProperty("unitsSold").GetInt32());
    }

    [Theory]
    [MemberData(nameof(RangeEndpoints))]
    public async Task EmptyResult_Is200_WithEmptyArrayOrEmptyMonths(string path)
    {
        await using var host = await Start(new FakeDashboardRepository());

        var response = await host.Client.GetAsync(path + "?startDate=2026-12-01&endDate=2026-12-31");
        var json = await Json(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var array = json.ValueKind == JsonValueKind.Array ? json : json.GetProperty("months");
        Assert.Equal(0, array.GetArrayLength());
    }

    [Theory]
    [MemberData(nameof(RangeEndpoints))]
    public async Task InvalidRange_Returns400_WithoutTouchingTheRepository(string path)
    {
        var repository = new FakeDashboardRepository();
        await using var host = await Start(repository);

        var reversed = await host.Client.GetAsync(path + "?startDate=2025-12-31&endDate=2025-01-01");
        var tooLong = await host.Client.GetAsync(path + "?startDate=2020-01-01&endDate=2025-12-31");
        var missing = await host.Client.GetAsync(path + "?startDate=2025-01-01");
        var malformed = await host.Client.GetAsync(path + "?startDate=2025-13-45&endDate=2025-12-31");

        Assert.All(new[] { reversed, tooLong, missing, malformed }, r =>
        {
            Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
            Assert.Equal("application/problem+json", r.Content.Headers.ContentType?.MediaType);
        });
        Assert.Contains("DateOrder", await reversed.Content.ReadAsStringAsync());
        Assert.Contains("DateRangeTooLong", await tooLong.Content.ReadAsStringAsync());
        Assert.Equal(0, repository.Calls);
    }

    [Theory]
    [MemberData(nameof(RangeEndpoints))]
    public async Task DataSourceErrors_Map_To503And504_WithoutDetails(string path)
    {
        await using var down = await Start(new FakeDashboardRepository { ThrowOnCall = new DataSourceUnavailableException(new Exception("gizli-ayrinti")) });
        await using var slow = await Start(new FakeDashboardRepository { ThrowOnCall = new DataSourceTimeoutException(30, new Exception("gizli-ayrinti")) });

        var r503 = await down.Client.GetAsync(path + "?" + Range2025);
        var r504 = await slow.Client.GetAsync(path + "?" + Range2025);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, r503.StatusCode);
        Assert.Equal(HttpStatusCode.GatewayTimeout, r504.StatusCode);
        Assert.DoesNotContain("gizli-ayrinti", await r503.Content.ReadAsStringAsync());
        Assert.DoesNotContain("gizli-ayrinti", await r504.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task DataCoverage_RealSqlFailure_Returns503()
    {
        await using var host = await TestApiHost.StartAsync(TestApiHost.UnreachableConnectionString);

        var response = await host.Client.GetAsync("/api/dashboard/data-coverage");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.DoesNotContain("Server=", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("POST")]
    [InlineData("DELETE")]
    public async Task NewEndpoints_AreReadOnly(string method)
    {
        await using var host = await Start(new FakeDashboardRepository());

        var response = await host.Client.SendAsync(new HttpRequestMessage(new HttpMethod(method), "/api/dashboard/top-products?" + Range2025));

        Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
    }

    [Fact]
    public async Task Swagger_DocumentsTheNewEndpoints_UnderTheProductName()
    {
        await using var host = await Start(new FakeDashboardRepository(), "Development");

        var body = await (await host.Client.GetAsync("/swagger/v1/swagger.json")).Content.ReadAsStringAsync();
        var doc = JsonDocument.Parse(body).RootElement;

        Assert.Equal("Zonurix Analytics API", doc.GetProperty("info").GetProperty("title").GetString());
         foreach (var path in new[] { "/api/dashboard/data-coverage", "/api/dashboard/sales-trend", "/api/dashboard/top-cities",
                      "/api/dashboard/order-status-distribution", "/api/dashboard/top-products", "/api/dashboard/top-products-by-units" })
        {
            Assert.True(doc.GetProperty("paths").TryGetProperty(path, out _), $"Swagger'da {path} yok");
        }
        foreach (var sp in new[] { "usp_GetDataCoverage", "usp_GetMonthlySalesTrend", "usp_GetTopCities", "usp_GetOrderStatusDistribution", "usp_GetTopProducts", "usp_GetTopProductsByUnits" })
        {
            Assert.Contains(sp, body);
        }
    }
}
