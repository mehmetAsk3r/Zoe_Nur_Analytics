using Microsoft.AspNetCore.Mvc;
using ZoeNurAnalytics.Entity.Orders;
using ZoeNurAnalytics.WebUI.Models.Components;
using ZoeNurAnalytics.WebUI.Services.Api;

namespace ZoeNurAnalytics.Tests.WebUI;

/// <summary>
/// YALNIZ TEST DERLEMESİNDE: WebUI'nin gerçek (derlenmiş) Razor parçalarını tek tek, verilen modelle çizer.
/// Uygulamaya girmez; TestWebUiHost(withComponentTestController: true) ile eklenir.
/// Buradaki örnek değerler test verisidir; uygulama ekranında gösterilmez.
/// </summary>
[Route("__test/components")]
public sealed class ComponentTestController : Controller
{
    [HttpGet("badge/{status}")]
    public IActionResult Badge(OrderStatus status) => PartialView("_Badge", ComponentStyles.ForOrderStatus(status));

    [HttpGet("kpi/{state}")]
    public IActionResult Kpi(ComponentState state) => PartialView("_KpiCard", new KpiCardModel("Test KPI", "payments", KpiAccent.Lavender)
    {
        State = state,
        Value = "TEST-DEGER",
        Change = "TEST-DEGISIM",
        FooterLabel = "Alt etiket",
        FooterValue = "TEST-ALT",
        StateMessage = StateMessages.Pending("F7"),
    });

    [HttpGet("pagination")]
    public IActionResult Pagination(int page, int size, int count, bool enabled = true, long? total = null) =>
        PartialView("_Pagination", new PaginationModel(page, size, count) { IsEnabled = enabled, TotalCount = total });

    [HttpGet("chart")]
    public IActionResult Chart(ComponentState state, string? config) =>
        PartialView("_ChartContainer", new ChartContainerModel("test-chart", "Test grafik", "Alt başlık") { State = state, ConfigJson = config });

    [HttpGet("table/{state}")]
    public IActionResult Table(ComponentState state) =>
        PartialView("_TableContainer", new TableContainerModel("Test tablo", "Alt başlık", [new("A"), new("B")]) { State = state });

    [HttpGet("filter")]
    public IActionResult Filter(bool enabled) =>
        PartialView("_FilterBar", new FilterBarModel("Test filtre", [new("Tarih", "calendar_month", "Seçin")])
        {
            IsEnabled = enabled,
            Presets = ["Son 30 Gün"],
            PendingBadge = ComponentStyles.Pending("F8"),
        });

    [HttpGet("drawer")]
    public IActionResult Drawer() => PartialView("_Drawer", new DrawerModel("test-drawer", "Test çekmece") { StateMessage = StateMessages.Pending("F8") });

    [HttpGet("state/{kind}")]
    public IActionResult State(string kind) => kind switch
    {
        "loading" => PartialView("_LoadingState", StateMessages.Loading()),
        "error" => PartialView("_ErrorState", StateMessages.Error()),
        _ => PartialView("_EmptyState", StateMessages.Empty()),
    };
}

/// <summary>Sayılan, sabit sonuçlu API istemcisi (ping kaç kez çağrıldı?).</summary>
internal sealed class CountingSystemApiClient(ApiPingResult result) : ISystemApiClient
{
    private int _calls;

    public int Calls => _calls;

    public Task<ApiPingResult> PingAsync(CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _calls);
        return Task.FromResult(result);
    }

    public static CountingSystemApiClient Connected() =>
        new(new ApiPingResult(ApiConnectionStatus.Connected, "API bağlantısı başarılı.", 3));

    public static CountingSystemApiClient Unavailable() =>
        new(new ApiPingResult(ApiConnectionStatus.Unavailable, "API'ye ulaşılamıyor. API çalışıyor mu?", 1));
}
