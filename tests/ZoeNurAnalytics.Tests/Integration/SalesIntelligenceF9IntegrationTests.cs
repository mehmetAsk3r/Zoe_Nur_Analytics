using System.Reflection;
using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using ZoeNurAnalytics.Business.Services;
using ZoeNurAnalytics.DataAccess.Repositories;
using ZoeNurAnalytics.Entity.Common;
using ZoeNurAnalytics.Entity.Dashboard;
using ZoeNurAnalytics.Entity.SalesIntelligence;
using static ZoeNurAnalytics.Tests.Integration.DashboardF7IntegrationTests;

namespace ZoeNurAnalytics.Tests.Integration;

/// <summary>
/// F9-A'nın iki yeni prosedürü ve dönem karşılaştırması gerçek veritabanında (Dapper + servis). Özetler BAĞIMSIZ referans
/// sorgusundan (scratchpad f9_verify.sql: müşteri cirosu Subtotal yerine kalem LineTotal'dan, sıralar ROW_NUMBER ile, pay paydası
/// ayrı skaler sorgudan) — sonuç [docs/perf/results/F9_verify.txt]. Hash biçimi F7 testleriyle aynı. Yalnız OKUMA.
/// </summary>
[Collection(DatabaseCollection.Name)]
[Trait("Category", "Integration")]
public class SalesIntelligenceF9IntegrationTests
{
    // Referans (F9_verify.txt): 2025 (365d) ve tüm veri (ALL)
    private const string Customers365Sha256 = "3F223A188870B9F70DF7BA54E8B2605F76FE7A2286E58AF66071050FF6685769";
    private const string CustomersAllSha256 = "D16AB23D472D3D2B16622439254BFDE905B96BEC72E08D4EA6FF2F36A744A99C";
    private const string Categories365Sha256 = "D61B7D02FAD7D23DB47C83BE34317EE37B3A4BA3BF7E554FFEC922B8E779A53E";
    private const string CategoriesAllSha256 = "1823F8EB15F30600A2DF5FA92F19FB56155306C3DCA919FA208F8D43FA7F608F";

    private static readonly DateOnly AllStart = new(2023, 12, 1);
    private static readonly DateOnly AllEnd = new(2026, 11, 30);
    private static readonly DateRangeRequest Year2025 = new() { StartDate = ReferenceResults.StartDate, EndDate = ReferenceResults.EndDate };

    private readonly DatabaseFixture _fixture;

    public SalesIntelligenceF9IntegrationTests(DatabaseFixture fixture) => _fixture = fixture;

    private async Task<T> Use<TService, T>(Func<TService, Task<T>> call) where TService : notnull
    {
        await using var scope = _fixture.Services.CreateAsyncScope();
        return await call(scope.ServiceProvider.GetRequiredService<TService>());
    }

    private static string CustomerHash(IEnumerable<TopCustomerDto> rows) => Sha256(rows.Select(c => Join(
        c.CustomerId, c.CustomerNo, c.CustomerName, (byte)c.Segment, c.CityId, c.CityName, c.Revenue, c.OrderCount, c.AverageBasket,
        c.RevenueSharePct, c.LastOrderDate.ToString("yyyy-MM-dd"))));

    private static string CategoryHash(IEnumerable<CategoryMonthlySalesDto> rows) => Sha256(rows.Select(r => Join(
        r.Year, r.Month, r.CategoryId, r.CategoryName, r.Revenue, r.UnitsSold, r.CategoryRank, r.CategoryRevenue, r.CategoryRevenueSharePct)));

    // ---------- S1 ----------

    [Theory]
    [InlineData("365d")]
    [InlineData("ALL")]
    public async Task TopCustomers_MatchIndependentReference(string range)
    {
        var (start, end, expected) = range == "365d"
            ? (ReferenceResults.StartDate, ReferenceResults.EndDate, Customers365Sha256)
            : (AllStart, AllEnd, CustomersAllSha256);

        var customers = await Use<ISalesIntelligenceService, IReadOnlyList<TopCustomerDto>>(
            s => s.GetTopCustomersAsync(new DateRangeRequest { StartDate = start, EndDate = end }, CancellationToken.None));

        Assert.Equal(20, customers.Count);
        Assert.Equal(expected, CustomerHash(customers));
        Assert.True(customers.Zip(customers.Skip(1)).All(p => p.First.Revenue >= p.Second.Revenue));
    }

