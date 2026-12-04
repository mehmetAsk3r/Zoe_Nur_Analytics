using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Xunit;
using ZoeNurAnalytics.Entity.Dashboard;
using ZoeNurAnalytics.WebUI.Models.Components;
using ZoeNurAnalytics.WebUI.Navigation;
using ZoeNurAnalytics.WebUI.Services.Api;

namespace ZoeNurAnalytics.Tests.WebUI;

/// <summary>
/// F7.1 Motion Design System — tarayıcı gerektirmeyen sözleşmeler: token tek kaynak, derlenmiş CSS, betik sırası,
/// kabuk tercihleri (çerez → &lt;html&gt; sınıfı), sayaç öznitelikleri (yalnız Ready), tekrar dene, katman bileşenleri.
/// Davranışın kendisi (animasyon, odak, klavye, geri/ileri) gerçek Chrome'da ölçülür:
/// tools/browser-validation/f71_motion_validation.py → docs/ui/f7.1/browser-validation.json.
/// </summary>
public class MotionSystemTests
{
    private static readonly string WebUi = TestWebUiHost.WebUiProjectDirectory;
    private static string Read(params string[] path) => File.ReadAllText(Path.Combine([WebUi, .. path]), Encoding.UTF8);

    /// <summary>Yorumlar ayıklanmış JS (iddia yorumu değil kodu ölçer).</summary>
    private static string Code(string js) => Regex.Replace(Regex.Replace(js, @"/\*.*?\*/", "", RegexOptions.Singleline), @"(?m)^\s*//.*$", "");

    private static async Task<string> Get(string url, string? cookie = null, FakeDashboardApiClient? api = null, string environment = "Production")
    {
        await using var host = await TestWebUiHost.StartAsync(environment,
            apiClient: CountingSystemApiClient.Connected(), dashboardApiClient: api ?? new FakeDashboardApiClient());
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        if (cookie is not null) { request.Headers.Add("Cookie", cookie); }
        var response = await host.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadAsStringAsync();
    }

    // ---------- Token'lar: tek kaynak ----------

    [Theory]
    [InlineData("--zn-dur-instant: 100ms")]
    [InlineData("--zn-dur-fast: 150ms")]
    [InlineData("--zn-dur-normal: 250ms")]
    [InlineData("--zn-dur-medium: 350ms")]
    [InlineData("--zn-dur-slow: 500ms")]
    [InlineData("--zn-dur-chart: 750ms")]
    [InlineData("--zn-dur-counter: 750ms")]
    [InlineData("--zn-stagger: 50ms")]
    [InlineData("--zn-ease-standard: cubic-bezier(")]
    [InlineData("--zn-ease-enter: cubic-bezier(")]
    [InlineData("--zn-ease-exit: cubic-bezier(")]
    public void MotionTokens_AreDefinedOnce_InTheTokenFile(string token)
    {
        var name = token[..token.IndexOf(':')];
        var tokens = Read("Styles", "motion", "motion-tokens.css");

        Assert.Contains(token, tokens);
        // Başka hiçbir stil dosyası token TANIMLAMAZ (yalnız kullanır); erişilebilirlik dosyası azaltılmış değerleri yazar.
        foreach (var file in new[] { "motion-utilities.css", "motion-components.css" })
        {
            Assert.DoesNotContain(name + ":", Read("Styles", "motion", file));
        }
    }

    [Fact]
    public void Prompt_DurationRanges_AreRespected()
    {
        var tokens = Read("Styles", "motion", "motion-tokens.css");
        int Ms(string name) => int.Parse(Regex.Match(tokens, Regex.Escape(name) + @":\s*(\d+)ms").Groups[1].Value);

        Assert.InRange(Ms("--zn-dur-chart"), 600, 900);
        Assert.InRange(Ms("--zn-dur-counter"), 600, 900);
        Assert.InRange(Ms("--zn-stagger"), 40, 70);
    }

    [Fact]
    public void TailwindConfig_ReadsTransitionDefaults_FromTokens()
    {
        var config = Read("tailwind.config.js");

        Assert.Contains("DEFAULT: 'var(--zn-dur-fast)'", config);
        Assert.Contains("DEFAULT: 'var(--zn-ease-standard)'", config);
    }

