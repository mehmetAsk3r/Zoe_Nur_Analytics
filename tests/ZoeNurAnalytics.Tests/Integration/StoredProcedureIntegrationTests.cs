using System.Reflection;
using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using ZoeNurAnalytics.Business.Services;
using ZoeNurAnalytics.DataAccess.Errors;
using ZoeNurAnalytics.DataAccess.Repositories;
using ZoeNurAnalytics.Entity.Common;
using ZoeNurAnalytics.Entity.Dashboard;
using ZoeNurAnalytics.Entity.Orders;
using ZoeNurAnalytics.Entity.SalesIntelligence;

namespace ZoeNurAnalytics.Tests.Integration;

/// <summary>
/// Dört stored procedure'ün Dapper + servis katmanı üzerinden gerçek veritabanında çalışması
/// ve sonuçların F3/F4 referanslarıyla birebir aynı olması. Yalnız OKUMA.
/// Çalıştırma: dotnet test --filter "Category=Integration"
/// </summary>
[Collection(DatabaseCollection.Name)]
[Trait("Category", "Integration")]
public class StoredProcedureIntegrationTests
{
    private readonly DatabaseFixture _fixture;

    public StoredProcedureIntegrationTests(DatabaseFixture fixture) => _fixture = fixture;

    private static readonly DateRangeRequest Year2025 = new() { StartDate = ReferenceResults.StartDate, EndDate = ReferenceResults.EndDate };

    private async Task<T> InScope<TService, T>(Func<TService, Task<T>> call) where TService : notnull
    {
        await using var scope = _fixture.Services.CreateAsyncScope();
        return await call(scope.ServiceProvider.GetRequiredService<TService>());
    }

    private static OrderSearchRequest OrderReferenceRequest(int pageNumber) => new()
    {
        StartDate = ReferenceResults.StartDate,
        EndDate = ReferenceResults.EndDate,
        CityId = ReferenceResults.CityId,
        Status = ReferenceResults.Status,
        PageNumber = pageNumber,
        PageSize = ReferenceResults.PageSize,
    };

    // ---------- F3/F4 referans sonuçları ----------

    [Fact]
    public async Task DashboardKpis_MatchF3Reference()
    {
        var kpis = await InScope<IDashboardService, DashboardKpiDto>(s => s.GetKpisAsync(Year2025, CancellationToken.None));

        Assert.Equal(ReferenceResults.Kpis, ReferenceResults.Format(kpis));
    }

    [Theory]
    [InlineData(1, ReferenceResults.OrdersPage1Sha256)]
    [InlineData(1000, ReferenceResults.OrdersPage1000Sha256)]
    public async Task SearchOrders_PageMatchesF3Hash(int pageNumber, string expectedHash)
    {
        var page = await InScope<IOrderService, PagedResult<OrderListItemDto>>(
            s => s.SearchAsync(OrderReferenceRequest(pageNumber), CancellationToken.None));

        Assert.Equal(pageNumber, page.PageNumber);
        Assert.Equal(ReferenceResults.PageSize, page.Items.Count);
        Assert.All(page.Items, o => Assert.Equal(ReferenceResults.Status, o.Status));
        // Sıra SQL'den gelir (OrderDate DESC, OrderId DESC); C#'ta yeniden sıralanmaz, yalnız doğrulanır.
        Assert.Equal(
            page.Items.OrderByDescending(o => o.OrderDate).ThenByDescending(o => o.OrderId).Select(o => o.OrderId),
            page.Items.Select(o => o.OrderId));
        Assert.Equal(expectedHash, ReferenceResults.Hash(page.Items));
    }

    [Fact]
    public async Task TopCategories_MatchF3Hash()
    {
        var categories = await InScope<ISalesIntelligenceService, IReadOnlyList<TopCategoryDto>>(
            s => s.GetTopCategoriesAsync(Year2025, CancellationToken.None));

        Assert.Equal(10, categories.Count);
        Assert.Equal(ReferenceResults.TopCategoriesSha256, ReferenceResults.Hash(categories));
    }

    [Fact]
    public async Task RepeatCustomerRate_MatchesF3Reference()
    {
        var rate = await InScope<ISalesIntelligenceService, RepeatCustomerRateDto>(
            s => s.GetRepeatCustomerRateAsync(Year2025, CancellationToken.None));

        Assert.Equal(ReferenceResults.RepeatCustomerRate, ReferenceResults.Format(rate));
    }

    // ---------- Boş aralık: NULL toplamların eşlenmesi ----------

