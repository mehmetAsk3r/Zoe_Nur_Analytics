using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using ZoeNurAnalytics.WebUI.Models;
using ZoeNurAnalytics.WebUI.Services.Api;

namespace ZoeNurAnalytics.WebUI.Controllers;

/// <summary>
/// Sistem Durumu (API bağlantı kontrolü, F0.3'ten) ve hata sayfası. Varsayılan sayfa F6'dan beri Dashboard'dur;
/// bu sayfaya kenar çubuğundaki API durum rozetinden gidilir.
/// </summary>
public class HomeController : Controller
{
    private readonly ISystemApiClient _systemApiClient;

    public HomeController(ISystemApiClient systemApiClient)
    {
        _systemApiClient = systemApiClient;
    }

    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var apiStatus = await _systemApiClient.PingAsync(cancellationToken);
        return View(new HomeIndexViewModel { ApiStatus = apiStatus });
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
