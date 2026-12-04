using System.Net;
using System.Text.RegularExpressions;
using Xunit;

namespace ZoeNurAnalytics.Tests.WebUI;

/// <summary>
/// WebUI sayfaları gerçek HTTP ile (veritabanı ve API GEREKMEZ; API istemcisi sayaçlı test çifti ya da
/// ulaşılamayan adres). Yönlendirme, navigasyon, API bağlantı kontrolü, sahte veri yokluğu, CDN yokluğu.
/// </summary>
public class WebUiPageTests
{
    public static TheoryData<string, string, string> Pages => new()
    {
        { "/", "Genel Bakış", "dashboard" },
        { "/Dashboard", "Genel Bakış", "dashboard" },
        { "/Orders", "Sipariş Yönetimi", "orders" },
        { "/SalesIntelligence", "Satış Analitiği", "sales-intelligence" },
    };

    private static async Task<string> GetHtml(TestWebUiHost host, string url, HttpStatusCode expected = HttpStatusCode.OK)
    {
        var response = await host.Client.GetAsync(url);
        Assert.Equal(expected, response.StatusCode);
        return await response.Content.ReadAsStringAsync();
    }

    // ---------- Yönlendirme ve navigasyon ----------

    [Theory]
    [MemberData(nameof(Pages))]
    public async Task AnalyticsPages_Return200_WithTitleAndSingleActiveMenuItem(string url, string title, string navKey)
    {
        await using var host = await TestWebUiHost.StartAsync(apiClient: CountingSystemApiClient.Connected());

        var response = await host.Client.GetAsync(url);
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
        Assert.Contains($"<title>{title} · Zonurix Analytics</title>", html); // F7: marka (D83)
        Assert.Contains($"<h1 class=\"text-2xl font-bold text-on-surface tracking-tight\">{title}</h1>", html);

        // Menü iki yerde çizilir (masaüstü kenar çubuğu + mobil çekmece): aktif öğe her ikisinde de aynı ve tek.
        var active = Regex.Matches(html, "aria-current=\"page\" data-nav=\"([^\"]+)\"").Select(m => m.Groups[1].Value).ToList();
        Assert.Equal([navKey, navKey], active);
        Assert.Equal(6, Regex.Matches(html, "data-nav=\"").Count); // 3 öğe × 2
    }

