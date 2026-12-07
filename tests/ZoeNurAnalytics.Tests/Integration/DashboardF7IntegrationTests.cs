using System.Globalization;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using ZoeNurAnalytics.Business.Services;
using ZoeNurAnalytics.Entity.Common;
using ZoeNurAnalytics.Entity.Dashboard;
using ZoeNurAnalytics.Entity.SalesIntelligence;

namespace ZoeNurAnalytics.Tests.Integration;

/// <summary>
/// F7'nin beş yeni stored procedure'ü gerçek veritabanında (Dapper + servis), BAĞIMSIZ referans sorgularıyla
/// (scratchpad f7/10_verify_f7.sql: LineTotal yolu, SP'lerden ayrı yazıldı) üretilen özetlerle birebir.
/// Hash biçimi SQL'deki <c>HASHBYTES('SHA2_256', STRING_AGG(CONCAT_WS('|', ...), N'¶'))</c> (UTF-16LE) karşılığıdır.
/// Yalnız OKUMA.
/// </summary>
[Collection(DatabaseCollection.Name)]
[Trait("Category", "Integration")]
public class DashboardF7IntegrationTests
{
    // Referans: 2025-01-01 … 2025-12-31 ("365d" satırı, verify_f7.txt)
    internal const string TrendSha256 = "F841E9058A0BE4F38F599DFE890584A56E1DFB59D74C67297DFD3EE2B2ED22FD";
    internal const string CitiesSha256 = "A36D83FE124C3DA565B88799D1F147F42DA0064448D561ACE9DB5F14789DE0D8";
    internal const string StatusSha256 = "5F0EBACA450945088259E4E0D8F6FF92A912EA20D9CDC15292942A6103301873";
    internal const string ProductsSha256 = "687E74A23DD7DDBA5145C4278C944D8D3B93D019ED6E5C46CA62900399CB7B66";

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private static readonly DateRangeRequest Year2025 = new() { StartDate = ReferenceResults.StartDate, EndDate = ReferenceResults.EndDate };

    private readonly DatabaseFixture _fixture;

    public DashboardF7IntegrationTests(DatabaseFixture fixture) => _fixture = fixture;

    private async Task<T> Dashboard<T>(Func<IDashboardService, Task<T>> call)
    {
        await using var scope = _fixture.Services.CreateAsyncScope();
        return await call(scope.ServiceProvider.GetRequiredService<IDashboardService>());
    }

    internal static string Sha256(IEnumerable<string> rows) =>
        Convert.ToHexString(SHA256.HashData(Encoding.Unicode.GetBytes(string.Join("¶", rows))));

    /// <summary>CONCAT_WS NULL'ları atlar; aynısı.</summary>
    internal static string Join(params object?[] values) =>
        string.Join("|", values.Where(v => v is not null).Select(v => Convert.ToString(v, Inv)));

    // ---------- Bağımsız referansla birebir ----------

    [Fact]
    public async Task Coverage_IsTheSyntheticDataSet()
    {
        var coverage = await Dashboard(s => s.GetDataCoverageAsync(CancellationToken.None));

        Assert.Equal(new DataCoverageDto(new DateOnly(2023, 12, 1), new DateOnly(2026, 11, 30), 2_000_000), coverage);
    }

    [Fact]
    public async Task MonthlyTrend_MatchesReference_AndSumsToTheKpi()
    {
        var trend = await Dashboard(s => s.GetSalesTrendAsync(Year2025, CancellationToken.None));
        var kpis = await Dashboard(s => s.GetKpisAsync(Year2025, CancellationToken.None));

        Assert.Equal(12, trend.Months.Count);
        Assert.Equal(TrendSha256, Sha256(trend.Months.Select(m => Join((short)m.Year, (byte)m.Month, m.OrderCount, m.Revenue, m.RevenueOrders))));
        Assert.Equal(kpis.Revenue, trend.Months.Sum(m => m.Revenue));            // 7.515.908.889,11
        Assert.Equal(kpis.TotalOrders, trend.Months.Sum(m => m.OrderCount));
        Assert.Equal(kpis.RevenueOrders, trend.Months.Sum(m => m.RevenueOrders));
        Assert.All(trend.Months, m => { Assert.True(m.IsInSelectedRange); Assert.False(m.IsPartialMonth); });
    }

    [Fact]
    public async Task TopCities_MatchReference()
    {
        var cities = await Dashboard(s => s.GetTopCitiesAsync(Year2025, CancellationToken.None));

        Assert.Equal(10, cities.Count);
        Assert.Equal(CitiesSha256, Sha256(cities.Select(c => Join(c.CityId, c.CityName, c.Revenue, c.OrderCount, c.RevenueSharePct))));
        Assert.Equal(34, cities[0].CityId);
        Assert.True(cities.Zip(cities.Skip(1)).All(p => p.First.Revenue >= p.Second.Revenue), "Ciroya göre azalan sıralı olmalı");
    }

    [Fact]
    public async Task StatusDistribution_MatchesReference_AndCoversEveryOrder()
    {
        var status = await Dashboard(s => s.GetOrderStatusDistributionAsync(Year2025, CancellationToken.None));
        var kpis = await Dashboard(s => s.GetKpisAsync(Year2025, CancellationToken.None));

        Assert.Equal(5, status.Count);
        Assert.Equal(StatusSha256, Sha256(status.Select(x => Join((byte)x.Status, x.OrderCount, x.SharePct))));
        Assert.Equal(kpis.TotalOrders, status.Sum(x => x.OrderCount));
        Assert.InRange(status.Sum(x => x.SharePct!.Value), 99.95m, 100.05m); // 2 ondalık yuvarlama
    }

