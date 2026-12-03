using Microsoft.AspNetCore.Mvc;
using ZoeNurAnalytics.Business.Services;
using ZoeNurAnalytics.Entity.Common;
using ZoeNurAnalytics.Entity.Dashboard;

namespace ZoeNurAnalytics.API.Controllers;

/// <summary>Dashboard göstergeleri (salt okunur).</summary>
[ApiController]
[Route("api/dashboard")]
[ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status504GatewayTimeout, "application/problem+json")]
public sealed class DashboardController : ControllerBase
{
    private readonly IDashboardService _dashboardService;

    public DashboardController(IDashboardService dashboardService) => _dashboardService = dashboardService;

    /// <summary>Seçilen tarih aralığının KPI'ları: sipariş sayısı, ciro, müşteri sayısı, ciroya giren sipariş, ortalama sepet.</summary>
    /// <remarks>
    /// Kaynak: <c>dbo.usp_GetDashboardKpis</c>. Tarihler dahildir (bitiş gününün tamamı). Aralık en fazla 1.100 gün.
    /// Ciro (R1): Σ LineTotal, iptal (4) ve iade (5) hariç; indirim ve kargo hariç.
    /// Aralıkta sipariş yoksa sayılar 0, <c>averageBasket</c> null döner (200).
    ///
    /// Örnek: <c>GET /api/dashboard/kpis?startDate=2025-01-01&amp;endDate=2025-12-31</c>
    /// </remarks>
    /// <response code="200">KPI'lar.</response>
    /// <response code="400">Tarih eksik, ters ya da 1.100 günden uzun.</response>
    /// <response code="503">Veritabanına bağlanılamadı.</response>
    /// <response code="504">Sorgu zaman aşımına uğradı.</response>
    [HttpGet("kpis")]
    [ProducesResponseType<DashboardKpiDto>(StatusCodes.Status200OK, "application/json")]
    public async Task<ActionResult<DashboardKpiDto>> GetKpis([FromQuery] DateRangeRequest request, CancellationToken cancellationToken)
    {
        return Ok(await _dashboardService.GetKpisAsync(request, cancellationToken));
    }
}
