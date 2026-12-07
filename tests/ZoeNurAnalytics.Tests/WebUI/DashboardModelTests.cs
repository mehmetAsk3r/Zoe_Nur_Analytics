using System.Net;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using ZoeNurAnalytics.Business.Validation;
using ZoeNurAnalytics.Entity.Dashboard;
using ZoeNurAnalytics.WebUI.Models.Components;
using ZoeNurAnalytics.WebUI.Models.Dashboard;
using ZoeNurAnalytics.WebUI.Services.Api;

namespace ZoeNurAnalytics.Tests.WebUI;

/// <summary>F7 birim testleri: global tarih filtresi (D81), yüzde değişim, bileşen durumları, API istemcisi durum eşlemesi.</summary>
public class DashboardModelTests
{
    private static readonly DataCoverageDto Coverage = new(new DateOnly(2023, 12, 1), new DateOnly(2026, 11, 30), 2_000_000);

    // ---------- Tarih filtresi ----------

    [Fact]
    public void MaxRangeDays_IsTheSameAsTheBusinessLimit()
    {
        Assert.Equal(ValidationLimits.MaxRangeDays, DashboardDateFilter.MaxRangeDays);
    }

    [Theory]
    [InlineData(null, "2026-01-01")]     // varsayılan YTD
    [InlineData("YTD", "2026-01-01")]    // büyük/küçük harf duyarsız
    [InlineData("bilinmeyen", "2026-01-01")]
    public void UnknownOrMissingPreset_FallsBackToYtd(string? key, string start)
    {
        var range = DashboardDateFilter.Resolve(key, null, null, Coverage);

        Assert.Equal(DateRangePreset.YearToDate, range.Preset);
        Assert.Equal(DateOnly.Parse(start), range.Start);
        Assert.Equal(new DateOnly(2026, 11, 30), range.End);
    }

    [Fact]
    public void Today_IsTheDataDate_AndSaysSo()
    {
        var range = DashboardDateFilter.Resolve("today", null, null, Coverage);

        Assert.Equal((new DateOnly(2026, 11, 30), new DateOnly(2026, 11, 30)), (range.Start!.Value, range.End!.Value));
        Assert.Equal(1, range.Days);
        Assert.Contains(range.Notices, n => n.Contains("takvimin bugünü değil") && n.Contains("30.11.2026"));
    }

    [Fact]
    public void Presets_WithoutCoverage_AreNotGuessed()
    {
        var range = DashboardDateFilter.Resolve("30d", null, null, coverage: null);

        Assert.False(range.IsValid);
        Assert.StartsWith("Veri setinin kapsamı", range.Error);
    }

    [Fact]
    public void Preset_ReachingBeforeTheData_IsNotTrimmed_ButExplained()
    {
        var young = new DataCoverageDto(new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30), 10);

        var range = DashboardDateFilter.Resolve("90d", null, null, young);

