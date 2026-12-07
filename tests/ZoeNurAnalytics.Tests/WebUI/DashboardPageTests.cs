using System.Net;
using System.Text.RegularExpressions;
using Xunit;
using ZoeNurAnalytics.Entity.Dashboard;
using ZoeNurAnalytics.Entity.Orders;
using ZoeNurAnalytics.Entity.SalesIntelligence;
using ZoeNurAnalytics.WebUI.Services.Api;

namespace ZoeNurAnalytics.Tests.WebUI;

/// <summary>
/// F7 Genel Bakış — gerçek Kestrel + gerçek Razor; veri <see cref="FakeDashboardApiClient"/>'tan (API/DB gerekmez),
/// "API kapalı" senaryosunda gerçek Typed HttpClient ulaşılamayan adrese gider.
/// Doğrulanan: veri akışı (tek filtre → bütün uçlar), bileşen durumları, gerçek sıfır, kodlama (XSS), marka.
/// </summary>
public class DashboardPageTests
{
    private static async Task<string> Get(FakeDashboardApiClient? api, string url)
    {
        await using var host = await TestWebUiHost.StartAsync(
            apiClient: CountingSystemApiClient.Connected(), dashboardApiClient: api);
        var response = await host.Client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadAsStringAsync();
    }

    private static int Count(string html, string text) => Regex.Matches(html, Regex.Escape(text)).Count;

    private static readonly string[] ReportEndpoints = ["kpis", "repeat", "trend", "categories", "cities", "status", "products", "products-by-units"];

    // ---------- Veri akışı ----------

    [Fact]
    public async Task LiveData_RendersEverySection_FromTheApi()
    {
        var api = new FakeDashboardApiClient
        {
            // Önceki dönem (2025-02-01 – 2025-12-31) 800 sipariş → cari 1.000: +%25,0
            Kpis = (start, _) => ApiResult<DashboardKpiDto>.Ok(start.Year == 2026
                ? new DashboardKpiDto(1_000, 250_000.50m, 800, 900, 277.78m)
                : new DashboardKpiDto(800, 200_000m, 700, 720, 277.78m)),
        };

        var html = await Get(api, "/");

        Assert.Equal(4, Count(html, "data-kpi-state=\"Ready\""));
        Assert.Contains("1.000", html);                               // Toplam Sipariş
        Assert.Contains("&#x2B;%25,0", html);                         // gerçek önceki dönemle değişim (Razor "+" işaretini kodlar)
        Assert.Contains("Önceki eşit döneme (01.02.2025 – 31.12.2025) göre artış", html);
        Assert.Contains("750 sipariş", html);                         // teslim edilen (durum dağılımından)
        Assert.Contains("%25,00 (200)", html);                        // tekrar alışveriş oranı
        Assert.Contains("id=\"dashboard-trend\" data-zn-chart=", html);
        Assert.Contains("id=\"dashboard-status\" data-zn-chart=", html);
        Assert.Contains("1. Elektronik", html);
        Assert.Contains(">İstanbul</p>", html);
        Assert.Contains("ZN-ELK-0007", html);
        Assert.Contains("ZN-ELK-0008", html);
        Assert.Contains("Sentetik veri seti: 30.11.2026 tarihine kadar.", html);
        Assert.Contains("&quot;Bugün&quot; = 30.11.2026 (veri tarihi)", html);
    }

    [Fact]
    public async Task DefaultFilter_IsYtd_AndEveryEndpointIsCalledOnce_WithTheSameRange()
    {
        var api = new FakeDashboardApiClient();

        await Get(api, "/");

        var ytd = (new DateOnly(2026, 1, 1), new DateOnly(2026, 11, 30));
        Assert.Single(api.Calls, c => c.Endpoint == "coverage");
        foreach (var endpoint in ReportEndpoints)
        {
            Assert.Contains(api.Calls, c => c.Endpoint == endpoint && (c.Start, c.End) == ytd);
        }
        foreach (var endpoint in ReportEndpoints.Where(e => e != "kpis"))
        {
            Assert.Single(api.Calls, c => c.Endpoint == endpoint); // tekrar eden HTTP çağrısı yok
        }
        // KPI: cari + önceki eşit dönem (farklı tarihler, ayrı sorgu)
        Assert.Equal(2, api.Calls.Count(c => c.Endpoint == "kpis"));
        Assert.Contains(api.Calls, c => c.Endpoint == "kpis" && (c.Start, c.End) == (new DateOnly(2025, 2, 1), new DateOnly(2025, 12, 31)));
    }

