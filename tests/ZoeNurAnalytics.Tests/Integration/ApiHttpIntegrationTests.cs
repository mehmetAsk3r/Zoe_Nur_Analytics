using System.Data;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;
using ZoeNurAnalytics.Business.Services;
using ZoeNurAnalytics.DataAccess.Connection;
using ZoeNurAnalytics.DataAccess.Errors;
using ZoeNurAnalytics.DataAccess.Options;
using ZoeNurAnalytics.DataAccess.Repositories;
using ZoeNurAnalytics.Entity.Common;
using ZoeNurAnalytics.Entity.Dashboard;
using ZoeNurAnalytics.Entity.Orders;
using ZoeNurAnalytics.Entity.SalesIntelligence;
using ZoeNurAnalytics.Tests.Api;

namespace ZoeNurAnalytics.Tests.Integration;

/// <summary>Gerçek veritabanına bağlı API sunucusu (Production ortamı, Swagger kapalı). Bütün sınıf için bir kez başlar.</summary>
public sealed class RealApiServerFixture : IAsyncLifetime
{
    private TestApiHost? _host;

    internal TestApiHost Host => _host ?? throw new InvalidOperationException("Sunucu başlatılmadı.");

    public async Task InitializeAsync()
    {
        var (_, connectionString) = await DatabaseFixture.ResolveAsync(); // yalnız ZoeNurAnalyticsDb; yoksa HATA
        _host = await TestApiHost.StartAsync(connectionString, "Production");
    }

    public async Task DisposeAsync()
    {
        if (_host is not null)
        {
            await _host.DisposeAsync();
        }
    }

    /// <summary>API'nin kullandığı JSON ayarları (camelCase, sayı olarak enum).</summary>
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static string KpisUrl => $"/api/dashboard/kpis?{Range}";
    public static string OrdersUrl(int page) =>
        $"/api/orders?{Range}&cityId={ReferenceResults.CityId}&status={(byte)ReferenceResults.Status}&pageNumber={page}&pageSize={ReferenceResults.PageSize}";
    public static string TopCategoriesUrl => $"/api/sales-intelligence/top-categories?{Range}";
    public static string RepeatRateUrl => $"/api/sales-intelligence/repeat-customer-rate?{Range}";
    private static string Range => $"startDate={ReferenceResults.StartDate:yyyy-MM-dd}&endDate={ReferenceResults.EndDate:yyyy-MM-dd}";
}

/// <summary>
/// Dört uç, gerçek HTTP + gerçek veritabanı. Sonuçlar F3 referanslarıyla (değer / SHA-256) ve doğrudan servis
/// çağrısıyla (F5 yolu) aynı olmalı. Yalnız OKUMA. Çalıştırma: dotnet test --filter "Category=Integration"
/// </summary>
[Collection(DatabaseCollection.Name)]
[Trait("Category", "Integration")]
public class ApiHttpIntegrationTests : IClassFixture<RealApiServerFixture>
{
    private readonly HttpClient _client;
    private readonly DatabaseFixture _database;

    public ApiHttpIntegrationTests(RealApiServerFixture server, DatabaseFixture database)
    {
        _client = server.Host.Client;
        _database = database;
    }

    private async Task<T> GetOk<T>(string url)
    {
        var response = await _client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        return (await response.Content.ReadFromJsonAsync<T>(RealApiServerFixture.Json))!;
    }

    [Fact]
    public async Task Kpis_OverHttp_MatchF3Reference()
    {
        var kpis = await GetOk<DashboardKpiDto>(RealApiServerFixture.KpisUrl);

        Assert.Equal(ReferenceResults.Kpis, ReferenceResults.Format(kpis));
    }

    [Theory]
    [InlineData(1, ReferenceResults.OrdersPage1Sha256)]
    [InlineData(1000, ReferenceResults.OrdersPage1000Sha256)]
    public async Task Orders_OverHttp_MatchF3Hash(int page, string expectedHash)
    {
        var result = await GetOk<PagedResult<OrderListItemDto>>(RealApiServerFixture.OrdersUrl(page));

        Assert.Equal(page, result.PageNumber);
        Assert.Equal(ReferenceResults.PageSize, result.Items.Count);
        // Özet, JSON'dan geri okunan değerlerle hesaplanır: tutarların ondalık ölçeği ve tarih biçimi taşınırken bozulmadıysa eşleşir.
        Assert.Equal(expectedHash, ReferenceResults.Hash(result.Items));
    }