    [Fact]
    public async Task EmptyRange_ReturnsZeros_AndUndefinedAveragesAsNull()
    {
        // Veri 2023-12-01'de başlar; 2021'de sipariş yok.
        var empty = new DateRangeRequest { StartDate = new(2021, 1, 1), EndDate = new(2021, 12, 31) };

        var kpis = await InScope<IDashboardService, DashboardKpiDto>(s => s.GetKpisAsync(empty, CancellationToken.None));
        var rate = await InScope<ISalesIntelligenceService, RepeatCustomerRateDto>(s => s.GetRepeatCustomerRateAsync(empty, CancellationToken.None));
        var top = await InScope<ISalesIntelligenceService, IReadOnlyList<TopCategoryDto>>(s => s.GetTopCategoriesAsync(empty, CancellationToken.None));
        var page = await InScope<IOrderService, PagedResult<OrderListItemDto>>(s => s.SearchAsync(new OrderSearchRequest
        {
            StartDate = empty.StartDate, EndDate = empty.EndDate, CityId = 34, Status = OrderStatus.Delivered,
        }, CancellationToken.None));

        Assert.Equal(new DashboardKpiDto(0, 0m, 0, 0, null), kpis);
        Assert.Equal(new RepeatCustomerRateDto(0, 0, null), rate);
        Assert.Empty(top);
        Assert.Empty(page.Items);
    }

    // ---------- DTO ↔ SP sonuç kolonları sözleşmesi ----------

    public static TheoryData<string, Type> Contracts => new()
    {
        { "usp_GetDashboardKpis", typeof(DashboardKpiDto) },
        { "usp_SearchOrders", typeof(OrderListItemDto) },
        { "usp_GetTopCategories", typeof(TopCategoryDto) },
        { "usp_GetRepeatCustomerRate", typeof(RepeatCustomerRateDto) },
    };

    private static readonly Dictionary<string, Type> SqlToClr = new()
    {
        ["int"] = typeof(int),
        ["smallint"] = typeof(short),
        ["tinyint"] = typeof(byte),
        ["varchar"] = typeof(string),
        ["nvarchar"] = typeof(string),
        ["datetime2"] = typeof(DateTime),
        ["decimal"] = typeof(decimal),
    };

    [Theory]
    [MemberData(nameof(Contracts))]
    public async Task DtoProperties_MatchStoredProcedureResultColumns(string procedure, Type dtoType)
    {
        await using var connection = new SqlConnection(_fixture.ConnectionString);
        var columns = (await connection.QueryAsync<(string Name, string SqlType)>(
            """
            SELECT r.name, r.system_type_name
            FROM sys.dm_exec_describe_first_result_set_for_object(OBJECT_ID(@Procedure), 0) r
            ORDER BY r.column_ordinal;
            """,
            new { Procedure = new DbString { Value = "dbo." + procedure, IsAnsi = false, Length = 256 } })).ToList();

        var parameters = dtoType.GetConstructors(BindingFlags.Public | BindingFlags.Instance).Single().GetParameters();

        Assert.NotEmpty(columns);
        Assert.Equal(columns.Select(c => c.Name), parameters.Select(p => p.Name));
        foreach (var (column, parameter) in columns.Zip(parameters))
        {
            var clr = Nullable.GetUnderlyingType(parameter.ParameterType) ?? parameter.ParameterType;
            if (clr.IsEnum)
            {
                clr = Enum.GetUnderlyingType(clr);
            }

            var baseSqlType = column.SqlType.Split('(')[0];
            Assert.True(SqlToClr[baseSqlType] == clr, $"{procedure}.{column.Name}: SQL {column.SqlType} ↔ C# {parameter.ParameterType.Name}");
        }
    }

    // ---------- SP savunma hattı (Business'ı atlayan çağrı) ----------

    [Fact]
    public async Task Repository_TranslatesStoredProcedureRejection_WhenBusinessIsBypassed()
    {
        await using var scope = _fixture.Services.CreateAsyncScope();
        var orders = scope.ServiceProvider.GetRequiredService<IOrderRepository>();
        var dashboard = scope.ServiceProvider.GetRequiredService<IDashboardRepository>();

        var pageSize = await Assert.ThrowsAsync<StoredProcedureValidationException>(() => orders.SearchAsync(
            ReferenceResults.StartDate, ReferenceResults.EndDate, 34, OrderStatus.Delivered, 1, 999, CancellationToken.None));
        var order = await Assert.ThrowsAsync<StoredProcedureValidationException>(() => dashboard.GetKpisAsync(
            ReferenceResults.EndDate, ReferenceResults.StartDate, CancellationToken.None));

        Assert.Equal(StoredProcedureValidationException.InvalidPageSize, pageSize.SqlErrorNumber);
        Assert.Equal(StoredProcedureValidationException.DateOrder, order.SqlErrorNumber);
    }

    // ---------- İptal ----------

    [Fact]
    public async Task Repository_Throws_WhenTokenAlreadyCancelled()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => InScope<IDashboardService, DashboardKpiDto>(
            s => s.GetKpisAsync(Year2025, cts.Token)));
    }

    [Fact]
    public async Task Repository_StopsRunningQuery_WhenTokenCancelledMidway()
    {
        // En yavaş sorgu (~235 ms, F4); 20 ms sonra iptal → sorgu yarıda kesilir.
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(20));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => InScope<ISalesIntelligenceService, IReadOnlyList<TopCategoryDto>>(
            s => s.GetTopCategoriesAsync(new DateRangeRequest { StartDate = new(2023, 12, 1), EndDate = new(2026, 11, 30) }, cts.Token)));
    }
}