    [Fact]
    public async Task UnknownRoute_Returns404()
    {
        await using var host = await TestWebUiHost.StartAsync(apiClient: CountingSystemApiClient.Connected());

        await GetHtml(host, "/Yok/Sayfa", HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task MenuLinks_PointToTheThreePages()
    {
        await using var host = await TestWebUiHost.StartAsync(apiClient: CountingSystemApiClient.Connected());

        var html = await GetHtml(host, "/");

        Assert.Contains("href=\"/\"", html);                  // Genel Bakış (varsayılan rota)
        Assert.Contains("href=\"/Orders\"", html);
        Assert.Contains("href=\"/SalesIntelligence\"", html);
        Assert.Contains("data-zn-drawer-open=\"zn-mobile-nav\" aria-controls=\"zn-mobile-nav\" aria-expanded=\"false\"", html);
        Assert.Contains("id=\"zn-mobile-nav\"", html);
        Assert.Contains("href=\"#main\"", html);             // İçeriğe geç
    }

    [Fact]
    public async Task ComponentCatalog_IsDevelopmentOnly()
    {
        await using (var dev = await TestWebUiHost.StartAsync("Development", CountingSystemApiClient.Connected()))
        {
            var html = await GetHtml(dev, "/Components");
            Assert.Contains("Bileşen Kataloğu", html);
        }

        await using var prod = await TestWebUiHost.StartAsync("Production", CountingSystemApiClient.Connected());
        await GetHtml(prod, "/Components", HttpStatusCode.NotFound);
    }

    // ---------- API bağlantı kontrolü (F0.3 korunuyor) ----------

    [Fact]
    public async Task ApiConnected_ShowsConnectedBadge_AndPingsOncePerRequest()
    {
        var api = CountingSystemApiClient.Connected();
        await using var host = await TestWebUiHost.StartAsync(apiClient: api);

        var html = await GetHtml(host, "/");

        Assert.Contains("data-api-status=\"Connected\"", html);
        Assert.Contains("Bağlı · 3 ms", html);
        Assert.Equal(1, api.Calls); // kenar çubuğu iki kez çizilse de ping bir kez
    }

    [Fact]
    public async Task ApiDown_PagesStillOpen_WithControlledMessage()
    {
        // Test çifti YOK: gerçek Typed HttpClient, dinleyicisi olmayan adrese gider.
        await using var host = await TestWebUiHost.StartAsync(apiBaseUrl: TestWebUiHost.UnreachableApi);

        var dashboard = await GetHtml(host, "/");
        var status = await GetHtml(host, "/Home");

        Assert.Contains("data-api-status=\"Unavailable\"", dashboard);
        Assert.Contains("Bağlı değil", dashboard);
        Assert.Contains("API&#x27;ye ulaşılamıyor. API çalışıyor mu?", status); // kesme işareti hâlâ kodlanır
        Assert.DoesNotContain("Exception", status);
    }

    [Fact]
    public async Task SystemStatusPage_KeepsApiStatusAttribute()
    {
        await using var host = await TestWebUiHost.StartAsync(apiClient: CountingSystemApiClient.Connected());

        var html = await GetHtml(host, "/Home");

        Assert.Contains("<h1 class=\"text-2xl font-bold text-on-surface tracking-tight\">Sistem Durumu</h1>", html);
        Assert.Contains("role=\"status\" data-api-status=\"Connected\"", html);
    }

    // ---------- Sahte veri yok · CDN yok · şablon kalıntısı yok ----------

    [Theory]
    // F7: Genel Bakış artık canlı veri gösterir → DashboardPageTests. Kalan iskelet sayfalar:
    [InlineData("/Orders", "F8")]
    [InlineData("/SalesIntelligence", "F9")]
    public async Task Pages_ShowNoAnalyticValues_OnlyPendingStates(string url, string phase)
    {
        await using var host = await TestWebUiHost.StartAsync(apiClient: CountingSystemApiClient.Connected());

        var html = await GetHtml(host, url);

        Assert.DoesNotContain("data-kpi-state=\"Ready\"", html);
        Assert.DoesNotContain("<canvas", html);
        Assert.DoesNotContain("<tbody", html);                 // satır yok
        Assert.Contains($"Bu bölüm {phase} aşamasında canlı API verisine bağlanacak.", html);
        Assert.Contains("Yakında", html);
        foreach (var fake in new[] { "CANLI VERİ AKIŞI", "Hakan Yılmaz", "Big Data Engine", "Son güncelleme", "2.450.000" })
        {
            Assert.DoesNotContain(fake, html);
        }
        Assert.DoesNotMatch(@"₺\s?\d", html);   // tutar yok (lejanttaki "₺ Milyon" birim etiketidir)
        Assert.DoesNotMatch(@"%\s?\d", html);   // oran yok
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/Orders")]
    [InlineData("/SalesIntelligence")]
    [InlineData("/Home")]
    public async Task Pages_LoadOnlyLocalAssets_NoBootstrapOrJquery(string url)
    {
        await using var host = await TestWebUiHost.StartAsync(apiClient: CountingSystemApiClient.Connected());

        var html = await GetHtml(host, url);

        Assert.DoesNotMatch("(src|href)=\"(https?:)?//", html);  // CDN ya da dış kaynak yok
        Assert.DoesNotContain("bootstrap", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("jquery", html, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("/css/app.css?v=", html);
        Assert.Contains("/js/app.js?v=", html);
        Assert.Contains("<html lang=\"tr\">", html);
    }

    [Fact]
    public async Task ChartPages_LoadLocalChartJs_OtherPagesDoNot()
    {
        await using var host = await TestWebUiHost.StartAsync(apiClient: CountingSystemApiClient.Connected());

        Assert.Contains("/lib/chartjs/chart.umd.min.js?v=", await GetHtml(host, "/"));
        Assert.Contains("/js/charts/chart-setup.js?v=", await GetHtml(host, "/SalesIntelligence"));
        Assert.DoesNotContain("chart.umd.min.js", await GetHtml(host, "/Orders"));
    }

    [Theory]
    [InlineData("/css/app.css", "text/css")]
    [InlineData("/js/app.js", "text/javascript")]
    [InlineData("/js/charts/chart-setup.js", "text/javascript")]
    [InlineData("/lib/chartjs/chart.umd.min.js", "text/javascript")]
    [InlineData("/lib/fonts/plus-jakarta-sans/PlusJakartaSans-Variable.ttf", "application/x-font-ttf")] // ASP.NET Core'un TTF eşlemesi
    [InlineData("/lib/fonts/material-symbols/MaterialSymbolsOutlined-Variable.woff2", "font/woff2")]
    public async Task LocalAssets_AreServed(string url, string contentType)
    {
        await using var host = await TestWebUiHost.StartAsync(apiClient: CountingSystemApiClient.Connected());

        var response = await host.Client.GetAsync(url);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(contentType, response.Content.Headers.ContentType?.MediaType);
    }

    [Theory]
    [InlineData("/lib/bootstrap/dist/css/bootstrap.min.css")]
    [InlineData("/lib/jquery/dist/jquery.min.js")]
    [InlineData("/Home/Privacy")]
    public async Task TemplateLeftovers_AreGone(string url)
    {
        await using var host = await TestWebUiHost.StartAsync(apiClient: CountingSystemApiClient.Connected());

        Assert.Equal(HttpStatusCode.NotFound, (await host.Client.GetAsync(url)).StatusCode);
    }

    [Fact]
    public async Task ErrorPage_ShowsNoTechnicalDetails()
    {
        await using var host = await TestWebUiHost.StartAsync(apiClient: CountingSystemApiClient.Connected());

        var html = await GetHtml(host, "/Home/Error");

        Assert.Contains("Bir hata oluştu", html);
        Assert.DoesNotContain("Development Mode", html);
        Assert.DoesNotContain("ASPNETCORE_ENVIRONMENT", html);
    }
}
