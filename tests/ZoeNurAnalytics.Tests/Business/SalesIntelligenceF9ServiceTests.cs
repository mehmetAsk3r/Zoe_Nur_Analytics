using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using ZoeNurAnalytics.Business.Errors;
using ZoeNurAnalytics.Business.Services;
using ZoeNurAnalytics.Business.Validation;
using ZoeNurAnalytics.DataAccess.Errors;
using ZoeNurAnalytics.Entity.Common;
using ZoeNurAnalytics.Entity.Dashboard;
using ZoeNurAnalytics.Entity.SalesIntelligence;

namespace ZoeNurAnalytics.Tests.Business;

/// <summary>
/// F9-A · Sales Intelligence'ın yeni Business kuralları (veritabanı yok): S1 ilk 20 müşteri sözleşmesi, S3 kategori serilerinin
/// yerleşimi (D118), S6 dönem karşılaştırması (D119 — değişim kuralı D86 ile aynı).
/// </summary>
public class SalesIntelligenceF9ServiceTests
{
    private static readonly DateRangeRequest Year2025 = new() { StartDate = new(2025, 1, 1), EndDate = new(2025, 12, 31) };
    private static readonly DateOnly Y2025 = new(2025, 1, 1);
    private static readonly DateOnly Y2024 = new(2024, 1, 1);

    private static SalesIntelligenceService Service(FakeSalesIntelligenceRepository repository, FakeDashboardRepository? dashboard = null) =>
        new(repository, dashboard ?? new FakeDashboardRepository(), NullLogger<SalesIntelligenceService>.Instance);

    private static PeriodComparisonRequest Compare(DateOnly? start, DateOnly? end, DateOnly? compareStart, DateOnly? compareEnd) =>
        new() { StartDate = start, EndDate = end, CompareStartDate = compareStart, CompareEndDate = compareEnd };

    private static CategoryMonthlySalesDto Row(int year, int month, short id, int rank, decimal revenue, int units = 1) =>
        new(year, month, id, $"Kategori {id}", revenue, units, rank, 1000m * (6 - rank), 10m * (6 - rank));

    // ---------- S1 · İlk 20 müşteri ----------

    [Fact]
    public async Task GetTopCustomersAsync_PassesDatesAndToken_AndReturnsSqlOrder()
    {
        var repository = new FakeSalesIntelligenceRepository { CustomersToReturn = 3 };
        using var cts = new CancellationTokenSource();

        var result = await Service(repository).GetTopCustomersAsync(Year2025, cts.Token);

        Assert.Equal((Year2025.StartDate!.Value, Year2025.EndDate!.Value), repository.LastRange);
        Assert.Equal(cts.Token, repository.LastToken);
        Assert.Equal([1, 2, 3], result.Select(c => c.CustomerId));
    }

    [Fact]
    public async Task GetTopCustomersAsync_ThrowsInvalidData_WhenMoreThanTwentyRows()
    {
        var repository = new FakeSalesIntelligenceRepository { CustomersToReturn = SalesIntelligenceService.TopCustomerLimit + 1 };

        await Assert.ThrowsAsync<InvalidDataException>(() => Service(repository).GetTopCustomersAsync(Year2025, CancellationToken.None));
    }

    [Fact]
    public async Task NewReports_RejectInvalidRange_WithoutCallingRepository()
    {
        var repository = new FakeSalesIntelligenceRepository();
        var service = Service(repository);
        var tooLong = new DateRangeRequest { StartDate = new(2023, 1, 1), EndDate = new(2026, 1, 31) };

        var customers = await Assert.ThrowsAsync<RequestValidationException>(() => service.GetTopCustomersAsync(tooLong, CancellationToken.None));
        var trend = await Assert.ThrowsAsync<RequestValidationException>(() => service.GetCategoryTrendAsync(new DateRangeRequest(), CancellationToken.None));

        Assert.Equal(ValidationErrorCodes.DateRangeTooLong, Assert.Single(customers.Failures).Code);
        Assert.All(trend.Failures, f => Assert.Equal(ValidationErrorCodes.DateRequired, f.Code));
        Assert.Equal(0, repository.Calls);
    }

