using System.Net;
using System.Text.RegularExpressions;
using Xunit;
using ZoeNurAnalytics.Entity.Orders;
using ZoeNurAnalytics.WebUI.Models.Components;
using ZoeNurAnalytics.WebUI.Models.ViewModels;
using ZoeNurAnalytics.WebUI.Navigation;

namespace ZoeNurAnalytics.Tests.WebUI;

/// <summary>Yeniden kullanılabilir bileşenler: modeller (birim) + gerçek Razor parçalarının çıktısı (HTTP).</summary>
public class WebUiComponentTests
{
    private static async Task<string> Render(string url)
    {
        await using var host = await TestWebUiHost.StartAsync(apiClient: CountingSystemApiClient.Connected(), withComponentTestController: true);
        var response = await host.Client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadAsStringAsync();
    }

    // ---------- Modeller (birim) ----------

    [Theory]
    [InlineData(OrderStatus.Preparing, "Hazırlanıyor", "bg-indigo-50 text-indigo-700 border-indigo-200")]
    [InlineData(OrderStatus.Shipped, "Kargoda", "bg-blue-50 text-blue-700 border-blue-200")]
    [InlineData(OrderStatus.Delivered, "Teslim Edildi", "bg-emerald-50 text-emerald-700 border-emerald-200")]
    [InlineData(OrderStatus.Cancelled, "İptal", "bg-rose-50 text-rose-700 border-rose-200")]
    [InlineData(OrderStatus.Returned, "İade", "bg-amber-50 text-amber-700 border-amber-200")]
    public void OrderStatusBadge_UsesDesignGuideColors(OrderStatus status, string text, string css)
    {
        var badge = ComponentStyles.ForOrderStatus(status);

        Assert.Equal(text, badge.Text);
        Assert.Equal(css, badge.CssClass);
    }

    [Theory]
    [InlineData(1, 50, 50, false, true, 1, 50)]    // ilk sayfa, dolu → sonraki olabilir
    [InlineData(3, 25, 25, true, true, 51, 75)]
    [InlineData(4, 25, 7, true, false, 76, 82)]    // son sayfa (eksik dolu)
    [InlineData(9, 50, 0, true, false, 0, 0)]      // son sayfadan sonrası: boş
    public void Pagination_DerivesNavigationFromPageAndItemCount(int page, int size, int count, bool prev, bool next, int first, int last)
    {
        var model = new PaginationModel(page, size, count);

        Assert.Equal(prev, model.HasPrevious);
        Assert.Equal(next, model.HasNext);
        Assert.Equal(first, model.FirstItem);
        Assert.Equal(last, model.LastItem);
    }

    [Fact]
    public void Pagination_Disabled_HasNoNavigation()
    {
        var model = new PaginationModel(5, 50, 50) { IsEnabled = false };

        Assert.False(model.HasPrevious);
        Assert.False(model.HasNext);
    }

    [Theory]
    [InlineData("Dashboard", "dashboard")]
    [InlineData("orders", "orders")]
    [InlineData("SalesIntelligence", "sales-intelligence")]
    public void Navigation_MarksOnlyCurrentControllerActive(string controller, string expectedKey)
    {
        var links = AppNavigation.Build(controller);

        Assert.Equal(3, links.Count);
        Assert.Equal(expectedKey, Assert.Single(links, l => l.IsActive).Item.Key);
    }

    [Fact]
    public void Navigation_HasNoActiveItem_OnSystemStatus()
    {
        Assert.DoesNotContain(AppNavigation.Build("Home"), l => l.IsActive);
        Assert.Equal("Sistem Durumu", AppNavigation.Find("Home")!.Title);
    }

    [Fact]
    public void PageSkeletons_ContainNoReadyStateAndNoValues()
    {
        // F7: Genel Bakış artık iskelet değil (canlı veri, DashboardViewModelFactory). Kalan iskeletler F8/F9 sayfaları.
        var orders = PageSkeletons.Orders();
        var sales = PageSkeletons.SalesIntelligence();
        var kpis = sales.Kpis.ToList();

        Assert.Equal(4, kpis.Count);
        Assert.All(kpis, k => { Assert.Equal(ComponentState.Pending, k.State); Assert.Null(k.Value); Assert.Null(k.Change); });
        Assert.All(new[] { sales.PeriodComparison }, c => { Assert.NotEqual(ComponentState.Ready, c.State); Assert.Null(c.ConfigJson); });
        Assert.All(new[] { orders.Orders, sales.TopCategories }, t => Assert.NotEqual(ComponentState.Ready, t.State));
        Assert.False(orders.Filter.IsEnabled);
        Assert.False(sales.Filter.IsEnabled);
        Assert.False(orders.Orders.Pagination!.IsEnabled);
    }

    // ---------- Gerçek Razor çıktısı ----------

