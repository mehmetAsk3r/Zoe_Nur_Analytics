using Microsoft.AspNetCore.Mvc;
using ZoeNurAnalytics.Business.Services;
using ZoeNurAnalytics.Entity.Common;
using ZoeNurAnalytics.Entity.SalesIntelligence;

namespace ZoeNurAnalytics.API.Controllers;

/// <summary>Sales Intelligence raporları (salt okunur).</summary>
[ApiController]
[Route("api/sales-intelligence")]
[ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status504GatewayTimeout, "application/problem+json")]
public sealed class SalesIntelligenceController : ControllerBase
{
    private readonly ISalesIntelligenceService _salesIntelligenceService;

    public SalesIntelligenceController(ISalesIntelligenceService salesIntelligenceService) =>
        _salesIntelligenceService = salesIntelligenceService;

    /// <summary>Ciroya göre ilk 10 kategori.</summary>
    /// <remarks>
    /// Kaynak: <c>dbo.usp_GetTopCategories</c>. Sıralama: ciro azalan, eşitlikte kategori no. İptal ve iade hariç.
    /// Aralıkta satış yoksa boş liste (200).
    ///
    /// Örnek: <c>GET /api/sales-intelligence/top-categories?startDate=2025-01-01&amp;endDate=2025-12-31</c>
    /// </remarks>
    /// <response code="200">En fazla 10 kategori.</response>
    /// <response code="400">Tarih eksik, ters ya da 1.100 günden uzun.</response>
    /// <response code="503">Veritabanına bağlanılamadı.</response>
    /// <response code="504">Sorgu zaman aşımına uğradı.</response>
    [HttpGet("top-categories")]
    [ProducesResponseType<IReadOnlyList<TopCategoryDto>>(StatusCodes.Status200OK, "application/json")]
    public async Task<ActionResult<IReadOnlyList<TopCategoryDto>>> GetTopCategories([FromQuery] DateRangeRequest request, CancellationToken cancellationToken)
    {
        return Ok(await _salesIntelligenceService.GetTopCategoriesAsync(request, cancellationToken));
    }

    /// <summary>Tekrar alışveriş oranı: en az 2 satın alması olan müşterilerin, satın alan müşterilere oranı.</summary>
    /// <remarks>
    /// Kaynak: <c>dbo.usp_GetRepeatCustomerRate</c> (<c>GROUP BY … HAVING</c>). Satın alma = iptal/iade olmayan sipariş.
    /// Aralıkta satın alan müşteri yoksa sayılar 0, <c>repeatRatePct</c> null (200).
    ///
    /// Örnek: <c>GET /api/sales-intelligence/repeat-customer-rate?startDate=2025-01-01&amp;endDate=2025-12-31</c>
    /// </remarks>
    /// <response code="200">Oran ve sayılar.</response>
    /// <response code="400">Tarih eksik, ters ya da 1.100 günden uzun.</response>
    /// <response code="503">Veritabanına bağlanılamadı.</response>
    /// <response code="504">Sorgu zaman aşımına uğradı.</response>
    [HttpGet("repeat-customer-rate")]
    [ProducesResponseType<RepeatCustomerRateDto>(StatusCodes.Status200OK, "application/json")]
    public async Task<ActionResult<RepeatCustomerRateDto>> GetRepeatCustomerRate([FromQuery] DateRangeRequest request, CancellationToken cancellationToken)
    {
        return Ok(await _salesIntelligenceService.GetRepeatCustomerRateAsync(request, cancellationToken));
    }
}