    [Fact]
    public async Task NewReports_TranslateDataSourceErrors_LikeTheOtherReports()
    {
        var repository = new FakeSalesIntelligenceRepository { ThrowOnCall = new DataSourceUnavailableException(new InvalidOperationException("x")) };

        await Assert.ThrowsAsync<AnalyticsUnavailableException>(() => Service(repository).GetTopCustomersAsync(Year2025, CancellationToken.None));
        await Assert.ThrowsAsync<AnalyticsUnavailableException>(() => Service(repository).GetCategoryTrendAsync(Year2025, CancellationToken.None));
    }

    // ---------- S3 · Kategori serileri ----------

    [Fact]
    public async Task GetCategoryTrendAsync_BuildsOneMonthAxis_AndFillsRealZerosOnlyInMonthsWithData()
    {
        // Sıra SQL'deki gibi: CategoryRank, Year, Month. Kategori 7 Şubat'ta satmamış; Mart hiçbir kategoride yok.
        var repository = new FakeSalesIntelligenceRepository
        {
            CategoryMonthRows =
            [
                Row(2025, 1, 3, 1, 100m, 4), Row(2025, 2, 3, 1, 120m, 5), Row(2025, 4, 3, 1, 90m, 3),
                Row(2025, 1, 7, 2, 50m, 2), Row(2025, 4, 7, 2, 60m, 1),
            ],
        };
        var request = new DateRangeRequest { StartDate = new(2025, 1, 1), EndDate = new(2025, 4, 30) };

        var trend = await Service(repository).GetCategoryTrendAsync(request, CancellationToken.None);

        Assert.Equal([(2025, 1), (2025, 2), (2025, 4)], trend.Months.Select(m => (m.Year, m.Month)));   // Mart uydurulmadı
        Assert.All(trend.Months, m => Assert.False(m.IsPartialMonth));
        Assert.Equal([3, 7], trend.Series.Select(s => (int)s.CategoryId));
        Assert.Equal([1, 2], trend.Series.Select(s => s.Rank));
        Assert.Equal([100m, 120m, 90m], trend.Series[0].Revenue);
        Assert.Equal([50m, 0m, 60m], trend.Series[1].Revenue);                                     // Şubat gerçek 0
        Assert.Equal([2, 0, 1], trend.Series[1].UnitsSold);
        Assert.Equal(5000m, trend.Series[0].CategoryRevenue);                                      // yardımcı: 1000 × (6 − sıra)
        Assert.Equal((request.StartDate!.Value, request.EndDate!.Value), (trend.StartDate, trend.EndDate));
    }

    [Fact]
    public async Task GetCategoryTrendAsync_MarksMonthsCutByTheSelectedRange_AsPartial()
    {
        var repository = new FakeSalesIntelligenceRepository
        {
            CategoryMonthRows = [Row(2025, 1, 3, 1, 1m), Row(2025, 2, 3, 1, 1m), Row(2025, 3, 3, 1, 1m)],
        };
        var request = new DateRangeRequest { StartDate = new(2025, 1, 15), EndDate = new(2025, 3, 10) };

        var trend = await Service(repository).GetCategoryTrendAsync(request, CancellationToken.None);

        Assert.Equal([true, false, true], trend.Months.Select(m => m.IsPartialMonth));
    }

    [Fact]
    public async Task GetCategoryTrendAsync_EmptyRange_ReturnsEmptyAxisAndSeries()
    {
        var trend = await Service(new FakeSalesIntelligenceRepository()).GetCategoryTrendAsync(Year2025, CancellationToken.None);

        Assert.Empty(trend.Months);
        Assert.Empty(trend.Series);
    }

    [Fact]
    public async Task GetCategoryTrendAsync_ThrowsInvalidData_WhenMoreThanFiveCategories()
    {
        var repository = new FakeSalesIntelligenceRepository
        {
            CategoryMonthRows = Enumerable.Range(1, CategoryTrendBuilder.CategoryLimit + 1).Select(i => Row(2025, 1, (short)i, i, 1m)).ToList(),
        };

        await Assert.ThrowsAsync<InvalidDataException>(() => Service(repository).GetCategoryTrendAsync(Year2025, CancellationToken.None));
    }

    // ---------- S6 · Dönem karşılaştırması ----------