    [Fact]
    public async Task TopProducts_MatchReference()
    {
        var products = await Dashboard(s => s.GetTopProductsAsync(Year2025, CancellationToken.None));

        Assert.Equal(10, products.Count);
        Assert.Equal(ProductsSha256, Sha256(products.Select(p =>
            Join(p.ProductId, p.Sku, p.ProductName, p.CategoryName, p.UnitsSold, p.Revenue, p.RevenueSharePct))));
    }

    [Fact]
    public async Task TopProductsByUnits_MatchesIndependentReference_AndIsOrderedByUnits()
    {
        var products = await Dashboard(s => s.GetTopProductsByUnitsAsync(Year2025, CancellationToken.None));

        await using var connection = new SqlConnection(_fixture.ConnectionString);
        var expected = (await connection.QueryAsync<UnitProductReference>(
            """
            SELECT TOP (10)
                   d.ProductId,
                   SUM(d.Quantity) AS UnitsSold,
                   SUM(CAST(d.Quantity * d.UnitPrice AS decimal(18,2))) AS Revenue,
                   CAST(100.0 * SUM(CAST(d.Quantity * d.UnitPrice AS decimal(18,2)))
                        / NULLIF(SUM(SUM(CAST(d.Quantity * d.UnitPrice AS decimal(18,2)))) OVER (), 0) AS decimal(5,2)) AS RevenueSharePct
            FROM dbo.Orders o
            JOIN dbo.OrderDetails d ON d.OrderId = o.OrderId
            WHERE o.OrderDate >= @StartDate
              AND o.OrderDate < DATEADD(day, 1, @EndDate)
              AND o.Status NOT IN (4, 5)
            GROUP BY d.ProductId
            ORDER BY UnitsSold DESC, d.ProductId
            """,
            new { StartDate = Year2025.StartDate!.Value, EndDate = Year2025.EndDate!.Value })).ToList();

        Assert.Equal(expected.Count, products.Count);
        Assert.Equal(expected.Select(p => (p.ProductId, p.UnitsSold, p.Revenue, p.RevenueSharePct)),
            products.Select(p => (p.ProductId, p.UnitsSold, p.Revenue, p.RevenueSharePct)));
        Assert.True(products.Zip(products.Skip(1)).All(p =>
            p.First.UnitsSold > p.Second.UnitsSold ||
            p.First.UnitsSold == p.Second.UnitsSold && p.First.ProductId < p.Second.ProductId));
    }

    [Fact]
    public async Task EmptyRange_ReturnsEmptyLists_AndFiveZeroStatusRows()
    {
        var empty = new DateRangeRequest { StartDate = new DateOnly(2026, 12, 1), EndDate = new DateOnly(2026, 12, 31) };

        var trend = await Dashboard(s => s.GetSalesTrendAsync(empty, CancellationToken.None));
        var cities = await Dashboard(s => s.GetTopCitiesAsync(empty, CancellationToken.None));
        var status = await Dashboard(s => s.GetOrderStatusDistributionAsync(empty, CancellationToken.None));
        var products = await Dashboard(s => s.GetTopProductsAsync(empty, CancellationToken.None));

        // Pencere Oca–Ara 2026: Ocak–Kasım verili, Aralık yok (uydurulmaz)
        Assert.Equal(11, trend.Months.Count);
        Assert.DoesNotContain(trend.Months, m => m.IsInSelectedRange);
        Assert.Empty(cities);
        Assert.Empty(products);
        Assert.Equal(5, status.Count);
        Assert.All(status, x => { Assert.Equal(0, x.OrderCount); Assert.Null(x.SharePct); });
    }

    // ---------- DTO ↔ SP sonuç kolonları ----------

    public static TheoryData<string, Type> Contracts => new()
    {
        { "usp_GetDataCoverage", typeof(DataCoverageDto) },
        { "usp_GetMonthlySalesTrend", typeof(MonthlySalesDto) },
        { "usp_GetTopCities", typeof(TopCityDto) },
        { "usp_GetOrderStatusDistribution", typeof(OrderStatusShareDto) },
        { "usp_GetTopProducts", typeof(TopProductDto) },
        { "usp_GetTopProductsByUnits", typeof(TopProductByUnitsDto) },
    };

    [Theory]
    [MemberData(nameof(Contracts))]
    public async Task DtoProperties_MatchStoredProcedureResultColumns(string procedure, Type dtoType)
    {
        await using var connection = new SqlConnection(_fixture.ConnectionString);
        var columns = (await connection.QueryAsync<(string Name, string SqlType)>(
            "SELECT r.name, r.system_type_name FROM sys.dm_exec_describe_first_result_set_for_object(OBJECT_ID(@Procedure), 0) r ORDER BY r.column_ordinal;",
            new { Procedure = new DbString { Value = "dbo." + procedure, IsAnsi = false, Length = 256 } })).ToList();
        var parameters = dtoType.GetConstructors(BindingFlags.Public | BindingFlags.Instance).Single().GetParameters();

        Assert.NotEmpty(columns);
        Assert.Equal(columns.Select(c => c.Name), parameters.Select(p => p.Name));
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
            WHERE o.name IN (N'usp_GetDataCoverage', N'usp_GetMonthlySalesTrend', N'usp_GetTopCities',
                             N'usp_GetOrderStatusDistribution', N'usp_GetTopProducts', N'usp_GetTopProductsByUnits')
              AND p.state = 'G';
            """)).ToList();

        Assert.Equal(6, grants.Count);
        Assert.All(grants, g => { Assert.Equal("app_salespulse_reader", g.Principal); Assert.Equal("EXECUTE", g.Permission); });
    }

    private sealed class UnitProductReference
    {
        public int ProductId { get; set; }
        public int UnitsSold { get; set; }
        public decimal Revenue { get; set; }
        public decimal RevenueSharePct { get; set; }
    }
}
