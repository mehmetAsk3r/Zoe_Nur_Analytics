using Microsoft.AspNetCore.Mvc;
using ZoeNurAnalytics.WebUI.Models.ViewModels;
using ZoeNurAnalytics.WebUI.Models.Orders;
using ZoeNurAnalytics.WebUI.Services.Api;
using ZoeNurAnalytics.WebUI.Services.Dashboard;
using ZoeNurAnalytics.WebUI.Services.Orders;

namespace ZoeNurAnalytics.WebUI.Controllers;

// Genel Bakış F7'de, Sipariş Yönetimi F8'de canlı veriye bağlandı (Typed HttpClient → API). SalesIntelligence (F9) hâlâ F6 iskeleti.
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

/// <summary>
/// Sipariş Yönetimi / Order Explorer (F8). Bütün ekran durumu sorgu dizesindedir (bkz. <see cref="OrdersQuery"/>); filtre, sıralama
/// ve sayfa geçişleri GET bağlantısıdır — JavaScript olmadan da çalışır. Yalnız sipariş detayı çekmecesi istemcide tembel yüklenir
/// (<c>orders-explorer.js</c>); JavaScript yoksa aynı detay tam sayfa olarak açılır.
/// </summary>
public sealed class OrdersController : Controller
{
    /// <summary>Çekmecenin istediği HTML parçası (yerleşimsiz). Değer önemsiz; başlığın varlığı yeterli.</summary>
    public const string FragmentHeader = "X-ZN-Fragment";

    /// <summary>CSV hatasında sayfaya dönülürken taşınan kısa kod → mesaj (sorgu dizesinde serbest metin taşınmaz).</summary>
    public static readonly IReadOnlyDictionary<string, string> ExportErrors = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["limit"] = "Kısa sürede çok fazla dışa aktarma istendi (dakikada en fazla 10). Biraz sonra tekrar deneyin.",
        ["invalid"] = "Dışa aktarma reddedildi: filtre değerleri geçersiz.",
        ["unavailable"] = "Dışa aktarma şu an yapılamıyor: API'ye ya da veri kaynağına ulaşılamıyor.",
        ["timeout"] = "Dışa aktarma zamanında tamamlanmadı. Filtreyi daraltıp tekrar deneyin.",
        ["error"] = "Dışa aktarma sırasında beklenmeyen bir hata oluştu.",
    };

    private readonly IOrdersPageService _pageService;
    private readonly ILogger<OrdersController> _logger;

    public OrdersController(IOrdersPageService pageService, ILogger<OrdersController> logger)
    {
        _pageService = pageService;
        _logger = logger;
    }

    public async Task<IActionResult> Index(
        string? range, string? start, string? end, string? city, string? status, string? q,
        string? min, string? max, string? sort, string? dir, string? page, string? size, string? exportError,
        CancellationToken cancellationToken)
    {
        ModelState.Clear(); // sözdizimi hataları OrdersQuery'de toplanır ve ekranda açıklanır
        var query = OrdersQuery.Parse(range, start, end, city, status, q, min, max, sort, dir, page, size);
        var alert = exportError is not null && ExportErrors.TryGetValue(exportError, out var message) ? message : null;
        return View(await _pageService.BuildAsync(query, alert, cancellationToken));
    }

    /// <summary>Sipariş detayı: çekmece için parça (başlık <see cref="FragmentHeader"/>) ya da tam sayfa. Durum kodu sonucu yansıtır.</summary>
    public async Task<IActionResult> Detail(int id, CancellationToken cancellationToken)
    {
        var result = await _pageService.GetDetailAsync(id, cancellationToken);
        Response.StatusCode = result.StatusCode;
        Response.Headers.CacheControl = "no-store";
        return Request.Headers.ContainsKey(FragmentHeader)
            ? PartialView("_OrderDetail", result)
            : View("Detail", result);
    }

    /// <summary>
    /// CSV vekili: API akışı tamponlanmadan tarayıcıya kopyalanır (bellekte en fazla kopyalama tamponu). Akış başlamadan önceki
    /// hatalar (400/429/503/504) sayfaya kısa kodla geri döner; akış ORTASINDA hata olursa bağlantı kesilir — yarım dosya
    /// "tamamlandı" gibi görünmez.
    /// </summary>
    public async Task<IActionResult> Export(
        string? range, string? start, string? end, string? city, string? status, string? q,
        string? min, string? max, string? sort, string? dir, CancellationToken cancellationToken)
    {
        ModelState.Clear();
        var query = OrdersQuery.Parse(range, start, end, city, status, q, min, max, sort, dir, null, null);
        var result = await _pageService.OpenExportAsync(query, cancellationToken);
        if (!result.IsSuccess)
        {
            var code = result.Status switch
            {
                ApiResultStatus.TooManyRequests => "limit",
                ApiResultStatus.BadRequest => "invalid",
                ApiResultStatus.Unavailable => "unavailable",
                ApiResultStatus.Timeout => "timeout",
                _ => "error",
            };
            var values = new Dictionary<string, string>(query.ToRouteValues(includePage: false)) { ["exportError"] = code };
            return Redirect(OrdersQuery.Url(OrdersViewModelFactory.Path, values));
        }

        await using var download = result.Value!;
        Response.ContentType = download.ContentType;
        Response.Headers.ContentDisposition = new System.Net.Mime.ContentDisposition { FileName = download.FileName }.ToString();
        Response.Headers.CacheControl = "no-store";
        Response.Headers.XContentTypeOptions = "nosniff";
        if (download.RowLimit is { } limit)
        {
            Response.Headers[OrdersCsvDownload.RowLimitHeader] = limit.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        try
        {
            await download.Body.CopyToAsync(Response.Body, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(ex, "CSV akışı yarıda kesildi; bağlantı kapatılıyor.");
            HttpContext.Abort();
        }
        return new EmptyResult();
    }
}

/// <summary>Satış Analitiği / Sales Intelligence (F9). Ana dönem + karşılaştırma dönemi sorgu dizesinden okunur.</summary>
public sealed class SalesIntelligenceController : Controller
{
    private readonly Services.SalesIntelligence.ISalesIntelligencePageService _pageService;

    public SalesIntelligenceController(Services.SalesIntelligence.ISalesIntelligencePageService pageService) => _pageService = pageService;

    public async Task<IActionResult> Index(
        string? range, DateOnly? start, DateOnly? end,
        string? compare, DateOnly? compareStart, DateOnly? compareEnd,
        CancellationToken cancellationToken)
    {
        ModelState.Clear();
        var model = await _pageService.BuildAsync(new Services.SalesIntelligence.SalesIntelligenceQuery(range, start, end, compare, compareStart, compareEnd), cancellationToken);
        return View(model);
    }
}