    private static (FakeSalesIntelligenceRepository Repo, FakeDashboardRepository Dashboard) TwoYears(
        DashboardKpiDto kpis2025, DashboardKpiDto kpis2024, RepeatCustomerRateDto repeat2025, RepeatCustomerRateDto repeat2024) =>
        (new FakeSalesIntelligenceRepository { RepeatFor = d => d == Y2025 ? repeat2025 : d == Y2024 ? repeat2024 : null },
         new FakeDashboardRepository { KpisFor = d => d == Y2025 ? kpis2025 : d == Y2024 ? kpis2024 : null });

    [Fact]
    public async Task ComparePeriodsAsync_ComputesD86Changes_AndRepeatRateInPoints()
    {
        var (repo, dashboard) = TwoYears(
            kpis2025: new(1100, 1200m, 600, 1000, 1.20m), kpis2024: new(1000, 1000m, 500, 800, 1.25m),
            repeat2025: new(300, 120, 40.00m), repeat2024: new(250, 90, 36.00m));
        var request = Compare(new(2025, 1, 1), new(2025, 12, 31), new(2024, 1, 1), new(2024, 12, 31));

        var result = await Service(repo, dashboard).ComparePeriodsAsync(request, CancellationToken.None);

        Assert.Equal(PeriodChangeStatus.Available, result.ChangeStatus);
        Assert.False(result.SameLength);                                   // 2024 artık yıl: 366 gün
        Assert.Equal((365, 366), (result.Current.Days, result.Comparison.Days));
        Assert.Equal(10.0m, result.Change.TotalOrdersPct);                 // 1100 / 1000
        Assert.Equal(20.0m, result.Change.RevenuePct);                     // 1200 / 1000
        Assert.Equal(-4.0m, result.Change.AverageBasketPct);               // 1,20 / 1,25
        Assert.Equal(20.0m, result.Change.PurchasingCustomersPct);         // 300 / 250
        Assert.Equal(4.00m, result.Change.RepeatRatePointChange);          // 40 − 36 puan (yüzde değil)
        Assert.Equal(4.00m, result.Current.RevenuePerCustomer);            // 1200 / 300
        Assert.Equal(4.00m, result.Comparison.RevenuePerCustomer);         // 1000 / 250
        Assert.Equal(0.0m, result.Change.RevenuePerCustomerPct);
        Assert.Equal((1200m, 1000, 300, 120, 40.00m),
            (result.Current.Revenue, result.Current.RevenueOrders, result.Current.PurchasingCustomers, result.Current.RepeatCustomers, result.Current.RepeatRatePct));
    }

    [Fact]
    public async Task ComparePeriodsAsync_PassesBothRangesAndToken_ToTheExistingProcedures()
    {
        var repo = new FakeSalesIntelligenceRepository();
        var dashboard = new FakeDashboardRepository();
        using var cts = new CancellationTokenSource();

        await Service(repo, dashboard).ComparePeriodsAsync(Compare(new(2025, 1, 1), new(2025, 1, 31), new(2024, 1, 1), new(2024, 1, 31)), cts.Token);

        Assert.Equal(2, repo.Calls);                                       // tekrar oranı: iki dönem
        Assert.Contains((new DateOnly(2025, 1, 1), new DateOnly(2025, 1, 31)), repo.Ranges);
        Assert.Contains((new DateOnly(2024, 1, 1), new DateOnly(2024, 1, 31)), repo.Ranges);
        Assert.Equal(cts.Token, repo.LastToken);
        Assert.Equal(cts.Token, dashboard.LastToken);
    }

    [Fact]
    public async Task ComparePeriodsAsync_PeriodOutsideCoverage_KeepsTotals_ButWritesNoChange()
    {
        // Kapsam 2023-12-01 … 2026-11-30 (sahte varsayılan): Aralık 2026 kapsam dışı → eksik veri "düşüş" gibi görünmesin.
        var request = Compare(new(2026, 11, 1), new(2026, 12, 31), new(2025, 11, 1), new(2025, 12, 31));

        var result = await Service(new FakeSalesIntelligenceRepository(), new FakeDashboardRepository()).ComparePeriodsAsync(request, CancellationToken.None);

        Assert.Equal(PeriodChangeStatus.PeriodOutsideDataCoverage, result.ChangeStatus);
        Assert.False(result.Current.IsWithinDataCoverage);
        Assert.True(result.Comparison.IsWithinDataCoverage);
        Assert.Equal(new PeriodChangeDto(null, null, null, null, null, null), result.Change);
        Assert.Equal(1000m, result.Current.Revenue);                       // toplamlar yine verilir
        Assert.True(result.SameLength);
    }