    // ---------- S3 ----------

    [Theory]
    [InlineData("365d")]
    [InlineData("ALL")]
    public async Task CategoryMonthlySales_MatchIndependentReference(string range)
    {
        var (start, end, expected, rows) = range == "365d"
            ? (ReferenceResults.StartDate, ReferenceResults.EndDate, Categories365Sha256, 60)
            : (AllStart, AllEnd, CategoriesAllSha256, 180);

        var monthly = await Use<ISalesIntelligenceRepository, IReadOnlyList<CategoryMonthlySalesDto>>(
            r => r.GetCategoryMonthlySalesAsync(start, end, CancellationToken.None));

        Assert.Equal(rows, monthly.Count);
        Assert.Equal(expected, CategoryHash(monthly));
    }

    [Fact]
    public async Task CategoryTrend_SeriesSumToTheirCategoryRevenue_AndShareUsesTheKpiRevenue()
    {
        var trend = await Use<ISalesIntelligenceService, CategoryTrendDto>(s => s.GetCategoryTrendAsync(Year2025, CancellationToken.None));
        var kpis = await Use<IDashboardService, DashboardKpiDto>(s => s.GetKpisAsync(Year2025, CancellationToken.None));

        Assert.Equal(12, trend.Months.Count);
        Assert.All(trend.Months, m => Assert.False(m.IsPartialMonth));
        Assert.Equal([1, 2, 3, 4, 5], trend.Series.Select(s => s.Rank));
        Assert.All(trend.Series, s =>
        {
            Assert.Equal(12, s.Revenue.Count);
            Assert.Equal(s.CategoryRevenue, s.Revenue.Sum());                                   // aylar kategorinin toplamını verir
            Assert.Equal(Math.Round(s.CategoryRevenue / kpis.Revenue * 100m, 2, MidpointRounding.AwayFromZero), s.CategoryRevenueSharePct);
        });
    }

    // ---------- S6 ----------

    [Fact]
    public async Task PeriodComparison_UsesTheSameNumbersAsTheKpiAndRepeatReports()
    {
        var request = new PeriodComparisonRequest
        {
            StartDate = ReferenceResults.StartDate, EndDate = ReferenceResults.EndDate,
            CompareStartDate = new DateOnly(2024, 1, 1), CompareEndDate = new DateOnly(2024, 12, 31),
        };
        var previous = new DateRangeRequest { StartDate = request.CompareStartDate, EndDate = request.CompareEndDate };

        var result = await Use<ISalesIntelligenceService, PeriodComparisonDto>(s => s.ComparePeriodsAsync(request, CancellationToken.None));
        var kpi2025 = await Use<IDashboardService, DashboardKpiDto>(s => s.GetKpisAsync(Year2025, CancellationToken.None));
        var kpi2024 = await Use<IDashboardService, DashboardKpiDto>(s => s.GetKpisAsync(previous, CancellationToken.None));
        var rep2025 = await Use<ISalesIntelligenceService, RepeatCustomerRateDto>(s => s.GetRepeatCustomerRateAsync(Year2025, CancellationToken.None));

        // F3 referansı (case-compliance D6): 2025 = 671.898 sipariş · ₺7.515.908.889,11 · ortalama sepet ₺12.575,41
        Assert.Equal((671_898, 7_515_908_889.11m, 12_575.41m), (result.Current.TotalOrders, result.Current.Revenue, result.Current.AverageBasket));
        Assert.Equal((kpi2024.TotalOrders, kpi2024.Revenue, kpi2024.AverageBasket),
            (result.Comparison.TotalOrders, result.Comparison.Revenue, result.Comparison.AverageBasket));
        Assert.Equal((rep2025.PurchasingCustomers, rep2025.RepeatCustomers, rep2025.RepeatRatePct),
            (result.Current.PurchasingCustomers, result.Current.RepeatCustomers, result.Current.RepeatRatePct));
        Assert.Equal(Math.Round(kpi2025.Revenue / rep2025.PurchasingCustomers, 2, MidpointRounding.AwayFromZero), result.Current.RevenuePerCustomer);
        Assert.Equal(PeriodChangeStatus.Available, result.ChangeStatus);
        Assert.Equal(Math.Round((kpi2025.Revenue - kpi2024.Revenue) / kpi2024.Revenue * 100m, 1, MidpointRounding.AwayFromZero), result.Change.RevenuePct);
        Assert.False(result.SameLength);   // 2024 artık yıl
    }

