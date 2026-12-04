using Microsoft.AspNetCore.Mvc;
using ZoeNurAnalytics.WebUI.Models.ViewModels;
using ZoeNurAnalytics.WebUI.Services.Dashboard;

namespace ZoeNurAnalytics.WebUI.Controllers;

// Genel Bakış F7'de canlı veriye bağlandı (Typed HttpClient → API). Orders (F8) ve SalesIntelligence (F9) hâlâ F6 iskeleti.
// WebUI veritabanına ya da Business/DataAccess'e erişmez.

/// <summary>
/// Genel Bakış — varsayılan sayfa ("/"). F7: canlı API verisi. Filtre sorgu dizesinden okunur
/// (<c>?range=ytd</c> · <c>?range=custom&amp;start=2025-01-01&amp;end=2025-12-31</c>); tarih biçimi bozuksa
/// model bağlama değeri boş bırakır ve sayfa "tarih seçin" der (istisna yok).
/// </summary>
public sealed class DashboardController : Controller
{
    private readonly IDashboardPageService _pageService;

    public DashboardController(IDashboardPageService pageService) => _pageService = pageService;

    public async Task<IActionResult> Index(string? range, DateOnly? start, DateOnly? end, CancellationToken cancellationToken)
    {
        ModelState.Clear(); // biçim hataları filtre tarafından açıklanır (sayfa yine açılır)
        var model = await _pageService.BuildAsync(new DashboardQuery(range, start, end), cancellationToken);
        return View(model);
    }
}

/// <summary>Sipariş Yönetimi / Order Explorer.</summary>
public sealed class OrdersController : Controller
{
    public IActionResult Index() => View(PageSkeletons.Orders());
}

/// <summary>Satış Analitiği / Sales Intelligence.</summary>
public sealed class SalesIntelligenceController : Controller
{
    public IActionResult Index() => View(PageSkeletons.SalesIntelligence());
}
