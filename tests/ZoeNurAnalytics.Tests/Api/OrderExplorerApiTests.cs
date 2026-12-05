using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using ZoeNurAnalytics.DataAccess.Errors;
using ZoeNurAnalytics.DataAccess.Repositories;
using ZoeNurAnalytics.Entity.Orders;
using ZoeNurAnalytics.Tests.Business;

namespace ZoeNurAnalytics.Tests.Api;

/// <summary>
/// F8 uçları gerçek HTTP ile (veritabanı gerekmez; repository test çifti): explore · detay · CSV · hız sınırı (S10).
/// Mevcut <c>GET /api/orders</c> sözleşmesi değişmedi (ApiHttpTests aynen geçiyor).
/// </summary>
public class OrderExplorerApiTests
{
    private const string Range = "startDate=2025-01-01&endDate=2025-12-31";

    private static Task<TestApiHost> Start(FakeOrderRepository orders) =>
        TestApiHost.StartAsync(TestApiHost.UnreachableConnectionString, "Production", services =>
        {
            services.AddSingleton<IOrderRepository>(orders);
            services.AddSingleton<IDashboardRepository>(new FakeDashboardRepository());
            services.AddSingleton<ISalesIntelligenceRepository>(new FakeSalesIntelligenceRepository());
        });

    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();

    [Fact]
    public async Task Explore_Returns200_WithItemsTotalsAndSummary()
    {
        var orders = new FakeOrderRepository { Totals = new(130, 26_000.00m, 90, 6, 4) };
        await using var host = await Start(orders);

        var response = await host.Client.GetAsync($"/api/orders/explore?{Range}&cityId=34&status=3&search=ZN-2025&minAmount=100.5&maxAmount=999&sortBy=amount&sortDir=asc&pageNumber=2&pageSize=25");
        var json = await Json(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(3, json.GetProperty("items").GetArrayLength());
        Assert.Equal(130, json.GetProperty("totalCount").GetInt32());
        Assert.Equal(6, json.GetProperty("totalPages").GetInt32());
        Assert.Equal(90.0m, json.GetProperty("summary").GetProperty("completionRate").GetDecimal());
        Assert.Equal(200.00m, json.GetProperty("summary").GetProperty("averageAmount").GetDecimal());

        var c = orders.LastCriteria!;
        Assert.Equal((byte)34, c.CityId);
        Assert.Equal(OrderStatus.Delivered, c.Status);
        Assert.Equal("ZN-2025", c.OrderNoPrefix);
        Assert.Equal(100.5m, c.MinAmount);
        Assert.Equal(OrderSortField.Amount, c.SortBy);
        Assert.Equal(SortDirection.Asc, c.SortDir);
        Assert.Equal((2, 25), orders.LastPage);

        var item = json.GetProperty("items")[0];
        Assert.Equal(3, item.GetProperty("status").GetInt32()); // enum sayı olarak (mevcut sözleşme)
        Assert.Equal("CUST-000001", item.GetProperty("customerNo").GetString());
    }

    [Theory]
    [InlineData("&sortBy=price")]           // beyaz liste dışı
    [InlineData("&sortDir=up")]
    [InlineData("&search=a")]
    [InlineData("&minAmount=-1")]
    [InlineData("&minAmount=10&maxAmount=5")]
    [InlineData("&cityId=99")]
    [InlineData("&pageSize=33")]
    [InlineData("&search=ZN-%27%3B--")]
    public async Task Explore_Returns400_ForInvalidParameters_WithoutDatabaseCall(string extra)
    {
        var orders = new FakeOrderRepository();
        await using var host = await Start(orders);

        var response = await host.Client.GetAsync($"/api/orders/explore?{Range}{extra}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(0, orders.ExploreCalls);
    }

    [Fact]
    public async Task Explore_Returns503And504_WithoutLeakingDetails()
    {
        await using (var host = await Start(new FakeOrderRepository { ThrowOnExplore = new DataSourceUnavailableException(new Exception("Server=secret")) }))
        {
            var response = await host.Client.GetAsync($"/api/orders/explore?{Range}");
            Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
            Assert.DoesNotContain("secret", await response.Content.ReadAsStringAsync());
        }
        await using (var host = await Start(new FakeOrderRepository { ThrowOnTotals = new DataSourceTimeoutException(30, new Exception("x")) }))
        {
            var response = await host.Client.GetAsync($"/api/orders/explore?{Range}");
            Assert.Equal(HttpStatusCode.GatewayTimeout, response.StatusCode);
        }
    }

    [Fact]
    public async Task Detail_Returns200_404_And400()
    {
        var detail = new OrderDetailDto(7, "ZN-2025-0000007", new DateTime(2025, 6, 1), OrderStatus.Delivered, new DateTime(2025, 6, 2), new DateTime(2025, 6, 4),
            100m, 10m, 0m, 90m, "Adres 1", 34, "İstanbul", "Marmara", 1, "CUST-000001", "Ali Veli", "a@example.com", CustomerSegment.Individual,
            new OrderPaymentDto(PaymentMethod.CreditCard, PaymentStatus.Captured, 90m, new DateTime(2025, 6, 1), null),
            [new OrderLineDto(1, 5, "SKU-1", "Ürün", "Kategori", 2, 50m, 100m)]);

        await using (var host = await Start(new FakeOrderRepository { Detail = detail }))
        {
            var ok = await host.Client.GetAsync("/api/orders/7");
            Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
            var json = await Json(ok);
            Assert.Equal("ZN-2025-0000007", json.GetProperty("orderNo").GetString());
            Assert.Equal(1, json.GetProperty("lines").GetArrayLength());
            Assert.Equal(90m, json.GetProperty("payment").GetProperty("amount").GetDecimal());

            Assert.Equal(HttpStatusCode.BadRequest, (await host.Client.GetAsync("/api/orders/0")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await host.Client.GetAsync("/api/orders/abc")).StatusCode); // rota kısıtı: int
        }
        await using (var host = await Start(new FakeOrderRepository { Detail = null }))
        {
            var missing = await host.Client.GetAsync("/api/orders/123456789");
            Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
            Assert.Equal("application/problem+json", missing.Content.Headers.ContentType?.MediaType);
        }
    }

    [Fact]
    public async Task Export_StreamsCsv_WithHeadersBomAndRows()
    {
        var orders = new FakeOrderRepository { ExportRows = 3 };
        await using var host = await Start(orders);

        var response = await host.Client.GetAsync($"/api/orders/export?{Range}&status=3&sortBy=amount");
        var bytes = await response.Content.ReadAsByteArrayAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/csv", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("attachment", response.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Equal("zonurix-siparisler_20250101-20251231.csv", response.Content.Headers.ContentDisposition?.FileName?.Trim('"'));
        Assert.Equal("10000", response.Headers.GetValues("X-Export-Row-Limit").Single());
        Assert.Contains("no-store", response.Headers.CacheControl?.ToString());
        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, bytes[..3]);
        var lines = Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3).Split("\r\n");
        Assert.Equal(5, lines.Length); // başlık + 3 + son boş
        Assert.Equal(10_000, orders.ExportMaxRows);
        Assert.Equal(OrderSortField.Amount, orders.LastCriteria!.SortBy);
    }

