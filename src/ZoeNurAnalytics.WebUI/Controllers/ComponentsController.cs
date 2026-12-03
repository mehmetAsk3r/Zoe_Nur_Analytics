using Microsoft.AspNetCore.Mvc;

namespace ZoeNurAnalytics.WebUI.Controllers;

/// <summary>
/// Bileşen kataloğu — YALNIZ Development (Production'da 404). Menüde yoktur. Bileşenlerin durumlarını
/// (yükleniyor · boş · hata · yakında) ve çekmeceyi tarayıcıda görmek/sınamak içindir.
/// Analitik değer içermez (D71): KPI kartlarının "Ready" durumu burada gösterilmez.
/// </summary>
public sealed class ComponentsController : Controller
{
    private readonly IWebHostEnvironment _environment;

    public ComponentsController(IWebHostEnvironment environment) => _environment = environment;

    public IActionResult Index() => _environment.IsDevelopment() ? View() : NotFound();
}
