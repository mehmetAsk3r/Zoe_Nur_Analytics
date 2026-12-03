using Microsoft.AspNetCore.Mvc;
using ZoeNurAnalytics.WebUI.Models.ViewModels;

namespace ZoeNurAnalytics.WebUI.Controllers;

// F6: üç analitik sayfanın iskeleti. Veri F7 (Dashboard), F8 (Orders), F9 (SalesIntelligence) aşamalarında
// Typed HttpClient ile API'den gelecek; WebUI veritabanına ya da Business/DataAccess'e erişmez.

/// <summary>Genel Bakış — varsayılan sayfa ("/").</summary>
public sealed class DashboardController : Controller
{
    public IActionResult Index() => View(PageSkeletons.Dashboard());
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
