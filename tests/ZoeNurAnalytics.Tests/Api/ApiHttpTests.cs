using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using ZoeNurAnalytics.DataAccess.Errors;
using ZoeNurAnalytics.DataAccess.Repositories;
using ZoeNurAnalytics.Entity.Dashboard;
using ZoeNurAnalytics.Tests.Business;

namespace ZoeNurAnalytics.Tests.Api;

/// <summary>
/// Gerçek HTTP ile API davranışı — VERİTABANI GEREKMEZ. Business servisleri gerçektir; yalnız repository'ler
/// test çiftidir (ya da bilerek ulaşılamayan bir SQL adresi kullanılır). SQL Server servisi durdurulmaz.
/// </summary>
public class ApiHttpTests
{
    private const string Year2025 = "startDate=2025-01-01&endDate=2025-12-31";
    private const string ValidOrders = "/api/orders?" + Year2025 + "&cityId=34&status=3";

    private static Task<TestApiHost> StartWithFakes(
        IDashboardRepository? dashboard = null,
        IOrderRepository? orders = null,
        ISalesIntelligenceRepository? sales = null,
        string environment = "Production") =>
        TestApiHost.StartAsync(TestApiHost.UnreachableConnectionString, environment, services =>
        {
            services.AddSingleton(dashboard ?? new FakeDashboardRepository());
            services.AddSingleton(orders ?? new FakeOrderRepository());
            services.AddSingleton(sales ?? new FakeSalesIntelligenceRepository());
        });