    [Fact]
    public async Task TopCategories_OverHttp_MatchF3Hash()
    {
        var categories = await GetOk<List<TopCategoryDto>>(RealApiServerFixture.TopCategoriesUrl);

        Assert.Equal(10, categories.Count);
        Assert.Equal(ReferenceResults.TopCategoriesSha256, ReferenceResults.Hash(categories));
    }

    [Fact]
    public async Task RepeatCustomerRate_OverHttp_MatchesF3Reference()
    {
        var rate = await GetOk<RepeatCustomerRateDto>(RealApiServerFixture.RepeatRateUrl);

        Assert.Equal(ReferenceResults.RepeatCustomerRate, ReferenceResults.Format(rate));
    }

    [Fact]
    public async Task HttpResults_EqualDirectServiceResults()
    {
        await using var scope = _database.Services.CreateAsyncScope();
        var orders = scope.ServiceProvider.GetRequiredService<IOrderService>();
        var direct = await orders.SearchAsync(new OrderSearchRequest
        {
            StartDate = ReferenceResults.StartDate, EndDate = ReferenceResults.EndDate,
            CityId = ReferenceResults.CityId, Status = ReferenceResults.Status, PageNumber = 1, PageSize = ReferenceResults.PageSize,
        }, CancellationToken.None);

        var overHttp = await GetOk<PagedResult<OrderListItemDto>>(RealApiServerFixture.OrdersUrl(1));

        Assert.Equal(direct.Items, overHttp.Items); // record eşitliği: her alan, sırayla
    }

    [Fact]
    public async Task EmptyRange_OverHttp_Returns200_WithZerosAndNulls()
    {
        var kpis = await GetOk<DashboardKpiDto>("/api/dashboard/kpis?startDate=2021-01-01&endDate=2021-12-31");
        var top = await GetOk<List<TopCategoryDto>>("/api/sales-intelligence/top-categories?startDate=2021-01-01&endDate=2021-12-31");

        Assert.Equal(new DashboardKpiDto(0, 0m, 0, 0, null), kpis);
        Assert.Empty(top);
    }

    [Fact]
    public async Task InvalidRequest_OverHttp_Returns400_AndNeverReachesDatabase()
    {
        var response = await _client.GetAsync("/api/orders?startDate=2025-01-01&endDate=2025-12-31&cityId=34&status=3&pageSize=999");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }
}

/// <summary>Gerçek SqlClient komut zaman aşımının sınıflandırılması (504'ün kaynağı). Yalnız okuma: WAITFOR.</summary>
[Collection(DatabaseCollection.Name)]
[Trait("Category", "Integration")]
public class DataAccessTimeoutIntegrationTests
{
    private readonly DatabaseFixture _database;

    public DataAccessTimeoutIntegrationTests(DatabaseFixture database) => _database = database;

    [Fact]
    public async Task CommandTimeout_IsClassifiedAs_DataSourceTimeout()
    {
        // 1 sn zaman aşımlı çalıştırıcı; sistem prosedürü sp_executesql ile 3 sn bekleyen, veri okumayan bir ifade.
        var runner = new StoredProcedureRunner(
            _database.Services.GetRequiredService<ISqlConnectionFactory>(),
            Microsoft.Extensions.Options.Options.Create(new DataAccessOptions { CommandTimeoutSeconds = 1 }));
        var parameters = new DynamicParameters();
        parameters.Add("@stmt", "WAITFOR DELAY '00:00:03';", DbType.String, ParameterDirection.Input);

        var ex = await Assert.ThrowsAsync<DataSourceTimeoutException>(
            () => runner.QueryAsync<int>("sys.sp_executesql", parameters, CancellationToken.None));

        Assert.Equal(1, ex.CommandTimeoutSeconds);
    }

    [Fact]
    public async Task UnreachableServer_IsClassifiedAs_DataSourceUnavailable()
    {
        var runner = new StoredProcedureRunner(
            new SqlConnectionFactory(TestApiHost.UnreachableConnectionString),
            Microsoft.Extensions.Options.Options.Create(new DataAccessOptions()));

        await Assert.ThrowsAsync<DataSourceUnavailableException>(
            () => runner.QueryAsync<int>("dbo.usp_GetDashboardKpis", new DynamicParameters(), CancellationToken.None));
    }
}
