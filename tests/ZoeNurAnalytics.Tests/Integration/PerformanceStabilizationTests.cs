using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using ZoeNurAnalytics.Business.Services;
using ZoeNurAnalytics.Entity.Common;
using ZoeNurAnalytics.Entity.Dashboard;
using ZoeNurAnalytics.Entity.SalesIntelligence;
using ZoeNurAnalytics.Tests.DataAccess;

namespace ZoeNurAnalytics.Tests.Integration;

/// <summary>
/// F6.2 · TD15/TD16 kararlarının CANLI veritabanında yerinde olduğu ve sonuç doğruluğunu bozmadığı.
/// Yalnız OKUMA (katalog sorguları + stored procedure çağrıları). Süre eşiği YOK (makineye bağlı; ölçüm performance.md §11).
/// Çalıştırma: dotnet test --filter "Category=Integration"
/// </summary>
[Collection(DatabaseCollection.Name)]
[Trait("Category", "Integration")]
public class PerformanceStabilizationTests
{
    private readonly DatabaseFixture _fixture;

    public PerformanceStabilizationTests(DatabaseFixture fixture) => _fixture = fixture;

    [Theory]
    [InlineData("usp_GetDashboardKpis", true)]
    [InlineData("usp_GetTopCategories", true)]
    [InlineData("usp_GetRepeatCustomerRate", true)]
    [InlineData("usp_SearchOrders", false)]
    public async Task LiveProcedure_HasOptimizeForUnknown_OnlyOnDateRangeReports(string procedure, bool expected)
    {
        await using var connection = new SqlConnection(_fixture.ConnectionString);
        var definition = await connection.ExecuteScalarAsync<string>(
            "SELECT OBJECT_DEFINITION(OBJECT_ID(@Name));",
            new { Name = new DbString { Value = "dbo." + procedure, IsAnsi = false, Length = 256 } });

        Assert.NotNull(definition);
        Assert.Equal(expected, DatabaseScriptTests.Code(definition).Contains("OPTION (OPTIMIZE FOR UNKNOWN)", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task ApplicationDatabase_HasAutoCloseOff()
    {
        await using var connection = new SqlConnection(_fixture.ConnectionString);
        var autoClose = await connection.ExecuteScalarAsync<bool>(
            "SELECT is_auto_close_on FROM sys.databases WHERE name = DB_NAME();");

        Assert.False(autoClose);
    }

    /// <summary>
    /// TD15'in tetikleyicisi: verinin bittiği tarihten SONRAKİ boş aralık (F7'nin "son N gün" filtresi bunu üretir)
    /// önce çağrılır, ardından 365 günlük referans aralık. Sonuçlar F3/F4 referanslarıyla birebir aynı olmalı.
    /// </summary>
    [Fact]
    public async Task EmptyRangeFirst_ThenReferenceYear_ReturnsF3References()
    {
        var emptyAfterData = new DateRangeRequest { StartDate = new(2026, 12, 1), EndDate = new(2026, 12, 31) };
        var year2025 = new DateRangeRequest { StartDate = ReferenceResults.StartDate, EndDate = ReferenceResults.EndDate };
        var ct = CancellationToken.None;
        await using var scope = _fixture.Services.CreateAsyncScope();
        var dashboard = scope.ServiceProvider.GetRequiredService<IDashboardService>();
        var sales = scope.ServiceProvider.GetRequiredService<ISalesIntelligenceService>();

        Assert.Equal(new DashboardKpiDto(0, 0m, 0, 0, null), await dashboard.GetKpisAsync(emptyAfterData, ct));
        Assert.Empty(await sales.GetTopCategoriesAsync(emptyAfterData, ct));
        Assert.Equal(new RepeatCustomerRateDto(0, 0, null), await sales.GetRepeatCustomerRateAsync(emptyAfterData, ct));

        Assert.Equal(ReferenceResults.Kpis, ReferenceResults.Format(await dashboard.GetKpisAsync(year2025, ct)));
        Assert.Equal(ReferenceResults.TopCategoriesSha256, ReferenceResults.Hash(await sales.GetTopCategoriesAsync(year2025, ct)));
        Assert.Equal(ReferenceResults.RepeatCustomerRate, ReferenceResults.Format(await sales.GetRepeatCustomerRateAsync(year2025, ct)));
    }
}
