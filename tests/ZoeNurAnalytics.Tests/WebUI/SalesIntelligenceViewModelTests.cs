using Xunit;
using ZoeNurAnalytics.Entity.Dashboard;
using ZoeNurAnalytics.Entity.SalesIntelligence;
using ZoeNurAnalytics.WebUI.Models.Dashboard;
using ZoeNurAnalytics.WebUI.Models.SalesIntelligence;
using ZoeNurAnalytics.WebUI.Services.Api;
using ZoeNurAnalytics.WebUI.Services.SalesIntelligence;

namespace ZoeNurAnalytics.Tests.WebUI;

public sealed class SalesIntelligenceViewModelTests
{
    [Fact]
    public void PeriodComparison_UsesAccessibleChangeColors()
    {
        var coverage = new DataCoverageDto(new(2023, 12, 1), new(2026, 11, 30), 2_000_000);
        var range = DashboardDateFilter.Resolve("ytd", null, null, coverage);
        var comparison = new ResolvedComparison(
            SalesIntelligencePageService.ComparePrevious,
            new DateOnly(2025, 2, 1),
            new DateOnly(2025, 12, 31),
            null,
            []);
        var current = new PeriodMetricsDto(
            new(2026, 1, 1), new(2026, 11, 30), 334, true,
            1_100, 1_200m, 1_000, 1.20m, 600, 300, 50m, 2m);
        var previous = new PeriodMetricsDto(
            new(2025, 2, 1), new(2025, 12, 31), 334, true,
            1_000, 1_000m, 800, 1.25m, 500, 250, 40m, 2m);
        var period = new PeriodComparisonDto(
            current, previous, PeriodChangeStatus.Available, true,
            new PeriodChangeDto(10m, 20m, -4m, 20m, 0m, 10m));

        var page = SalesIntelligenceViewModelFactory.Build(new SalesIntelligenceData(
            range,
            ApiResult<DataCoverageDto>.Ok(coverage),
            comparison,
            PeriodComparison: ApiResult<PeriodComparisonDto>.Ok(period)));

        Assert.Contains("text-emerald-700", page.PeriodComparison.Rows[0].ChangeToneClass);
        Assert.Contains("text-rose-700", page.PeriodComparison.Rows[2].ChangeToneClass);
        Assert.Contains("text-slate-500", page.PeriodComparison.Rows[4].ChangeToneClass);
    }
}
