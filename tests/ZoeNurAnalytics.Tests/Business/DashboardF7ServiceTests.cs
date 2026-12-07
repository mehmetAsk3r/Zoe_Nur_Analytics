using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using ZoeNurAnalytics.Business.Errors;
using ZoeNurAnalytics.Business.Services;
using ZoeNurAnalytics.Business.Validation;
using ZoeNurAnalytics.DataAccess.Errors;
using ZoeNurAnalytics.Entity.Common;
using ZoeNurAnalytics.Entity.Dashboard;

namespace ZoeNurAnalytics.Tests.Business;

/// <summary>F7: trend penceresi (D85) ve yeni Genel Bakış servis metotları (doğrulama, iptal, hata çevirisi).</summary>
public class DashboardF7ServiceTests
{
    private static DashboardService Create(FakeDashboardRepository repository) => new(repository, NullLogger<DashboardService>.Instance);

    private static DateRangeRequest Range(int y1, int m1, int d1, int y2, int m2, int d2) =>
        new() { StartDate = new DateOnly(y1, m1, d1), EndDate = new DateOnly(y2, m2, d2) };

    // ---------- SalesTrendWindow (D85) ----------

    [Theory]
    [InlineData("2026-11-30", "2025-12-01")]   // veri son günü → Ara 25 … Kas 26
    [InlineData("2025-12-31", "2025-01-01")]   // takvim yılı
    [InlineData("2024-02-29", "2023-03-01")]   // artık gün
    [InlineData("2026-01-15", "2025-02-01")]   // ay ortası bitiş → son ay kısmi
    public void Window_IsTheTwelveCalendarMonths_EndingWithTheEndMonth(string end, string expectedStart)
    {
        var (start, windowEnd) = SalesTrendWindow.For(DateOnly.Parse(end));

        Assert.Equal(DateOnly.Parse(expectedStart), start);
        Assert.Equal(DateOnly.Parse(end), windowEnd);
        Assert.True(windowEnd.DayNumber - start.DayNumber <= 365, "Pencere 1.100 gün sınırının çok altında kalmalı");
    }

    [Fact]
    public void Build_FlagsPartialLastMonth_AndMonthsOverlappingTheSelection()
    {
        // Seçim: 15.10.2026 – 15.11.2026 → pencere Ara 25 … Kas 26; Eki ve Kas seçimde, Kas kısmi.
        var months = Enumerable.Range(0, 12)
            .Select(i => new DateOnly(2025, 12, 1).AddMonths(i))
            .Select(m => new MonthlySalesDto(m.Year, m.Month, 10, 100m, 9))
            .ToList();

        var trend = SalesTrendWindow.Build(new DateOnly(2026, 10, 15), new DateOnly(2026, 11, 15), months);

        Assert.Equal(new DateOnly(2025, 12, 1), trend.WindowStart);
        Assert.Equal(new DateOnly(2026, 11, 15), trend.WindowEnd);
        Assert.Equal([10, 11], trend.Months.Where(m => m.IsInSelectedRange).Select(m => m.Month));
        Assert.Equal(11, Assert.Single(trend.Months, m => m.IsPartialMonth).Month);
        Assert.Equal(1200m, trend.Months.Sum(m => m.Revenue)); // değerler değiştirilmeden taşınır
    }

    [Fact]
    public void Build_KeepsOnlyMonthsTheDatabaseReturned_NoZeroFilledFakeMonths()
    {
        var trend = SalesTrendWindow.Build(new DateOnly(2024, 1, 1), new DateOnly(2024, 1, 31),
            [new MonthlySalesDto(2023, 12, 5, 50m, 5), new MonthlySalesDto(2024, 1, 6, 60m, 6)]);

        Assert.Equal(2, trend.Months.Count);   // veri 2023-12'de başlıyor: önceki 10 ay uydurulmaz
    }

    // ---------- Servis ----------

    [Fact]
    public async Task SalesTrend_QueriesTheWindow_NotOnlyTheSelection_AndPassesTheToken()
    {
        var repository = new FakeDashboardRepository();
        using var cts = new CancellationTokenSource();

        var trend = await Create(repository).GetSalesTrendAsync(Range(2026, 11, 1, 2026, 11, 30), cts.Token);

        Assert.Equal((new DateOnly(2025, 12, 1), new DateOnly(2026, 11, 30)), repository.LastRange);
        Assert.Equal(cts.Token, repository.LastToken);
        Assert.Equal(new DateOnly(2026, 11, 1), trend.SelectedStart);
    }

    [Theory]
    [InlineData("trend")]
    [InlineData("cities")]
    [InlineData("status")]
    [InlineData("products")]
    [InlineData("products-by-units")]
    public async Task NewEndpoints_RejectReversedRange_BeforeReachingTheRepository(string endpoint)
    {
        var repository = new FakeDashboardRepository();
        var service = Create(repository);
        var request = Range(2026, 5, 10, 2026, 5, 1);

        Func<Task> call = endpoint switch
        {
            "trend" => () => service.GetSalesTrendAsync(request, CancellationToken.None),
            "cities" => () => service.GetTopCitiesAsync(request, CancellationToken.None),
            "status" => () => service.GetOrderStatusDistributionAsync(request, CancellationToken.None),
            "products-by-units" => () => service.GetTopProductsByUnitsAsync(request, CancellationToken.None),
            _ => () => service.GetTopProductsAsync(request, CancellationToken.None),
        };

        var ex = await Assert.ThrowsAsync<RequestValidationException>(call);
        Assert.Equal(ValidationErrorCodes.DateOrder, Assert.Single(ex.Failures).Code);
        Assert.Equal(0, repository.Calls);
    }

    [Fact]
    public async Task NewEndpoints_RejectRangeOverTheLimit()
    {
        var repository = new FakeDashboardRepository();
        var request = new DateRangeRequest { StartDate = new DateOnly(2023, 1, 1), EndDate = new DateOnly(2023, 1, 1).AddDays(ValidationLimits.MaxRangeDays + 1) };

        var ex = await Assert.ThrowsAsync<RequestValidationException>(() => Create(repository).GetTopProductsByUnitsAsync(request, CancellationToken.None));

        Assert.Equal(ValidationErrorCodes.DateRangeTooLong, Assert.Single(ex.Failures).Code);
        Assert.Equal(0, repository.Calls);
    }

    [Fact]
    public async Task Coverage_IsReturnedAsIs()
    {
        var repository = new FakeDashboardRepository();

        var coverage = await Create(repository).GetDataCoverageAsync(CancellationToken.None);

        Assert.Equal(new DateOnly(2026, 11, 30), coverage.LastOrderDate);
        Assert.Equal(2_000_000, coverage.TotalOrders);
    }

    [Fact]
    public async Task DataSourceErrors_AreTranslated_ForNewEndpointsToo()
    {
        var repository = new FakeDashboardRepository { ThrowOnCall = new DataSourceTimeoutException(30, new Exception("gizli-ayrinti")) };

        await Assert.ThrowsAsync<AnalyticsTimeoutException>(
            () => Create(repository).GetTopCitiesAsync(Range(2025, 1, 1, 2025, 12, 31), CancellationToken.None));
    }
}