    [Theory]
    [InlineData("today", "2026-11-30", "2026-11-30")]
    [InlineData("7d", "2026-11-24", "2026-11-30")]
    [InlineData("30d", "2026-11-01", "2026-11-30")]
    [InlineData("90d", "2026-09-02", "2026-11-30")]
    [InlineData("365d", "2025-12-01", "2026-11-30")]
    [InlineData("ytd", "2026-01-01", "2026-11-30")]
    [InlineData("all", "2023-12-01", "2026-11-30")]
    public async Task Presets_AreRelativeToTheDataEndDate_AndSharedByAllComponents(string key, string start, string end)
    {
        var api = new FakeDashboardApiClient();

        var html = await Get(api, "/?range=" + key);

        var expected = (DateOnly.Parse(start), DateOnly.Parse(end));
        foreach (var endpoint in ReportEndpoints)
        {
            Assert.Contains(api.Calls, c => c.Endpoint == endpoint && (c.Start, c.End) == expected);
        }
        Assert.Matches($"aria-current=\"true\"[^>]*href=\"/\\?range={key}\"", html); // aktif sekme
    }

    [Fact]
    public async Task AllData_HasNoPreviousPeriod_SoNoChangeIsInvented()
    {
        var api = new FakeDashboardApiClient();

        var html = await Get(api, "/?range=all");

        Assert.Single(api.Calls, c => c.Endpoint == "kpis");
        Assert.Contains("Önceki eşit dönem veri kapsamının dışında kaldığı için değişim oranı gösterilmiyor.", html);
        Assert.DoesNotContain("arrow_upward", html);
        Assert.DoesNotContain("arrow_downward", html);
    }