        Assert.Equal(new DateOnly(2026, 9, 2), range.Start);                 // aynı uzunlukta kalır
        Assert.Contains(range.Notices, n => n.Contains("02.09.2026 – 31.10.2026 kısmında veri yok"));
    }

    [Fact]
    public void CustomRange_IsKeptExactly_AndPartialCoverageIsExplained()
    {
        var range = DashboardDateFilter.Resolve("custom", new DateOnly(2026, 11, 15), new DateOnly(2026, 12, 15), Coverage);

        Assert.True(range.IsValid);
        Assert.Equal((new DateOnly(2026, 11, 15), new DateOnly(2026, 12, 15)), (range.Start!.Value, range.End!.Value));
        Assert.Contains(range.Notices, n => n.Contains("yalnız 15.11.2026 – 30.11.2026 kısmında veri var"));
    }

    [Fact]
    public void CustomRange_WithoutCoverage_StillWorks_WithoutCoverageNotes()
    {
        var range = DashboardDateFilter.Resolve(null, new DateOnly(2025, 1, 1), new DateOnly(2025, 12, 31), coverage: null);

        Assert.Equal(DateRangePreset.Custom, range.Preset);  // range yok, tarihler var → özel aralık
        Assert.True(range.IsValid);
        Assert.Empty(range.Notices);
    }

    [Theory]
    [InlineData(1100, true)]
    [InlineData(1101, false)]
    public void CustomRange_LimitMatchesTheApi(int days, bool valid)
    {
        var start = new DateOnly(2023, 12, 1);

        Assert.Equal(valid, DashboardDateFilter.Resolve("custom", start, start.AddDays(days), Coverage).IsValid);
    }

    [Theory]
    [InlineData("30d", "2026-10-02", "2026-10-31")]
    [InlineData("ytd", "2025-02-01", "2025-12-31")]
    [InlineData("365d", "2024-12-01", "2025-11-30")]
    public void PreviousPeriod_IsTheEqualLengthPeriodRightBefore(string key, string start, string end)
    {
        var range = DashboardDateFilter.Resolve(key, null, null, Coverage);

        var previous = DashboardDateFilter.PreviousPeriod(range, Coverage);

        Assert.Equal((DateOnly.Parse(start), DateOnly.Parse(end)), previous);
        Assert.Equal(range.Days, previous!.Value.End.DayNumber - previous.Value.Start.DayNumber + 1);
    }

    [Theory]
    [InlineData("all")]   // önceki dönem veri başlangıcından önce
    public void PreviousPeriod_IsNull_WhenItLeavesTheCoverage(string key)
    {
        var range = DashboardDateFilter.Resolve(key, null, null, Coverage);

        Assert.Null(DashboardDateFilter.PreviousPeriod(range, Coverage));
    }

    [Fact]
    public void DaysWithinCoverage_CountsOnlyDaysThatCanHaveData()
    {
        var range = DashboardDateFilter.Resolve("custom", new DateOnly(2026, 11, 21), new DateOnly(2026, 12, 31), Coverage);

        Assert.Equal(10, DashboardDateFilter.DaysWithinCoverage(range, Coverage));
        Assert.Equal(0, DashboardDateFilter.DaysWithinCoverage(
            DashboardDateFilter.Resolve("custom", new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 31), Coverage), Coverage));
    }

    // ---------- Finansal sunum aritmetiği ----------

    [Theory]
    [InlineData(1000, 800, "+%25,0", "arrow_upward")]
    [InlineData(800, 1000, "−%20,0", "arrow_downward")]
    [InlineData(500, 500, "%0,0", "trending_flat")]
    [InlineData(1, 3, "−%66,7", "arrow_downward")]       // AwayFromZero
    public void Change_IsComputedAgainstTheRealPreviousValue(decimal current, decimal previous, string text, string icon)
    {
        var (t, i, title) = DashboardViewModelFactory.Change(current, previous, (new DateOnly(2025, 1, 1), new DateOnly(2025, 1, 31)));

        Assert.Equal(text, t);
        Assert.Equal(icon, i);
        Assert.Contains("01.01.2025 – 31.01.2025", title);
    }

    [Fact]
    public void Change_IsNotInvented_WithoutAComparablePreviousValue()
    {
        var period = (new DateOnly(2025, 1, 1), new DateOnly(2025, 1, 31));

        Assert.Equal((null, null, null), DashboardViewModelFactory.Change(10, 0, period));       // ÷0
        Assert.Equal((null, null, null), DashboardViewModelFactory.Change(10, null, period));    // alınamadı
        Assert.Equal((null, null, null), DashboardViewModelFactory.Change(10, 5, null));         // dönem kapsam dışı
    }

    [Theory]
    [InlineData(100, 100, 100)]
    [InlineData(50, 100, 50)]
    [InlineData(1, 1000, 2)]     // görünür alt sınır
    [InlineData(0, 100, 0)]      // gerçek sıfır çubuk çizmez
    public void BarPercent_IsRelativeToTheLargest(decimal value, decimal max, int expected)
    {
        Assert.Equal(expected, DashboardViewModelFactory.BarPercent(value, max));
    }

    [Theory]
    [InlineData(1234567.5, "₺1.234.568")]
    [InlineData(0, "₺0")]
    public void Currency_IsTurkishFormatted(decimal value, string expected)
    {
        Assert.Equal(expected, TrFormat.Currency(value));
    }

    [Fact]
    public void Build_WithInvalidFilter_ShowsErrorEverywhere_AndNoValues()
    {
        var range = DashboardDateFilter.Resolve("custom", new DateOnly(2026, 5, 10), new DateOnly(2026, 5, 1), Coverage);

        var page = DashboardViewModelFactory.Build(new DashboardData(range, ApiResult<DataCoverageDto>.Ok(Coverage)));

        Assert.All(page.Kpis, k => { Assert.Equal(ComponentState.Error, k.State); Assert.Null(k.Value); });
        Assert.Equal(ComponentState.Error, page.Trend.State);
        Assert.Null(page.Trend.ConfigJson);
        Assert.Equal("Bitiş tarihi başlangıç tarihinden önce olamaz.", page.Notice.Error);
    }

    [Fact]
    public void Build_WithoutCoverage_ShowsUnavailable_NotError()
    {
        var coverage = ApiResult<DataCoverageDto>.Fail(ApiResultStatus.Unavailable, "API'ye ulaşılamıyor.");
        var range = DashboardDateFilter.Resolve("ytd", null, null, null);

        var page = DashboardViewModelFactory.Build(new DashboardData(range, coverage));

        Assert.All(page.Kpis, k => Assert.Equal(ComponentState.Unavailable, k.State));
        Assert.Equal(ComponentState.Unavailable, page.Products.State);
        Assert.Equal(ComponentState.Unavailable, page.ProductsByUnits.State);
        Assert.Null(page.Notice.CoverageText);
    }

    // ---------- API istemcisi: durum eşlemesi ----------

    private sealed class StubHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond) : HttpMessageHandler
    {
        public List<string> Paths { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Paths.Add(request.RequestUri!.PathAndQuery);
            return respond(request, cancellationToken);
        }
    }

    private static (DashboardApiClient Client, StubHandler Handler) Client(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond, TimeSpan? timeout = null)
    {
        var handler = new StubHandler(respond);
        var http = new HttpClient(handler) { BaseAddress = new Uri("https://api.test/"), Timeout = timeout ?? TimeSpan.FromSeconds(5) };
        return (new DashboardApiClient(http, NullLogger<DashboardApiClient>.Instance), handler);
    }

    private static Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> Respond(HttpStatusCode code, string body = "{}") =>
        (_, _) => Task.FromResult(new HttpResponseMessage(code) { Content = new StringContent(body, Encoding.UTF8, "application/json") });

    [Fact]
    public async Task ApiClient_Success_ReadsCamelCaseJson_AndSendsInvariantDates()
    {
        var (client, handler) = Client(Respond(HttpStatusCode.OK,
            "{\"totalOrders\":10,\"revenue\":1234.50,\"customerCount\":5,\"revenueOrders\":8,\"averageBasket\":154.31}"));

        var result = await client.GetKpisAsync(new DateOnly(2025, 1, 1), new DateOnly(2025, 12, 31), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(1234.50m, result.Value!.Revenue);
        Assert.Equal("/api/dashboard/kpis?startDate=2025-01-01&endDate=2025-12-31", Assert.Single(handler.Paths));
    }

    [Theory]
    [InlineData(HttpStatusCode.ServiceUnavailable, ApiResultStatus.Unavailable)]
    [InlineData(HttpStatusCode.GatewayTimeout, ApiResultStatus.Timeout)]
    [InlineData(HttpStatusCode.InternalServerError, ApiResultStatus.Error)]
    [InlineData(HttpStatusCode.NotFound, ApiResultStatus.Error)]
    public async Task ApiClient_MapsHttpStatus_ToComponentState(HttpStatusCode code, ApiResultStatus expected)
    {
        var (client, _) = Client(Respond(code, "{\"detail\":\"gizli-ayrinti\"}"));

        var result = await client.GetTopCitiesAsync(new DateOnly(2025, 1, 1), new DateOnly(2025, 12, 31), CancellationToken.None);

        Assert.Equal(expected, result.Status);
        Assert.Null(result.Value);
        Assert.DoesNotContain("gizli-ayrinti", result.Message);
    }

    [Fact]
    public async Task ApiClient_BadRequest_CarriesOnlyTheValidationMessages()
    {
        var (client, _) = Client(Respond(HttpStatusCode.BadRequest,
            "{\"title\":\"x\",\"detail\":\"gizli-ayrinti\",\"errors\":{\"DateRange\":[\"Bitiş tarihi başlangıç tarihinden önce olamaz.\"]}}"));

        var result = await client.GetTopProductsAsync(new DateOnly(2025, 2, 1), new DateOnly(2025, 1, 1), CancellationToken.None);

        Assert.Equal(ApiResultStatus.BadRequest, result.Status);
        Assert.Equal("Bitiş tarihi başlangıç tarihinden önce olamaz.", result.Message);
    }

    [Fact]
    public async Task ApiClient_ConnectionRefused_IsUnavailable()
    {
        var (client, _) = Client((_, _) => throw new HttpRequestException("bağlantı reddedildi"));

        var result = await client.GetDataCoverageAsync(CancellationToken.None);

        Assert.Equal(ApiResultStatus.Unavailable, result.Status);
    }

    [Fact]
    public async Task ApiClient_HttpClientTimeout_IsTimeout()
    {
        var (client, _) = Client(async (_, ct) => { await Task.Delay(Timeout.Infinite, ct); return new HttpResponseMessage(); },
            TimeSpan.FromMilliseconds(100));

        var result = await client.GetSalesTrendAsync(new DateOnly(2025, 1, 1), new DateOnly(2025, 12, 31), CancellationToken.None);

        Assert.Equal(ApiResultStatus.Timeout, result.Status);
    }

    [Fact]
    public async Task ApiClient_CallerCancellation_IsNotSwallowed()
    {
        var (client, _) = Client(async (_, ct) => { await Task.Delay(Timeout.Infinite, ct); return new HttpResponseMessage(); });
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => client.GetOrderStatusDistributionAsync(new DateOnly(2025, 1, 1), new DateOnly(2025, 12, 31), cts.Token));
    }

    [Theory]
    [InlineData("not-json")]
    [InlineData("null")]
    public async Task ApiClient_UnreadableBody_IsError(string body)
    {
        var (client, _) = Client(Respond(HttpStatusCode.OK, body));

        var result = await client.GetDataCoverageAsync(CancellationToken.None);

        Assert.Equal(ApiResultStatus.Error, result.Status);
    }
}
