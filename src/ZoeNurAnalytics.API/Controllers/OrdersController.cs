using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ZoeNurAnalytics.API.RateLimiting;
using ZoeNurAnalytics.API.Results;
using ZoeNurAnalytics.Business.Services;
using ZoeNurAnalytics.Entity.Common;
using ZoeNurAnalytics.Entity.Orders;

namespace ZoeNurAnalytics.API.Controllers;

/// <summary>Order Explorer: siparişlerin sunucu tarafında filtrelenip sayfalanması, ayrıntısı ve CSV dışa aktarımı (salt okunur).</summary>
[ApiController]
[Route("api/orders")]
[ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status504GatewayTimeout, "application/problem+json")]
public sealed class OrdersController : ControllerBase
{
    private readonly IOrderService _orderService;

    public OrdersController(IOrderService orderService) => _orderService = orderService;

    /// <summary>Tarih, teslimat ili ve durum filtresiyle sipariş sayfası.</summary>
    /// <remarks>
    /// Kaynak: <c>dbo.usp_SearchOrders</c>. Sıralama sabit: <c>orderDate</c> azalan, sonra <c>orderId</c> azalan.
    /// İl ve durum şimdilik zorunludur; isteğe bağlı filtreler, toplam kayıt sayısı ve kolon sıralaması F8'de (TD12).
    /// Sayfa boyutu yalnız 25, 50 veya 100; sayfa numarası 1–100.000. Son sayfadan sonrası boş liste (200).
    ///
    /// <c>status</c>: 1 Hazırlanıyor · 2 Kargoda · 3 Teslim Edildi · 4 İptal · 5 İade.
    /// Yanıttaki <c>paymentMethod</c>: 1 Kredi Kartı · 2 Banka Kartı · 3 Havale/EFT · 4 Kapıda Ödeme · 5 Dijital Cüzdan.
    ///
    /// Örnek: <c>GET /api/orders?startDate=2025-01-01&amp;endDate=2025-12-31&amp;cityId=34&amp;status=3&amp;pageNumber=1&amp;pageSize=50</c>
    /// </remarks>
    /// <response code="200">İstenen sayfa (toplam sayı yok).</response>
    /// <response code="400">Tarih, il, durum ya da sayfalama geçersiz.</response>
    /// <response code="503">Veritabanına bağlanılamadı.</response>
    /// <response code="504">Sorgu zaman aşımına uğradı.</response>
    [HttpGet]
    [ProducesResponseType<PagedResult<OrderListItemDto>>(StatusCodes.Status200OK, "application/json")]
    public async Task<ActionResult<PagedResult<OrderListItemDto>>> Search([FromQuery] OrderSearchRequest request, CancellationToken cancellationToken)
    {
        return Ok(await _orderService.SearchAsync(request, cancellationToken));
    }
    /// <summary>Order Explorer (F8): isteğe bağlı filtreler, arama, kolon sıralaması, sayfa + toplam kayıt sayısı + özet.</summary>
    /// <remarks>
    /// Kaynak: <c>dbo.usp_ExploreOrders</c> (sayfa) ve <c>dbo.usp_ExploreOrdersSummary</c> (toplamlar) — aynı filtre, paralel.
    /// Yalnız tarih zorunlu; il, durum, arama ve tutar aralığı isteğe bağlıdır ve birlikte (VE) uygulanır.
    ///
    /// <c>search</c>: <c>ZN-</c> ile başlarsa sipariş numarası öneki, <c>CUST-</c> ile başlarsa müşteri numarası öneki,
    /// aksi hâlde müşteri adında "içerir" (2–100 karakter; %, _ ve [ harf olarak aranır).
    /// <c>sortBy</c>: date · amount · orderNo · customer (beyaz liste) · <c>sortDir</c>: asc · desc. Eşitlikte ikinci anahtar orderId.
    /// <c>summary.completionRate</c> = R11: Teslim ÷ (Teslim + İade + İptal) × 100; payda 0 → null.
    ///
    /// Örnek: <c>GET /api/orders/explore?startDate=2025-01-01&amp;endDate=2025-12-31&amp;cityId=34&amp;search=ayşe&amp;sortBy=amount&amp;sortDir=desc&amp;pageSize=25</c>
    /// </remarks>
    /// <response code="200">Sayfa, toplam kayıt/sayfa sayısı ve özet. Son sayfadan sonrası boş liste.</response>
    /// <response code="400">Tarih, il, durum, arama, tutar, sıralama ya da sayfalama geçersiz.</response>
    /// <response code="503">Veritabanına bağlanılamadı.</response>
    /// <response code="504">Sorgu zaman aşımına uğradı.</response>
    [HttpGet("explore")]
    [ProducesResponseType<OrderExplorePage>(StatusCodes.Status200OK, "application/json")]
    public async Task<ActionResult<OrderExplorePage>> Explore([FromQuery] OrderExploreRequest request, CancellationToken cancellationToken)
    {
        return Ok(await _orderService.ExploreAsync(request, cancellationToken));
    }

