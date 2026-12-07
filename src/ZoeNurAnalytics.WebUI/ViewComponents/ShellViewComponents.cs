using Microsoft.AspNetCore.Mvc;
using ZoeNurAnalytics.WebUI.Models.Dashboard;
using ZoeNurAnalytics.WebUI.Navigation;
using ZoeNurAnalytics.WebUI.Services.Api;

namespace ZoeNurAnalytics.WebUI.ViewComponents;

/// <summary>Menü: aktif sayfa rota değerinden hesaplanır (aria-current="page"). Masaüstü ve mobil aynı bileşeni kullanır.</summary>
public sealed class SidebarNavigationViewComponent : ViewComponent
{
    public IViewComponentResult Invoke()
    {
        var controller = ViewContext.RouteData.Values["controller"] as string;
        return View(AppNavigation.Build(controller));
    }
}

/// <summary>
/// Kenar çubuğu altındaki sistem rozeti. Tasarımdaki sahte "Big Data Engine v2.4 Telemetri" yerine GERÇEK
/// API bağlantı durumu (SystemApiClient.PingAsync). API kapalıysa sayfa yine açılır; rozet "Bağlı değil" der.
/// Aynı istekte birden çok kez çizilirse (masaüstü + mobil) ping bir kez yapılır.
/// </summary>
public sealed class ApiStatusViewComponent : ViewComponent
{
    private const string CacheKey = "zn:api-status";
    private readonly ISystemApiClient _systemApiClient;

    public ApiStatusViewComponent(ISystemApiClient systemApiClient) => _systemApiClient = systemApiClient;

    public async Task<IViewComponentResult> InvokeAsync()
    {
        if (HttpContext.Items[CacheKey] is not ApiPingResult result)
        {
            result = await _systemApiClient.PingAsync(HttpContext.RequestAborted);
            HttpContext.Items[CacheKey] = result;
        }

        return View(result);
    }
}

/// <summary>
/// Sağ üst kullanıcı alanı. Uygulamada kimlik doğrulama YOK (yalnız localhost, MVP kararı):
/// tasarımdaki kişi adı ve fotoğrafı yerine dürüst bir "Yerel kullanıcı · Görüntüleme" kimliği gösterilir.
/// </summary>
public sealed class UserProfileHeaderViewComponent : ViewComponent
{
    public sealed record Model(string DisplayName, string Role, string Initials);

    public IViewComponentResult Invoke() => View(new Model("Yerel kullanıcı", "Görüntüleme erişimi", "YK"));
}

/// <summary>
/// Global tarih filtresi (D-B başlık çubuğu: hızlı aralıklar + tarih seçici + dışa aktar + yenile). F7'de ÇALIŞIR:
/// sekmeler ve özel aralık sayfayı GET sorgu dizesiyle yeniden ister (Models/Dashboard/DashboardDateFilter).
/// F8: sayfa (Controller) ve korunacak sorgu değerleri parametredir; "Raporu Dışa Aktar" Sipariş Yönetimi'nde CSV indirir.
/// </summary>
public sealed class GlobalFilterBarViewComponent : ViewComponent
{
    public IViewComponentResult Invoke(GlobalFilterModel filter) => View(filter);
}