    [Fact]
    public void AppCss_ImportsTheFourMotionFiles()
    {
        var app = Read("Styles", "app.css");

        foreach (var file in new[] { "motion-tokens.css", "motion-utilities.css", "motion-components.css", "motion-accessibility.css" })
        {
            Assert.Contains($"@import \"./motion/{file}\";", app);
        }
    }

    // ---------- Derlenmiş CSS ----------

    [Theory]
    [InlineData("--zn-dur-medium:350ms")]                 // token'lar derlemeye girmiş
    [InlineData("@keyframes zn-enter{")]
    [InlineData("@keyframes zn-count-guard{")]
    [InlineData("@view-transition{navigation:auto}")]   // sayfa geçişi (aşamalı iyileştirme)
    [InlineData("@media (prefers-reduced-motion:reduce)")]
    [InlineData(":root.zn-reduce-motion{")]             // kullanıcı düğmesi
    [InlineData(".zn-sidebar-compact [data-zn-sidebar]{width:var(--zn-sidebar-w-compact)}")]
    [InlineData(".zn-card-interactive:hover{")]
    [InlineData("[aria-busy=true]>.zn-loading-overlay{")]
    [InlineData(".material-symbols-outlined{flex-shrink:0;height:1em;overflow:hidden;width:1em}")] // CLS düzeltmesi
    [InlineData(".zn-chart-canvas>canvas{")]
    public void CompiledCss_ContainsTheMotionSystem(string fragment)
    {
        Assert.Contains(fragment, Read("wwwroot", "css", "app.css"));
    }

    [Fact]
    public void CompiledCss_HasNoUnresolvedImport_AndReduceMotionDisablesViewTransitions()
    {
        var css = Read("wwwroot", "css", "app.css");

        Assert.DoesNotContain("@import", css);
        var reduce = css[css.IndexOf("@media (prefers-reduced-motion:reduce)", StringComparison.Ordinal)..];
        Assert.Contains("@view-transition{navigation:none}", reduce);
        Assert.Contains("animation-duration:1ms!important", reduce);
    }

    // ---------- Betikler ----------

    [Fact]
    public async Task Layout_LoadsMotionScripts_InFixedOrder_EngineFirst_AppLast()
    {
        var html = await Get("/Orders");
        string[] order = ["motion-engine.js", "motion-navigation.js", "motion-counters.js", "motion-loading.js", "motion-interactions.js", "/js/app.js"];

        var positions = order.Select(s => html.IndexOf(s, StringComparison.Ordinal)).ToArray();
        Assert.All(positions, p => Assert.True(p > 0));
        Assert.Equal(positions.OrderBy(p => p), positions);
    }

    public static TheoryData<string> MotionScripts() => new(
        "motion-engine.js", "motion-navigation.js", "motion-counters.js", "motion-loading.js", "motion-interactions.js");

    [Theory]
    [MemberData(nameof(MotionScripts))]
    public void MotionScripts_HaveNoExternalUrls_NoEval_AndBindThroughTheEngine(string file)
    {
        var code = Code(Read("wwwroot", "js", "motion", file));

        Assert.DoesNotMatch(@"https?://", code);
        Assert.DoesNotContain("eval(", code);
        Assert.DoesNotContain("new Function(", code);
        Assert.DoesNotContain("innerHTML", code);
        if (file != "motion-engine.js")
        {
            // Dinleyiciler anahtarlı bind ile (tekrar başlatmada birikmez); doğrudan addEventListener yok.
            Assert.DoesNotContain("addEventListener(", code);
        }
    }

    [Theory]
    [InlineData("charts", "chart-setup.js")]
    [InlineData("", "app.js")]
    public void PageScripts_RegisterAsModules_SoTeardownAndInitRestoreEveryListener(string folder, string file)
    {
        var code = Code(Read(folder.Length == 0 ? ["wwwroot", "js", file] : ["wwwroot", "js", folder, file]));

        Assert.Contains("M.register(", code);
        // M.bind yalnız register gövdesinde: dosyadaki ilk bind, ilk register'dan sonra gelir.
        Assert.True(code.IndexOf("M.bind(", StringComparison.Ordinal) > code.IndexOf("M.register(", StringComparison.Ordinal));
    }