    [Fact]
    public async Task KpiCard_ShowsValueOnlyWhenReady()
    {
        var ready = await Render("/__test/components/kpi/Ready");
        var pending = await Render("/__test/components/kpi/Pending");
        var loading = await Render("/__test/components/kpi/Loading");

        Assert.Contains("TEST-DEGER", ready);
        Assert.Contains("TEST-DEGISIM", ready);
        Assert.Contains("border-[#C4B5FD]/40", ready);          // D-B lavanta vurgu
        Assert.DoesNotContain("TEST-DEGER", pending);
        Assert.Contains("Bu bölüm F7 aşamasında canlı API verisine bağlanacak.", pending);
        Assert.Contains("aria-busy=\"true\"", loading);
        Assert.DoesNotContain("TEST-DEGER", loading);
    }

    [Fact]
    public async Task Badge_RendersTextAndToneClasses()
    {
        var html = await Render("/__test/components/badge/Delivered");

        Assert.Contains("Teslim Edildi", html);
        Assert.Contains("bg-emerald-50 text-emerald-700 border-emerald-200", html);
    }

    [Theory]
    [InlineData("loading", "data-state=\"Loading\"", "role=\"status\"")]
    [InlineData("error", "data-state=\"Error\"", "role=\"alert\"")]
    [InlineData("empty", "data-state=\"Empty\"", "role=\"status\"")]
    public async Task StateComponents_UseAccessibleRoles(string kind, string state, string role)
    {
        var html = await Render($"/__test/components/state/{kind}");

        Assert.Contains(state, html);
        Assert.Contains(role, html);
    }

    [Fact]
    public async Task Pagination_RendersRangeAndDisablesUnavailableButtons()
    {
        var middle = await Render("/__test/components/pagination?page=2&size=50&count=50");
        var last = await Render("/__test/components/pagination?page=3&size=50&count=10&total=110");
        var disabled = await Render("/__test/components/pagination?page=1&size=50&count=0&enabled=false");

        Assert.Contains("51 - 100", middle);
        Assert.DoesNotContain("disabled=\"disabled\"", middle); // önceki ve sonraki etkin (sınıftaki "disabled:" sayılmaz)
        Assert.Contains("Toplam <strong>110</strong>", last);  // toplam yalnız verildiğinde
        Assert.Matches("disabled=\"disabled\" aria-label=\"Sonraki sayfa\"", last);
        Assert.Contains("Sayfalama henüz kullanılamıyor.", disabled);
        Assert.Equal(2, Regex.Matches(disabled, "disabled=\"disabled\"").Count);
    }

    [Fact]
    public async Task ChartContainer_EncodesConfigAttribute_AndDrawsNothingUntilReady()
    {
        var attack = Uri.EscapeDataString("{\"type\":\"bar\",\"x\":\"\\\"></canvas><script>alert(1)</script>\"}");
        var ready = await Render($"/__test/components/chart?state=Ready&config={attack}");
        var pending = await Render("/__test/components/chart?state=Pending");

        Assert.Contains("<canvas id=\"test-chart\" data-zn-chart=\"", ready);
        Assert.DoesNotContain("<script>alert(1)</script>", ready);   // Razor öznitelik kodlaması (Html.Raw yok)
        Assert.Contains("&lt;script&gt;", ready);
        Assert.DoesNotContain("<canvas", pending);
        Assert.Contains("data-state=\"Pending\"", pending);
    }

    [Fact]
    public async Task TableContainer_RendersHeaderAndStateOutsideScrollArea()
    {
        var html = await Render("/__test/components/table/Empty");

        Assert.Contains("<th scope=\"col\"", html);
        Assert.DoesNotContain("<tbody", html);
        Assert.Contains("data-state=\"Empty\"", html);
    }

    [Fact]
    public async Task FilterBar_DisabledWhenPending_EnabledOtherwise()
    {
        var pending = await Render("/__test/components/filter?enabled=false");
        var enabled = await Render("/__test/components/filter?enabled=true");

        Assert.Equal(4, Regex.Matches(pending, "disabled=\"disabled\"").Count); // 1 hap + 1 alan + Sıfırla + Uygula
        Assert.Contains("Yakında", pending);
        Assert.DoesNotContain("disabled=\"disabled\"", enabled);
        Assert.DoesNotContain("Yakında", enabled);
    }

    [Fact]
    public async Task Drawer_IsAccessibleDialog_HiddenUntilOpened()
    {
        var html = await Render("/__test/components/drawer");

        Assert.Contains("id=\"test-drawer\" class=\"fixed inset-0 z-[70] hidden\" data-zn-drawer role=\"dialog\" aria-modal=\"true\" aria-labelledby=\"test-drawer-title\"", html);
        Assert.Contains("data-zn-drawer-close aria-label=\"Kapat\"", html);
        Assert.Contains("Salt okunur analitik görünümü", html);
    }
}