    [Fact]
    public async Task EmptyRange_ReturnsEmptyLists_AndComparisonWithoutChange()
    {
        var empty = new DateRangeRequest { StartDate = new DateOnly(2026, 12, 1), EndDate = new DateOnly(2026, 12, 31) };

        var customers = await Use<ISalesIntelligenceService, IReadOnlyList<TopCustomerDto>>(s => s.GetTopCustomersAsync(empty, CancellationToken.None));
        var trend = await Use<ISalesIntelligenceService, CategoryTrendDto>(s => s.GetCategoryTrendAsync(empty, CancellationToken.None));
        var comparison = await Use<ISalesIntelligenceService, PeriodComparisonDto>(s => s.ComparePeriodsAsync(new PeriodComparisonRequest
        {
            StartDate = empty.StartDate, EndDate = empty.EndDate, CompareStartDate = new DateOnly(2025, 12, 1), CompareEndDate = new DateOnly(2025, 12, 31),
        }, CancellationToken.None));

        Assert.Empty(customers);
        Assert.Empty(trend.Months);
        Assert.Empty(trend.Series);
        Assert.Equal(PeriodChangeStatus.PeriodOutsideDataCoverage, comparison.ChangeStatus);
        Assert.Equal((0, 0m, (decimal?)null), (comparison.Current.TotalOrders, comparison.Current.Revenue, comparison.Current.RevenuePerCustomer));
        Assert.Null(comparison.Change.RevenuePct);
    }

    // ---------- Sözleşme ve yetki ----------

    public static TheoryData<string, Type> Contracts => new()
    {
        { "usp_GetTopCustomers", typeof(TopCustomerDto) },
        { "usp_GetCategoryMonthlySales", typeof(CategoryMonthlySalesDto) },
    };

    [Theory]
    [MemberData(nameof(Contracts))]
    public async Task DtoProperties_MatchStoredProcedureResultColumns(string procedure, Type dtoType)
    {
        await using var connection = new SqlConnection(_fixture.ConnectionString);
        var columns = (await connection.QueryAsync<string>(
            "SELECT r.name FROM sys.dm_exec_describe_first_result_set_for_object(OBJECT_ID(@Procedure), 0) r ORDER BY r.column_ordinal;",
            new { Procedure = new DbString { Value = "dbo." + procedure, IsAnsi = false, Length = 256 } })).ToList();
        var parameters = dtoType.GetConstructors(BindingFlags.Public | BindingFlags.Instance).Single().GetParameters();

        Assert.NotEmpty(columns);
        Assert.Equal(columns, parameters.Select(p => p.Name));
    }

    [Fact]
    public async Task NewProcedures_AreExecutableByTheReadOnlyRole_Only()
    {
        await using var connection = new SqlConnection(_fixture.ConnectionString);
        var grants = (await connection.QueryAsync<(string Proc, string Principal, string Permission)>(
            """
            SELECT o.name, pr.name, p.permission_name
            FROM sys.database_permissions p
            JOIN sys.objects o ON o.object_id = p.major_id
            JOIN sys.database_principals pr ON pr.principal_id = p.grantee_principal_id
            WHERE o.name IN (N'usp_GetTopCustomers', N'usp_GetCategoryMonthlySales')
              AND p.state = 'G';
            """)).ToList();

        Assert.Equal(2, grants.Count);
        Assert.All(grants, g => { Assert.Equal("app_salespulse_reader", g.Principal); Assert.Equal("EXECUTE", g.Permission); });
    }
}
