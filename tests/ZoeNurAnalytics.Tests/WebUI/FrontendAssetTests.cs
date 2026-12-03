using System.Text;
using Xunit;
using ZoeNurAnalytics.WebUI.Models.Components;

namespace ZoeNurAnalytics.Tests.WebUI;

/// <summary>
/// Derlenmiş ön yüz dosyaları (diskte): Tailwind çıktısı bileşen sınıflarını içeriyor mu, fontlar/kütüphaneler
/// yerel mi, lisanslar yanında mı, şablon kalıntısı kaldı mı. Ağ ve tarayıcı gerekmez.
/// </summary>
public class FrontendAssetTests
{
    private static readonly string WebUi = TestWebUiHost.WebUiProjectDirectory;
    private static string Read(params string[] path) => File.ReadAllText(Path.Combine([WebUi, .. path]), Encoding.UTF8);

    /// <summary>Tailwind'in seçici kaçışı: [ ] # / : . % ( ) , → önüne ters bölü.</summary>
    private static string Selector(string cssClass)
    {
        var sb = new StringBuilder(".");
        foreach (var ch in cssClass)
        {
            if ("[]#/:.%(),".Contains(ch)) { sb.Append('\\'); }
            sb.Append(ch);
        }
        return sb.ToString();
    }

    public static TheoryData<string> ComponentClasses()
    {
        var all = new List<string>();
        foreach (var accent in Enum.GetValues<KpiAccent>())
        {
            var s = ComponentStyles.Kpi(accent);
            all.AddRange($"{s.Border} {s.TopBar} {s.IconBox} {s.ChangePill}".Split(' ', StringSplitOptions.RemoveEmptyEntries));
        }
        foreach (var tone in Enum.GetValues<BadgeTone>())
        {
            all.AddRange(ComponentStyles.Badge(tone).Split(' ', StringSplitOptions.RemoveEmptyEntries));
        }
        return new TheoryData<string>(all.Distinct());
    }

    [Theory]
    [MemberData(nameof(ComponentClasses))]
    public void CompiledCss_ContainsEveryComponentClass(string cssClass)
    {
        // C#'ta tutulan sınıflar Tailwind taramasına girmezse derlenmiş CSS'ten SESSİZCE düşer (renk kaybolur).
        Assert.Contains(Selector(cssClass), Read("wwwroot", "css", "app.css"));
    }

    [Theory]
    [InlineData("bg-primary-container\\/10")]   // aktif menü
    [InlineData("lg\\:pl-64")]                  // masaüstü yerleşim
    [InlineData("lg\\:hidden")]                 // mobil menü düğmesi
    [InlineData("z-\\[60\\]")]                   // mobil çekmece
    [InlineData("focus\\:not-sr-only")]         // içeriğe geç
    public void CompiledCss_ContainsShellClasses(string escaped)
    {
        Assert.Contains("." + escaped, Read("wwwroot", "css", "app.css"));
    }

    [Fact]
    public void CompiledCss_UsesLocalFontsOnly()
    {
        var css = Read("wwwroot", "css", "app.css");

        Assert.Contains("../lib/fonts/plus-jakarta-sans/PlusJakartaSans-Variable.ttf", css);
        Assert.Contains("../lib/fonts/material-symbols/MaterialSymbolsOutlined-Variable.woff2", css);
        Assert.DoesNotContain("googleapis", css);
        // Dış kaynak yüklemesi yok: url(http…) / @import yok. (CSS'teki tek "http" metinleri SVG xmlns ve lisans yorumu.)
        Assert.DoesNotMatch(@"url\(['""]?https?:", css);
        Assert.DoesNotContain("@import", css);
    }

    [Fact]
    public void TailwindConfig_KeepsStitchDbTokens()
    {
        var config = Read("tailwind.config.js");

        foreach (var token in new[] { "'primary': '#0058be'", "'primary-container': '#2563eb'", "'on-surface': '#1e293b'",
                     "'on-surface-variant': '#64748b'", "'outline-variant': '#e2e8f0'", "'surface': '#f8fafc'",
                     "'tertiary': '#7c3aed'", "'error': '#ef4444'", "'\"Plus Jakarta Sans\"'", "'2xl': '1rem'" })
        {
            Assert.Contains(token, config);
        }
        Assert.Contains("./Models/**/*.cs", config); // bileşen stil eşlemeleri taranıyor
    }

    [Theory]
    [InlineData("lib", "chartjs", "chart.umd.min.js")]
    [InlineData("lib", "chartjs", "LICENSE.md")]
    [InlineData("lib", "fonts", "plus-jakarta-sans", "PlusJakartaSans-Variable.ttf")]
    [InlineData("lib", "fonts", "plus-jakarta-sans", "OFL.txt")]
    [InlineData("lib", "fonts", "material-symbols", "MaterialSymbolsOutlined-Variable.woff2")]
    [InlineData("lib", "fonts", "material-symbols", "LICENSE.txt")]
    [InlineData("lib", "THIRD-PARTY.md")]
    public void LocalLibraries_AndLicenses_Exist(params string[] path)
    {
        Assert.True(File.Exists(Path.Combine([WebUi, "wwwroot", .. path])), string.Join('/', path));
    }

    [Fact]
    public void ThirdPartyInventory_RecordsVersionsAndLicenses()
    {
        var inventory = Read("wwwroot", "lib", "THIRD-PARTY.md");

        foreach (var expected in new[] { "4.6.2", "MIT", "OFL", "Apache", "v3.4.19" })
        {
            Assert.Contains(expected, inventory);
        }
    }

    [Theory]
    [InlineData("bootstrap")]
    [InlineData("jquery")]
    [InlineData("jquery-validation")]
    [InlineData("jquery-validation-unobtrusive")]
    public void BootstrapAndJquery_AreRemoved(string folder)
    {
        Assert.False(Directory.Exists(Path.Combine(WebUi, "wwwroot", "lib", folder)));
    }

    [Fact]
    public void Views_DoNotUseHtmlRaw_OrExternalUrls()
    {
        var views = Directory.GetFiles(Path.Combine(WebUi, "Views"), "*.cshtml", SearchOption.AllDirectories);

        Assert.NotEmpty(views);
        Assert.All(views, file =>
        {
            // Ölçülen KOD: Razor yorumları (@* … *@) ayıklanır — açıklama metni iddiayı etkilemesin.
            var text = System.Text.RegularExpressions.Regex.Replace(File.ReadAllText(file), @"@\*.*?\*@", "", System.Text.RegularExpressions.RegexOptions.Singleline);
            Assert.DoesNotContain("Html.Raw(", text);
            Assert.DoesNotContain("https://", text);
            Assert.DoesNotContain("http://", text);
        });
    }

    [Fact]
    public void WebUiAssembly_HasNoBusinessDataAccessOrSqlDependency()
    {
        var references = typeof(ZoeNurAnalytics.WebUI.Controllers.DashboardController).Assembly
            .GetReferencedAssemblies().Select(a => a.Name!).ToArray();

        Assert.DoesNotContain("ZoeNurAnalytics.Business", references);
        Assert.DoesNotContain("ZoeNurAnalytics.DataAccess", references);
        Assert.DoesNotContain("Dapper", references);
        Assert.DoesNotContain("Microsoft.Data.SqlClient", references);
    }
}