    [Fact]
    public async Task Export_Returns400Or503_BeforeStreaming()
    {
        await using (var host = await Start(new FakeOrderRepository()))
        {
            var bad = await host.Client.GetAsync($"/api/orders/export?{Range}&search=x");
            Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
            Assert.Equal("application/problem+json", bad.Content.Headers.ContentType?.MediaType);
        }
        await using (var host = await Start(new FakeOrderRepository { ThrowOnExportStart = new DataSourceUnavailableException(new Exception("x")) }))
        {
            var down = await host.Client.GetAsync($"/api/orders/export?{Range}");
            Assert.Equal(HttpStatusCode.ServiceUnavailable, down.StatusCode);
            Assert.Null(down.Content.Headers.ContentDisposition); // yarım dosya başlamadı
        }
    }

    [Fact]
    public async Task Export_IsRateLimited_With429RetryAfterAndProblemDetails()
    {
        await using var host = await Start(new FakeOrderRepository { ExportRows = 1 });

        var codes = new List<HttpStatusCode>();
        HttpResponseMessage? limited = null;
        for (var i = 0; i < 11; i++)
        {
            var response = await host.Client.GetAsync($"/api/orders/export?{Range}");
            codes.Add(response.StatusCode);
            if (response.StatusCode == HttpStatusCode.TooManyRequests) { limited = response; }
        }

        Assert.Equal(10, codes.Count(c => c == HttpStatusCode.OK));
        Assert.NotNull(limited);
        Assert.True(limited!.Headers.RetryAfter?.Delta?.TotalSeconds > 0);
        Assert.Equal("application/problem+json", limited.Content.Headers.ContentType?.MediaType);

        // Sınır yalnız CSV ucunda: liste ve detay etkilenmez.
        Assert.Equal(HttpStatusCode.OK, (await host.Client.GetAsync($"/api/orders/explore?{Range}")).StatusCode);
    }

    [Fact]
    public async Task ExistingSearchEndpoint_ContractUnchanged()
    {
        await using var host = await Start(new FakeOrderRepository());
        var response = await host.Client.GetAsync($"/api/orders?{Range}&cityId=34&status=3");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await Json(response);
        Assert.True(json.TryGetProperty("items", out _));
        Assert.False(json.TryGetProperty("summary", out _));
    }
}
