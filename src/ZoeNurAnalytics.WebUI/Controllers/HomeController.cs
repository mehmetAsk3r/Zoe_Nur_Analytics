using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using ZoeNurAnalytics.WebUI.Models;
using ZoeNurAnalytics.WebUI.Services.Api;

namespace ZoeNurAnalytics.WebUI.Controllers;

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

    public IActionResult Privacy()
    {
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
