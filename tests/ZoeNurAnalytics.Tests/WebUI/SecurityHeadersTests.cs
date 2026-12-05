using System.Net;
using System.Text.RegularExpressions;
using Xunit;
using ZoeNurAnalytics.WebUI.Security;

namespace ZoeNurAnalytics.Tests.WebUI;

/// <summary>
/// F8.2-B · CSP + clickjacking (docs/security.md S6). Gerçek WebUI (Kestrel + Razor). Politika mevcut ön yüzle uyumlu olmalı:
/// sayfadaki her satır içi betik başlıktaki nonce'u taşır, olay özniteliği ve &lt;style&gt; bloğu yoktur, style özniteliği yalnız
/// sunucunun yazdığı çubuk genişliğidir.
/// </summary>
public class SecurityHeadersTests
{
    private static async Task<TestWebUiHost> StartWithData(string environment = "Production") =>
        await TestWebUiHost.StartAsync(environment, apiClient: CountingSystemApiClient.Connected(), dashboardApiClient: new FakeDashboardApiClient());

    private static string Csp(HttpResponseMessage response) =>
        Assert.Single(response.Headers.GetValues(SecurityHeaders.ContentSecurityPolicy));

    private static string Directive(string csp, string name) =>
        csp.Split(';', StringSplitOptions.TrimEntries).Single(d => d.StartsWith(name + " ", StringComparison.Ordinal));

    private static string NonceOf(string csp) => Regex.Match(Directive(csp, "script-src"), "'nonce-([^']+)'").Groups[1].Value;

    [Theory]
    [InlineData("/")]
    [InlineData("/Orders")]
    [InlineData("/SalesIntelligence")]
    [InlineData("/Home")]
    [InlineData("/Home/Error")]
    [InlineData("/css/app.css")]
    [InlineData("/yok-boyle-bir-sayfa")]
    public async Task EveryResponse_CarriesCspAndFrameProtection(string url)
    {
        await using var host = await StartWithData();

        var response = await host.Client.GetAsync(url);
        var csp = Csp(response);

        Assert.Equal("DENY", Assert.Single(response.Headers.GetValues(SecurityHeaders.FrameOptions)));
        Assert.Equal("frame-ancestors 'none'", Directive(csp, "frame-ancestors"));
        Assert.Equal("default-src 'self'", Directive(csp, "default-src"));
        Assert.Equal("object-src 'none'", Directive(csp, "object-src"));
        Assert.Equal("base-uri 'self'", Directive(csp, "base-uri"));
        Assert.Equal("form-action 'self'", Directive(csp, "form-action"));
        Assert.Equal("style-src 'self'", Directive(csp, "style-src"));          // <style> blokları yasak
        Assert.Equal("connect-src 'self'", Directive(csp, "connect-src"));      // Production: WebSocket yok
        Assert.Matches(@"^script-src 'self' 'nonce-[A-Za-z0-9+/]{22}==' *$", Directive(csp, "script-src"));
        Assert.DoesNotContain("unsafe-eval", csp);
        Assert.DoesNotContain("unsafe-inline", Directive(csp, "script-src"));
        Assert.DoesNotContain("*", csp);                                         // joker kaynak yok (Production)
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/Orders")]
    [InlineData("/SalesIntelligence")]
    [InlineData("/Home")]
    public async Task Pages_AreCompatibleWithThePolicy_InlineScriptCarriesTheNonce(string url)
    {
        await using var host = await StartWithData();

        var response = await host.Client.GetAsync(url);
        var nonce = NonceOf(Csp(response));
        var html = await response.Content.ReadAsStringAsync();

        // Öznitelik değerini tarayıcının gördüğü hâle çöz (Razor '+' → '&#x2B;' yazar; CSP karşılaştırması çözülmüş değerle yapılır).
        var scripts = Regex.Matches(html, "<script(?<attrs>[^>]*)>").Select(m => WebUtility.HtmlDecode(m.Groups["attrs"].Value)).ToList();
        Assert.NotEmpty(scripts);
        foreach (var attrs in scripts)
        {
            var src = Regex.Match(attrs, "\\bsrc=\"([^\"]+)\"");
            if (src.Success)
            {
                Assert.StartsWith("/", src.Groups[1].Value);                    // yerel dosya ('self')
                Assert.False(src.Groups[1].Value.StartsWith("//", StringComparison.Ordinal));
            }
            else
            {
                Assert.Contains($"nonce=\"{nonce}\"", attrs);                    // satır içi betik → bu isteğin nonce'u
            }
        }
        Assert.Equal(1, scripts.Count(a => !a.Contains("src=", StringComparison.Ordinal)));   // tek satır içi betik (hareket başlatıcısı)
        Assert.DoesNotMatch(@"<[a-z][^>]*\son[a-z]+\s*=", html);                // olay özniteliği yok
        Assert.DoesNotContain("<style", html);
        Assert.DoesNotContain("javascript:", html);
    }

    [Fact]
    public async Task StyleAttributes_AreOnlyServerWrittenBarWidths()
    {
        await using var host = await StartWithData();

        var html = await (await host.Client.GetAsync("/")).Content.ReadAsStringAsync();
        var styles = Regex.Matches(html, "\\sstyle=\"([^\"]*)\"").Select(m => m.Groups[1].Value).ToList();

        Assert.NotEmpty(styles);                                                // sıralama çubukları çizildi
        Assert.All(styles, s => Assert.Matches(@"^width: \d{1,3}%;$", s));      // style-src-attr yalnız bunun için
    }

    [Fact]
    public async Task Nonce_IsFreshForEveryRequest()
    {
        await using var host = await StartWithData();

        var nonces = new HashSet<string>();
        for (var i = 0; i < 5; i++)
        {
            nonces.Add(NonceOf(Csp(await host.Client.GetAsync("/Orders"))));
        }

        Assert.Equal(5, nonces.Count);
    }

    [Fact]
    public async Task Development_AllowsOnlyTheLocalBrowserRefreshSocket()
    {
        await using var host = await StartWithData("Development");

        var csp = Csp(await host.Client.GetAsync("/"));

        Assert.Equal("connect-src 'self' ws://localhost:* wss://localhost:*", Directive(csp, "connect-src"));
        Assert.Equal("frame-ancestors 'none'", Directive(csp, "frame-ancestors"));
        Assert.DoesNotContain("unsafe-inline", Directive(csp, "script-src"));
    }

    [Fact]
    public async Task CsvDownload_AlsoCarriesTheHeaders()
    {
        await using var host = await StartWithData();

        var response = await host.Client.GetAsync("/Orders/Export");   // API yok → sayfaya yönlendirme (302) de korunur

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("DENY", Assert.Single(response.Headers.GetValues(SecurityHeaders.FrameOptions)));
        Assert.Contains("frame-ancestors 'none'", Csp(response));
    }
}