    /// <summary>Tek siparişin ayrıntısı (F8): müşteri, teslimat adresi, ödeme, gerçek zaman damgaları ve kalemler.</summary>
    /// <remarks>
    /// Kaynak: <c>dbo.usp_GetOrderDetail</c>. Durum geçmişi yalnız veritabanındaki tarihlerden oluşur
    /// (orderDate, shippedAt, deliveredAt, payment.paidAt, payment.refundedAt); kargo firması/takip numarası şemada yoktur.
    /// </remarks>
    /// <response code="200">Sipariş ayrıntısı.</response>
    /// <response code="400">Sipariş kimliği 1'den küçük.</response>
    /// <response code="404">Bu kimlikte sipariş yok.</response>
    [HttpGet("{orderId:int}")]
    [ProducesResponseType<OrderDetailDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<OrderDetailDto>> Detail(int orderId, CancellationToken cancellationToken)
    {
        var detail = await _orderService.GetDetailAsync(orderId, cancellationToken);
        return detail is null
            ? Problem(statusCode: StatusCodes.Status404NotFound, title: "Sipariş bulunamadı", detail: "Bu kimlikte bir sipariş yok.")
            : Ok(detail);
    }

    /// <summary>Filtrelenmiş siparişlerin CSV dışa aktarımı (F8 · S5): en fazla 10.000 satır, akış hâlinde.</summary>
    /// <remarks>
    /// Explore ile AYNI filtre ve sıralama (sayfa parametreleri yok). UTF-8 BOM, <c>;</c> ayırıcı, ondalık virgül (binlik yok),
    /// ISO tarih. <c>= + - @</c> TAB/CR ile başlayan hücreye <c>'</c> öneki (formül enjeksiyonu koruması).
    /// <c>X-Export-Row-Limit</c> başlığı satır sınırını bildirir. Hız sınırı: varsayılan dakikada 10 istek → 429 + Retry-After.
    /// </remarks>
    /// <response code="200">CSV dosyası (text/csv).</response>
    /// <response code="400">Filtre geçersiz.</response>
    /// <response code="429">Hız sınırı aşıldı.</response>
    [HttpGet("export")]
    [EnableRateLimiting(CsvExportRateLimit.PolicyName)]
    [ProducesResponseType(typeof(FileResult), StatusCodes.Status200OK, "text/csv")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests, "application/problem+json")]
    public async Task<IActionResult> Export([FromQuery] OrderExploreFilter filter, CancellationToken cancellationToken)
    {
        // Hazırlık (doğrulama + SQL + ilk satır) burada: hatalar ApiExceptionFilter'la hâlâ 400/503/504 olur.
        var export = await _orderService.PrepareExportAsync(filter, cancellationToken);
        HttpContext.Response.RegisterForDisposeAsync(export); // SQL bağlantısı yanıt bitince her durumda kapanır
        return new CsvExportResult(export);
    }
}