    [Fact]
    public async Task ComparePeriodsAsync_ZeroOrUndefinedComparisonValue_GivesNoPercentage()
    {
        var (repo, dashboard) = TwoYears(
            kpis2025: new(5, 500m, 3, 4, 125m), kpis2024: new(0, 0m, 0, 0, null),
            repeat2025: new(3, 1, 33.33m), repeat2024: new(0, 0, null));
        var request = Compare(new(2025, 1, 1), new(2025, 1, 31), new(2024, 1, 1), new(2024, 1, 31));

        var result = await Service(repo, dashboard).ComparePeriodsAsync(request, CancellationToken.None);

        Assert.Equal(PeriodChangeStatus.Available, result.ChangeStatus);
        Assert.Equal(new PeriodChangeDto(null, null, null, null, null, null), result.Change);
        Assert.Null(result.Comparison.RevenuePerCustomer);                 // müşteri yok → tanımsız (0 ₺ değil)
        Assert.Equal(166.67m, result.Current.RevenuePerCustomer);          // 500 / 3, AwayFromZero
    }

    [Theory]
    [InlineData("1000.5", "1000", "0.1")]    // +%0,05 → 0,1 (yarı yukarı, sıfırdan uzağa)
    [InlineData("999.5", "1000", "-0.1")]    // −%0,05 → −0,1
    [InlineData("1000.4", "1000", "0.0")]
    public void Percent_RoundsHalfAwayFromZero_ToOneDecimal(string current, string comparison, string expected)
    {
        var inv = System.Globalization.CultureInfo.InvariantCulture;

        Assert.Equal(decimal.Parse(expected, inv), PeriodComparisonCalculator.Percent(decimal.Parse(current, inv), decimal.Parse(comparison, inv)));
    }

    [Fact]
    public void Metrics_RevenuePerCustomer_RoundsHalfAwayFromZero()
    {
        var coverage = new DataCoverageDto(new(2023, 12, 1), new(2026, 11, 30), 1);

        var metrics = PeriodComparisonCalculator.Metrics(Y2025, Y2025, new(2, 10.01m, 2, 2, 5.01m), new(2, 0, 0m), coverage);

        Assert.Equal(5.01m, metrics.RevenuePerCustomer);                   // 10,01 / 2 = 5,005 → 5,01
        Assert.Equal(1, metrics.Days);
    }

    [Fact]
    public async Task ComparePeriodsAsync_ValidatesBothPeriods_TogetherAndSeparately_WithoutCallingTheDatabase()
    {
        var repo = new FakeSalesIntelligenceRepository();
        var dashboard = new FakeDashboardRepository();
        var service = Service(repo, dashboard);

        var missing = await Assert.ThrowsAsync<RequestValidationException>(
            () => service.ComparePeriodsAsync(Compare(new(2025, 1, 1), new(2025, 1, 31), null, null), CancellationToken.None));
        var both = await Assert.ThrowsAsync<RequestValidationException>(
            () => service.ComparePeriodsAsync(Compare(new(2025, 2, 1), new(2025, 1, 1), new(2020, 1, 1), new(2023, 6, 1)), CancellationToken.None));

        Assert.Equal(["CompareStartDate", "CompareEndDate"], missing.Failures.Select(f => f.Field));
        Assert.All(missing.Failures, f => { Assert.Equal(ValidationErrorCodes.DateRequired, f.Code); Assert.StartsWith("Karşılaştırma dönemi: ", f.Message); });
        Assert.Equal([("EndDate", ValidationErrorCodes.DateOrder), ("CompareEndDate", ValidationErrorCodes.DateRangeTooLong)],
            both.Failures.Select(f => (f.Field, f.Code)));
        Assert.Equal(0, repo.Calls);
        Assert.Equal(0, dashboard.Calls);
    }
}