    [Fact]
    public async Task CustomRange_IsNeverChanged_AndOutOfCoverageIsExplained()
    {
        var api = new FakeDashboardApiClient
        {
            Kpis = (_, _) => ApiResult<DashboardKpiDto>.Ok(new(0, 0m, 0, 0, null)),
            Categories = ApiResult<IReadOnlyList<TopCategoryDto>>.Ok([]),
        };

        var html = await Get(api, "/?range=custom&start=2026-12-01&end=2026-12-31");

        Assert.All(api.Calls.Where(c => c.Endpoint != "coverage"),
            c => Assert.Equal((new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31)), (c.Start, c.End)));
        Assert.Contains("tamamen dışında", html);
        Assert.Contains("tarihleriniz değiştirilmedi", html);
        Assert.Contains("value=\"2026-12-01\"", html);
        Assert.Contains("value=\"2026-12-31\"", html);
    }

    [Theory]
    [InlineData("/?range=custom&start=2026-05-10&end=2026-05-01", "Bitiş tarihi başlangıç tarihinden önce olamaz.")]
    [InlineData("/?range=custom&start=2020-01-01&end=2026-01-01", "Tarih aralığı en fazla 1.100 gün olabilir.")]
    [InlineData("/?range=custom&start=2026-05-10", "Özel aralık için başlangıç ve bitiş tarihi seçin.")]
    public async Task InvalidCustomRange_ShowsTheReason_AndCallsNoReportEndpoint(string url, string message)
    {
        var api = new FakeDashboardApiClient();

        var html = await Get(api, url);

        Assert.Contains(message, html);
        Assert.All(api.Calls, c => Assert.Equal("coverage", c.Endpoint));
        Assert.DoesNotContain("data-kpi-state=\"Ready\"", html);
        Assert.DoesNotContain("<canvas", html);
    }

    [Fact]
    public async Task MalformedDate_DoesNotCrashThePage()
    {
        var api = new FakeDashboardApiClient();

        var html = await Get(api, "/?range=custom&start=abc&end=2026-01-01");

        Assert.Contains("Özel aralık için başlangıç ve bitiş tarihi seçin.", html);
    }

    // ---------- Bileşen durumları ----------

    [Fact]
    public async Task ApiDown_PageStillOpens_EverySectionSaysUnavailable_NoValues()
    {
        // Test çifti YOK: gerçek DashboardApiClient, dinleyicisi olmayan adres.
        var html = await Get(null, "/");

        Assert.Equal(4, Count(html, "data-kpi-state=\"Unavailable\""));
        Assert.Equal(6, Count(html, "data-zn-section data-state=\"Unavailable\""));   // trend · kategori · il · durum · ciro ürün · adet ürün
        Assert.Contains("Veri setinin kapsamı alınamadı", html);
        Assert.DoesNotContain("<canvas", html);
        Assert.DoesNotMatch(@"₺\s?\d", html);
        Assert.DoesNotContain("Exception", html);
    }

    [Fact]
    public async Task Timeout_IsShownAsItsOwnState()
    {
        var api = FakeDashboardApiClient.AllFailing(ApiResultStatus.Timeout, "Sorgu zamanında tamamlanmadı.");

        var html = await Get(api, "/");

        Assert.Equal(4, Count(html, "data-kpi-state=\"Timeout\""));
        Assert.Equal(6, Count(html, "data-zn-section data-state=\"Timeout\""));
        Assert.Contains("hourglass_disabled", html);
        Assert.DoesNotMatch(@"₺\s?\d", html);
    }

    [Fact]
    public async Task OneFailingEndpoint_DoesNotHideTheOthers()
    {
        var api = new FakeDashboardApiClient
        {
            Cities = ApiResult<IReadOnlyList<TopCityDto>>.Fail(ApiResultStatus.Error, "Sunucu beklenmeyen bir yanıt verdi (HTTP 500)."),
        };

        var html = await Get(api, "/");

        Assert.Equal(4, Count(html, "data-kpi-state=\"Ready\""));
        Assert.Contains("data-state=\"Error\"", html);
        Assert.Contains("HTTP 500", html);
        Assert.Contains("1. Elektronik", html);
        Assert.DoesNotContain(">İstanbul</p>", html);
    }

    [Fact]
    public async Task RealZero_IsShownAsZero_UndefinedAverage_IsEmpty_NotInvented()
    {
        var api = new FakeDashboardApiClient
        {
            Kpis = (_, _) => ApiResult<DashboardKpiDto>.Ok(new(0, 0m, 0, 0, null)),
            RepeatRate = ApiResult<RepeatCustomerRateDto>.Ok(new(0, 0, null)),
            Trend = (s, e) => ApiResult<MonthlySalesTrendDto>.Ok(new(s, e, s, e, [])),
            Categories = ApiResult<IReadOnlyList<TopCategoryDto>>.Ok([]),
            Cities = ApiResult<IReadOnlyList<TopCityDto>>.Ok([]),
            Status = ApiResult<IReadOnlyList<OrderStatusShareDto>>.Ok(
                Enum.GetValues<OrderStatus>().Select(s => new OrderStatusShareDto(s, 0, null)).ToList()),
            Products = ApiResult<IReadOnlyList<TopProductDto>>.Ok([]),
            ProductsByUnits = ApiResult<IReadOnlyList<TopProductByUnitsDto>>.Ok([]),
        };

        var html = await Get(api, "/?range=today");

        Assert.Equal(3, Count(html, "data-kpi-state=\"Ready\""));     // 0 sipariş · ₺0 · 0 müşteri = gerçek sıfır
        Assert.Equal(1, Count(html, "data-kpi-state=\"Empty\""));     // ortalama sepet tanımsız
        Assert.Contains("ortalama sepet tanımsız", html);
        Assert.Equal(6, Count(html, "data-zn-section data-state=\"Empty\""));
        Assert.DoesNotContain("<canvas", html);
    }

    [Fact]
    public async Task ServerRender_IsNeverBusy_AndEverySectionHasTheLoadingLayer()
    {
        var html = await Get(new FakeDashboardApiClient(), "/");

        Assert.Equal(10, Count(html, "data-zn-loading-overlay"));     // 4 KPI + trend + kategori + il + durum + ciro ürün + adet ürün
        Assert.DoesNotContain("aria-busy=\"true\"", html);
        Assert.Contains("data-zn-filter-form", html);
    }

    // ---------- Güvenlik: kodlama ----------

    [Fact]
    public async Task ApiText_AndChartJson_AreHtmlEncoded()
    {
        var api = new FakeDashboardApiClient
        {
            Categories = ApiResult<IReadOnlyList<TopCategoryDto>>.Ok([new(1, "<script>alert(1)</script>", 10m, 1, 1)]),
            Products = ApiResult<IReadOnlyList<TopProductDto>>.Ok([new(1, "\"><img src=x onerror=alert(2)>", "Ürün'", "K", 1, 10m, 100m)]),
        };

        var html = await Get(api, "/");

        Assert.DoesNotContain("<script>alert(1)</script>", html);
        Assert.Contains("&lt;script&gt;alert(1)&lt;/script&gt;", html);
        Assert.DoesNotContain("<img src=x", html);
        Assert.Contains("&quot;&gt;&lt;img src=x onerror=alert(2)&gt;", html);
        Assert.Contains("data-zn-chart=\"{&quot;type&quot;:&quot;bar&quot;", html);   // JSON öznitelikte kodlu
        Assert.DoesNotContain("Html.Raw", html);
    }

    // ---------- Marka ----------

    [Theory]
    [InlineData("/")]
    [InlineData("/Orders")]
    [InlineData("/SalesIntelligence")]
    [InlineData("/Home")]
    public async Task Brand_IsZonurix_OnEveryPage_OldNamesAreNotVisible(string url)
    {
        var html = await Get(new FakeDashboardApiClient(), url);

        Assert.Contains("· Zonurix Analytics</title>", html);
        Assert.Matches("data-brand=\"topnav\"[^>]*>Zonurix Analytics</a>", html);
        Assert.Contains("Intelligence Through Data", html);
        Assert.Contains("E-Commerce Analytics Platform", html);
        Assert.DoesNotContain("SalesPulse", html);
        Assert.DoesNotContain("ZoeNur Analytics", html);
        Assert.DoesNotContain("FROM DATA TO DECISIONS", html);
    }
}