    [Fact]
    public void Counters_DoNotForceLayout_BeforeFirstPaint()
    {
        // Ölçülen bulgu (performance.md §13): getBoundingClientRect ilk boyamadan önce ~63 ms zorunlu yerleşim yaratıyordu.
        var code = Code(Read("wwwroot", "js", "motion", "motion-counters.js"));

        Assert.DoesNotContain("getBoundingClientRect", code);
        Assert.Contains("IntersectionObserver", code);
    }

    [Fact]
    public void ChartSetup_ChangesChartJsDefaults_FieldByField_NeverReplacesTheAnimationObject()
    {
        // Chart.defaults.animation = {...} Chart.js'in iç yapısını bozdu ("this._fn is not a function").
        var code = Code(Read("wwwroot", "js", "charts", "chart-setup.js"));

        // İzinli: "= false" (hareket kapalı) ve "= baseAnimation" (Chart.js'in KENDİ nesnesini geri koymak).
        Assert.DoesNotMatch(@"Chart\.defaults\.animation\s*=\s*\{", code);
        Assert.DoesNotMatch(@"Chart\.defaults\.plugins\.tooltip\.animation\s*=\s*\{", code);
        Assert.Contains("Chart.defaults.animation = baseAnimation", code);
        Assert.Contains("destroy()", code);
    }

    // ---------- Kabuk tercihleri ----------

    [Theory]
    [InlineData(null, null, null)]
    [InlineData("compact", null, "zn-sidebar-compact")]
    [InlineData(null, "reduce", "zn-reduce-motion")]
    [InlineData("compact", "reduce", "zn-sidebar-compact zn-reduce-motion")]
    [InlineData("wide", "fast", null)]                     // tanınmayan değer yok sayılır
    public void ShellPreferences_MapCookiesToHtmlClasses(string? sidebar, string? motion, string? expected)
    {
        var cookies = new Dictionary<string, string>();
        if (sidebar is not null) { cookies[ShellPreferences.SidebarCookie] = sidebar; }
        if (motion is not null) { cookies[ShellPreferences.MotionCookie] = motion; }

        Assert.Equal(expected, ShellPreferences.From(new TestCookies(cookies)).HtmlClass);
    }

    [Fact]
    public async Task NoPreference_RendersPlainHtmlTag()
    {
        var html = await Get("/Orders");

        Assert.Contains("<html lang=\"tr\">", html);
        Assert.Contains("aria-pressed=\"false\"", html);   // hareketi azalt düğmesi kapalı
        Assert.Contains("aria-expanded=\"true\"", html);   // kenar çubuğu geniş
    }

    [Fact]
    public async Task CookiePreferences_AreAppliedServerSide_OnFirstPaint()
    {
        var html = await Get("/Orders", "zn-sidebar=compact; zn-motion=reduce");

        Assert.Contains("<html lang=\"tr\" class=\"zn-sidebar-compact zn-reduce-motion\">", html);
        Assert.Matches("data-zn-motion-toggle[^>]*aria-pressed=\"true\"", html);
        Assert.Matches("data-zn-sidebar-toggle[^>]*aria-expanded=\"false\"", html);
    }

    // ---------- KPI sayacı ----------

    [Fact]
    public async Task ReadyKpis_CarryInvariantCountAttributes_AndAScreenReaderValue()
    {
        var api = new FakeDashboardApiClient
        {
            Kpis = (start, _) => ApiResult<DashboardKpiDto>.Ok(new DashboardKpiDto(1_234_567, 9_876_543.21m, 4_321, 5_000, 1_975.31m)),
        };

        var html = await Get("/", api: api);

        Assert.Contains("data-zn-count=\"1234567\" data-zn-count-format=\"int\" data-zn-count-key=\"orders\" aria-hidden=\"true\">1.234.567</span><span class=\"sr-only\">1.234.567</span>", html);
        Assert.Contains("data-zn-count=\"9876543.21\" data-zn-count-format=\"currency0\" data-zn-count-key=\"revenue\"", html);
        Assert.Contains("data-zn-count=\"1975.31\" data-zn-count-format=\"currency2\" data-zn-count-key=\"aov\"", html);
        Assert.DoesNotMatch("data-zn-count=\"[^\"]*,", html);    // ondalık ayırıcı hiçbir kültürde virgül olmaz
    }