    private static async Task<JsonElement> ReadJson(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();

    private static void AssertProblemJson(HttpResponseMessage response, HttpStatusCode expected)
    {
        Assert.Equal(expected, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    /// <summary>Hata gövdesinde iç ayrıntı olmamalı.</summary>
    private static async Task AssertNoSensitiveDetails(HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync();
        foreach (var leak in new[] { "Server=", "Integrated Security", "Exception", "   at ", "StackTrace", "SqlClient", "usp_", "gizli-ayrinti" })
        {
            Assert.DoesNotContain(leak, body, StringComparison.OrdinalIgnoreCase);
        }
    }

    // ---------- Başarılı çağrılar ----------

    [Fact]
    public async Task Ping_StillReturns200()
    {
        await using var host = await StartWithFakes();

        var response = await host.Client.GetAsync("/api/system/ping");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("ok", (await ReadJson(response)).GetProperty("status").GetString());
    }

    [Fact]
    public async Task Kpis_Returns200_WithCamelCaseBody_AndPassesDatesToRepository()
    {
        var repository = new FakeDashboardRepository { Result = new DashboardKpiDto(10, 1234.50m, 5, 8, 154.31m) };
        await using var host = await StartWithFakes(dashboard: repository);

        var response = await host.Client.GetAsync("/api/dashboard/kpis?" + Year2025);
        var json = await ReadJson(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal((new DateOnly(2025, 1, 1), new DateOnly(2025, 12, 31)), repository.LastRange);
        Assert.Equal(10, json.GetProperty("totalOrders").GetInt32());
        Assert.Equal("1234.50", json.GetProperty("revenue").GetRawText()); // decimal ölçeği korunur
        Assert.Equal("154.31", json.GetProperty("averageBasket").GetRawText());
    }

    [Fact]
    public async Task Orders_Returns200_WithPageInfo_AndPassesAllFilters()
    {
        var repository = new FakeOrderRepository();
        await using var host = await StartWithFakes(orders: repository);

        var response = await host.Client.GetAsync(ValidOrders + "&pageNumber=1000&pageSize=100");
        var json = await ReadJson(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal((new DateOnly(2025, 1, 1), new DateOnly(2025, 12, 31), (byte)34, Entity.Orders.OrderStatus.Delivered, 1000, 100), repository.LastArgs);
        Assert.Equal(1000, json.GetProperty("pageNumber").GetInt32());
        Assert.Equal(100, json.GetProperty("pageSize").GetInt32());
        Assert.Equal(2, json.GetProperty("items").GetArrayLength());
        Assert.Equal(3, json.GetProperty("items")[0].GetProperty("status").GetInt32());
    }

    [Theory]
    [InlineData("/api/sales-intelligence/top-categories?" + Year2025)]
    [InlineData("/api/sales-intelligence/repeat-customer-rate?" + Year2025)]
    public async Task SalesIntelligence_Returns200(string url)
    {
        await using var host = await StartWithFakes();

        var response = await host.Client.GetAsync(url);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    // ---------- Boş sonuç = normal 200 ----------

    [Fact]
    public async Task EmptyResults_Return200_WithEmptyCollections()
    {
        await using var host = await StartWithFakes(
            orders: new FakeOrderRepository { RowsToReturn = 0 },
            sales: new FakeSalesIntelligenceRepository { CategoriesToReturn = 0 });

        var top = await host.Client.GetAsync("/api/sales-intelligence/top-categories?" + Year2025);
        var page = await host.Client.GetAsync(ValidOrders + "&pageNumber=99999");

        Assert.Equal(HttpStatusCode.OK, top.StatusCode);
        Assert.Equal(0, (await ReadJson(top)).GetArrayLength());
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        Assert.Equal(0, (await ReadJson(page)).GetProperty("items").GetArrayLength());
    }

    // ---------- 400: Business doğrulaması (kodlu) ----------

    [Theory]
    [InlineData("/api/dashboard/kpis?endDate=2025-12-31", "startDate", "DateRequired")]
    [InlineData("/api/dashboard/kpis?startDate=2025-01-01", "endDate", "DateRequired")]
    [InlineData("/api/dashboard/kpis?startDate=2025-12-31&endDate=2025-01-01", "endDate", "DateOrder")]
    [InlineData("/api/sales-intelligence/top-categories?startDate=2022-01-01&endDate=2025-12-31", "endDate", "DateRangeTooLong")]
    [InlineData("/api/sales-intelligence/repeat-customer-rate?startDate=2025-12-31&endDate=2025-01-01", "endDate", "DateOrder")]
    [InlineData("/api/orders?" + Year2025 + "&status=3", "cityId", "FilterRequired")]
    [InlineData("/api/orders?" + Year2025 + "&cityId=0&status=3", "cityId", "InvalidCity")]
    [InlineData("/api/orders?" + Year2025 + "&cityId=82&status=3", "cityId", "InvalidCity")]
    [InlineData("/api/orders?" + Year2025 + "&cityId=34", "status", "FilterRequired")]
    [InlineData("/api/orders?" + Year2025 + "&cityId=34&status=9", "status", "InvalidFormat")] // tanımsız enum bağlamada reddedilir
    [InlineData(ValidOrders + "&pageNumber=0", "pageNumber", "InvalidPageNumber")]
    [InlineData(ValidOrders + "&pageNumber=100001", "pageNumber", "InvalidPageNumber")]
    [InlineData(ValidOrders + "&pageSize=10", "pageSize", "InvalidPageSize")]
    [InlineData(ValidOrders + "&pageSize=1000", "pageSize", "InvalidPageSize")]
    public async Task InvalidParameters_Return400ValidationProblem_WithFieldAndCode(string url, string field, string code)
    {
        var dashboard = new FakeDashboardRepository();
        var orders = new FakeOrderRepository();
        var sales = new FakeSalesIntelligenceRepository();
        await using var host = await StartWithFakes(dashboard, orders, sales);

        var response = await host.Client.GetAsync(url);
        var json = await ReadJson(response);

        AssertProblemJson(response, HttpStatusCode.BadRequest);
        Assert.True(json.GetProperty("errors").TryGetProperty(field, out _), $"errors.{field} yok");
        Assert.Contains(json.GetProperty("errorCodes").EnumerateArray(),
            e => e.GetProperty("field").GetString() == field && e.GetProperty("code").GetString() == code);
        Assert.Equal(0, dashboard.Calls + orders.Calls + sales.Calls); // geçersiz istek veritabanı katmanına inmedi
    }

    // ---------- 400: model bağlama (biçim) hataları ----------

    [Theory]
    [InlineData("/api/dashboard/kpis?startDate=2025-13-45&endDate=2025-12-31")]
    [InlineData("/api/dashboard/kpis?startDate=dun&endDate=2025-12-31")]
    [InlineData("/api/orders?" + Year2025 + "&cityId=300&status=3")]
    [InlineData("/api/orders?" + Year2025 + "&cityId=34&status=abc")]
    [InlineData(ValidOrders + "&pageNumber=abc")]
    [InlineData("/api/orders?" + Year2025 + "&cityId=34%27%20OR%201=1--&status=3")] // enjeksiyon denemesi: tip bağlamada reddedilir
    public async Task MalformedParameters_Return400_BeforeReachingServices(string url)
    {
        var orders = new FakeOrderRepository();
        var dashboard = new FakeDashboardRepository();
        await using var host = await StartWithFakes(dashboard, orders);

        var response = await host.Client.GetAsync(url);

        var json = await ReadJson(response);
        AssertProblemJson(response, HttpStatusCode.BadRequest);
        Assert.True(json.TryGetProperty("errors", out _));
        Assert.All(json.GetProperty("errorCodes").EnumerateArray(), e => Assert.Equal("InvalidFormat", e.GetProperty("code").GetString()));
        Assert.Equal(0, orders.Calls + dashboard.Calls);
    }

    // ---------- 503 / 504 / 500 ----------

    [Fact]
    public async Task RealSqlConnectionFailure_Returns503_WithoutDetails()
    {
        // Test çifti YOK: gerçek SqlClient, ulaşılamayan adrese bağlanmaya çalışır.
        await using var host = await TestApiHost.StartAsync(TestApiHost.UnreachableConnectionString);

        var response = await host.Client.GetAsync("/api/dashboard/kpis?" + Year2025);

        AssertProblemJson(response, HttpStatusCode.ServiceUnavailable);
        await AssertNoSensitiveDetails(response);
    }

    [Fact]
    public async Task DataSourceTimeout_Returns504()
    {
        var repository = new FakeDashboardRepository { ThrowOnCall = new DataSourceTimeoutException(30, new Exception("gizli-ayrinti")) };
        await using var host = await StartWithFakes(dashboard: repository);

        var response = await host.Client.GetAsync("/api/dashboard/kpis?" + Year2025);

        AssertProblemJson(response, HttpStatusCode.GatewayTimeout);
        await AssertNoSensitiveDetails(response);
    }

    [Fact]
    public async Task DataSourceUnavailable_Returns503()
    {
        var repository = new FakeOrderRepository { ThrowOnCall = new DataSourceUnavailableException(new Exception("gizli-ayrinti")) };
        await using var host = await StartWithFakes(orders: repository);

        var response = await host.Client.GetAsync(ValidOrders);

        AssertProblemJson(response, HttpStatusCode.ServiceUnavailable);
        await AssertNoSensitiveDetails(response);
    }

    [Fact]
    public async Task StoredProcedureRejection_Returns400_WithMappedCode()
    {
        var repository = new FakeOrderRepository
        {
            ThrowOnCall = new StoredProcedureValidationException(StoredProcedureValidationException.InvalidPageSize, new Exception("gizli-ayrinti"))
        };
        await using var host = await StartWithFakes(orders: repository);

        var response = await host.Client.GetAsync(ValidOrders);
        var json = await ReadJson(response);

        AssertProblemJson(response, HttpStatusCode.BadRequest);
        Assert.Equal("InvalidPageSize", json.GetProperty("errorCodes")[0].GetProperty("code").GetString());
        await AssertNoSensitiveDetails(response);
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Development")] // geliştirmede de stack trace yok
    public async Task UnexpectedError_Returns500_WithoutDetails(string environment)
    {
        var repository = new FakeDashboardRepository { ThrowOnCall = new InvalidDataException("gizli-ayrinti Server=prod") };
        await using var host = await StartWithFakes(dashboard: repository, environment: environment);

        var response = await host.Client.GetAsync("/api/dashboard/kpis?" + Year2025);

        AssertProblemJson(response, HttpStatusCode.InternalServerError);
        await AssertNoSensitiveDetails(response);
    }

    // ---------- İptal ----------

    [Fact]
    public async Task ClientCancellation_IsPropagatedToRepository()
    {
        var repository = new BlockingDashboardRepository();
        await using var host = await StartWithFakes(dashboard: repository);
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(300));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => host.Client.GetAsync("/api/dashboard/kpis?" + Year2025, cts.Token));

        // İstemci vazgeçti → HttpContext.RequestAborted → servis → repository'deki token iptal oldu.
        var observed = await Task.WhenAny(repository.Cancelled.Task, Task.Delay(TimeSpan.FromSeconds(10)));
        Assert.Same(repository.Cancelled.Task, observed);
    }

    // ---------- GET tabanlı API, Swagger, bilinmeyen yol ----------

    [Theory]
    [InlineData("POST", "/api/orders")]
    [InlineData("PUT", "/api/orders")]
    [InlineData("DELETE", "/api/orders")]
    [InlineData("POST", "/api/dashboard/kpis")]
    public async Task WriteMethods_Return405(string method, string url)
    {
        await using var host = await StartWithFakes();

        var response = await host.Client.SendAsync(new HttpRequestMessage(new HttpMethod(method), url));

        Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
    }

    [Fact]
    public async Task UnknownRoute_Returns404ProblemDetails()
    {
        await using var host = await StartWithFakes();

        var response = await host.Client.GetAsync("/api/yok");

        AssertProblemJson(response, HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Swagger_DocumentsAllEndpoints_InDevelopment()
    {
        await using var host = await StartWithFakes(environment: "Development");

        var response = await host.Client.GetAsync("/swagger/v1/swagger.json");
        var body = await response.Content.ReadAsStringAsync();
        var paths = JsonDocument.Parse(body).RootElement.GetProperty("paths");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        foreach (var path in new[] { "/api/system/ping", "/api/dashboard/kpis", "/api/orders",
                     "/api/sales-intelligence/top-categories", "/api/sales-intelligence/repeat-customer-rate" })
        {
            Assert.True(paths.TryGetProperty(path, out _), $"Swagger'da {path} yok");
        }
        Assert.Contains("usp_GetDashboardKpis", body);  // XML açıklamaları yüklendi
        Assert.Contains("2025-01-01", body);            // parametre örnekleri
        foreach (var status in new[] { "\"400\"", "\"503\"", "\"504\"", "\"500\"" })
        {
            Assert.Contains(status, body);
        }
    }

    [Fact]
    public async Task Swagger_IsNotServed_InProduction()
    {
        await using var host = await StartWithFakes(environment: "Production");

        var response = await host.Client.GetAsync("/swagger/v1/swagger.json");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task ForeignHostHeader_Returns400()
    {
        await using var host = await StartWithFakes();
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/system/ping");
        request.Headers.Host = "evil.example";

        var response = await host.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}

/// <summary>İptal edilene kadar bekleyen repository: iptalin gerçekten aşağıya indiğini gösterir.</summary>
internal sealed class BlockingDashboardRepository : IDashboardRepository
{
    public TaskCompletionSource Cancelled { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public async Task<DashboardKpiDto> GetKpisAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            Cancelled.TrySetResult();
            throw;
        }

        throw new InvalidOperationException("Ulaşılmamalı.");
    }

    // F7 uçları bu testte kullanılmaz; çağrılırsa test yanlış kurulmuştur.
    public Task<DataCoverageDto> GetDataCoverageAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
    public Task<IReadOnlyList<MonthlySalesDto>> GetMonthlySalesAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken) => throw new NotSupportedException();
    public Task<IReadOnlyList<TopCityDto>> GetTopCitiesAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken) => throw new NotSupportedException();
    public Task<IReadOnlyList<OrderStatusShareDto>> GetOrderStatusDistributionAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken) => throw new NotSupportedException();
    public Task<IReadOnlyList<TopProductDto>> GetTopProductsAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken) => throw new NotSupportedException();
    public Task<IReadOnlyList<TopProductByUnitsDto>> GetTopProductsByUnitsAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken) => throw new NotSupportedException();
}
