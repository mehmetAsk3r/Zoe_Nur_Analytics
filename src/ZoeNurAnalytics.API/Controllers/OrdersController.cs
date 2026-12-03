using Microsoft.AspNetCore.Mvc;
using ZoeNurAnalytics.Business.Services;
using ZoeNurAnalytics.Entity.Common;
using ZoeNurAnalytics.Entity.Orders;

namespace ZoeNurAnalytics.API.Controllers;

/// <summary>Order Explorer: siparişlerin sunucu tarafında filtrelenip sayfalanması (salt okunur).</summary>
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
}