    [Theory]
    [InlineData(ApiResultStatus.Error)]
    [InlineData(ApiResultStatus.Timeout)]
    public async Task FailedKpis_HaveNoCounter_AndOfferRetry(ApiResultStatus status)
    {
        var html = await Get("/", api: FakeDashboardApiClient.AllFailing(status, "Hata"));

        Assert.DoesNotContain("data-zn-count=", html);           // sahte sayı animasyonu yok
        Assert.Contains("class=\"zn-retry", html);
        Assert.Contains("Tekrar dene", html);
    }

    [Fact]
    public async Task EmptyKpi_HasNoCounter_AndNoRetry()
    {
        var api = new FakeDashboardApiClient { Kpis = (_, _) => ApiResult<DashboardKpiDto>.Ok(new(0, 0m, 0, 0, null)) };

        var html = await Get("/?range=today", api: api);

        Assert.Equal(3, Regex.Matches(html, "data-zn-count=\"0\"").Count);  // gerçek sıfır sayılır (0 → 0, animasyonsuz)
        Assert.DoesNotContain("data-zn-count-key=\"aov\"", html);          // tanımsız ortalama: sayaç yok
        Assert.DoesNotContain("Tekrar dene", html);                         // boş durum hata değildir
    }

    [Fact]
    public void CountAttributes_AreCultureInvariant()
    {
        var previous = Thread.CurrentThread.CurrentCulture;
        try
        {
            Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo("tr-TR");
            Assert.Equal("16552.10", CountAttributes.Number(16552.10m));
            Assert.Equal("-1234.5", CountAttributes.Number(-1234.5m));
            Assert.Null(CountAttributes.Number(null));
            Assert.Equal("currency2", CountAttributes.Format(CountFormat.CurrencyPrecise));
            Assert.Equal("int", CountAttributes.Format(CountFormat.Integer));
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = previous;
        }
    }

    // ---------- Grafik, çekmece, modal ----------

    [Fact]
    public async Task ChartLegendButtons_AreRenderedOnlyForReadyCharts()
    {
        var ready = await Get("/");
        var failed = await Get("/", api: FakeDashboardApiClient.AllFailing(ApiResultStatus.Error, "Hata"));

        Assert.Matches("data-zn-legend-for=\"dashboard-trend\"[^>]*aria-pressed=\"true\"", ready);
        Assert.Contains("class=\"zn-chart-canvas", ready);
        Assert.DoesNotContain("data-zn-legend-for", failed);
    }

    [Fact]
    public async Task ComponentCatalog_HasAnimatedDrawerModalAndAccordion()
    {
        var html = await Get("/Components", environment: "Development");

        Assert.Matches("id=\"cat-drawer-demo\"[^>]*data-zn-drawer[^>]*role=\"dialog\" aria-modal=\"true\"", html);
        Assert.Contains("data-zn-panel=\"right\"", html);
        Assert.Matches("id=\"cat-modal-demo\"[^>]*data-zn-drawer[^>]*role=\"dialog\" aria-modal=\"true\"", html);
        Assert.Contains("data-zn-panel=\"center\"", html);
        Assert.Contains("data-zn-accordion", html);
    }

    [Fact]
    public void Drawer_MovesToBody_WhenOpened_SoPageStackingContextsCannotHideIt()
    {
        // Gerçek tarayıcıda yakalanan hata: <main> view-transition-name ile yığılma bağlamı açar → z-[70] çekmece
        // kenar çubuğunun (z-50) altında kalıyordu.
        var code = Code(Read("wwwroot", "js", "motion", "motion-interactions.js"));

        Assert.Contains("document.body.appendChild(drawer)", code);
    }

    private sealed class TestCookies(Dictionary<string, string> values) : Microsoft.AspNetCore.Http.IRequestCookieCollection
    {
        public string? this[string key] => values.TryGetValue(key, out var v) ? v : null;
        public int Count => values.Count;
        public ICollection<string> Keys => values.Keys;
        public bool ContainsKey(string key) => values.ContainsKey(key);
        public IEnumerator<KeyValuePair<string, string>> GetEnumerator() => values.GetEnumerator();
        public bool TryGetValue(string key, [System.Diagnostics.CodeAnalysis.MaybeNullWhen(false)] out string value) => values.TryGetValue(key, out value);
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
