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

    /// <summary>Veri setinin kapsamı: ilk ve son sipariş günü, toplam sipariş.</summary>
    /// <remarks>
    /// Kaynak: <c>dbo.usp_GetDataCoverage</c>. Dashboard'un hazır tarih filtreleri (Bugün, Son N gün, YTD, Tüm veri)
    /// takvimin bugününe değil <c>lastOrderDate</c>'e göre hesaplanır (D81). Parametre yok.
    ///
    /// Örnek: <c>GET /api/dashboard/data-coverage</c>
    /// </remarks>
    /// <response code="200">Kapsam.</response>
    /// <response code="503">Veritabanına bağlanılamadı.</response>
    /// <response code="504">Sorgu zaman aşımına uğradı.</response>
    [HttpGet("data-coverage")]
    [ProducesResponseType<DataCoverageDto>(StatusCodes.Status200OK, "application/json")]
    public async Task<ActionResult<DataCoverageDto>> GetDataCoverage(CancellationToken cancellationToken)
    {
        return Ok(await _dashboardService.GetDataCoverageAsync(cancellationToken));
    }

    /// <summary>Aylık sipariş adedi ve ciro: seçili aralığın bitiş ayı dahil son 12 takvim ayı.</summary>
    /// <remarks>
    /// Kaynak: <c>dbo.usp_GetMonthlySalesTrend</c>. Pencere: <c>windowStart</c> = bitiş ayının 1'i − 11 ay, <c>windowEnd</c> = endDate.
    /// Seçili aralıkla kesişen aylar <c>isInSelectedRange</c>, bitiş gününde kesilen ay <c>isPartialMonth</c> ile işaretlenir (D85).
    /// Sipariş adedi tüm durumlar; ciro R1. Satışı olmayan ay listede yoktur.
    ///
    /// Örnek: <c>GET /api/dashboard/sales-trend?startDate=2025-01-01&amp;endDate=2025-12-31</c>
    /// </remarks>
    /// <response code="200">Trend.</response>
    /// <response code="400">Tarih eksik, ters ya da 1.100 günden uzun.</response>
    /// <response code="503">Veritabanına bağlanılamadı.</response>
    /// <response code="504">Sorgu zaman aşımına uğradı.</response>
    [HttpGet("sales-trend")]
    [ProducesResponseType<MonthlySalesTrendDto>(StatusCodes.Status200OK, "application/json")]
    public async Task<ActionResult<MonthlySalesTrendDto>> GetSalesTrend([FromQuery] DateRangeRequest request, CancellationToken cancellationToken)
    {
        return Ok(await _dashboardService.GetSalesTrendAsync(request, cancellationToken));
    }

    /// <summary>Ciroya göre ilk 10 teslimat ili ve ciro payları.</summary>
    /// <remarks>
    /// Kaynak: <c>dbo.usp_GetTopCities</c>. İl = sipariş anındaki teslimat ili. Ciro R1; pay paydası aralığın toplam cirosu.
    /// Sıralama: ciro azalan, eşitlikte plaka kodu. Aralıkta satış yoksa boş liste (200).
    ///
    /// Örnek: <c>GET /api/dashboard/top-cities?startDate=2025-01-01&amp;endDate=2025-12-31</c>
    /// </remarks>
    /// <response code="200">En fazla 10 il.</response>
    /// <response code="400">Tarih eksik, ters ya da 1.100 günden uzun.</response>
    /// <response code="503">Veritabanına bağlanılamadı.</response>
    /// <response code="504">Sorgu zaman aşımına uğradı.</response>
    [HttpGet("top-cities")]
    [ProducesResponseType<IReadOnlyList<TopCityDto>>(StatusCodes.Status200OK, "application/json")]
    public async Task<ActionResult<IReadOnlyList<TopCityDto>>> GetTopCities([FromQuery] DateRangeRequest request, CancellationToken cancellationToken)
    {
        return Ok(await _dashboardService.GetTopCitiesAsync(request, cancellationToken));
    }

    /// <summary>Sipariş durumu dağılımı: beş durumun adedi ve payı.</summary>
    /// <remarks>
    /// Kaynak: <c>dbo.usp_GetOrderStatusDistribution</c>. Her zaman 5 satır (status 1–5); aralıkta olmayan durum 0.
    /// Aralıkta hiç sipariş yoksa <c>sharePct</c> null (200).
    ///
    /// Örnek: <c>GET /api/dashboard/order-status-distribution?startDate=2025-01-01&amp;endDate=2025-12-31</c>
    /// </remarks>
    /// <response code="200">Beş durum.</response>
    /// <response code="400">Tarih eksik, ters ya da 1.100 günden uzun.</response>
    /// <response code="503">Veritabanına bağlanılamadı.</response>
    /// <response code="504">Sorgu zaman aşımına uğradı.</response>
    [HttpGet("order-status-distribution")]
    [ProducesResponseType<IReadOnlyList<OrderStatusShareDto>>(StatusCodes.Status200OK, "application/json")]
    public async Task<ActionResult<IReadOnlyList<OrderStatusShareDto>>> GetOrderStatusDistribution([FromQuery] DateRangeRequest request, CancellationToken cancellationToken)
    {
        return Ok(await _dashboardService.GetOrderStatusDistributionAsync(request, cancellationToken));
    }

    /// <summary>Ciroya göre ilk 10 ürün: satış adedi, ciro ve ciro payı.</summary>
    /// <remarks>
    /// Kaynak: <c>dbo.usp_GetTopProducts</c>. Ciro = Σ LineTotal (R1); stok bilgisi yok (D23, R3).
    /// Sıralama: ciro azalan, eşitlikte ürün no. Aralıkta satış yoksa boş liste (200).
    ///
    /// Örnek: <c>GET /api/dashboard/top-products?startDate=2025-01-01&amp;endDate=2025-12-31</c>
    /// </remarks>
    /// <response code="200">En fazla 10 ürün.</response>
    /// <response code="400">Tarih eksik, ters ya da 1.100 günden uzun.</response>
    /// <response code="503">Veritabanına bağlanılamadı.</response>
    /// <response code="504">Sorgu zaman aşımına uğradı.</response>
    [HttpGet("top-products")]
    [ProducesResponseType<IReadOnlyList<TopProductDto>>(StatusCodes.Status200OK, "application/json")]
    public async Task<ActionResult<IReadOnlyList<TopProductDto>>> GetTopProducts([FromQuery] DateRangeRequest request, CancellationToken cancellationToken)
    {
        return Ok(await _dashboardService.GetTopProductsAsync(request, cancellationToken));
    }

    /// <summary>Satış adedine göre ilk 10 ürün: satış adedi, ciro ve ciro payı.</summary>
    /// <remarks>
    /// Kaynak: <c>dbo.usp_GetTopProductsByUnits</c>. Sıralama satış adedi azalan, eşitlikte ürün no.
    /// Ciro = Σ LineTotal (R1); iptal/iade hariç. Mevcut ciro sıralaması bu uçtan bağımsızdır.
    ///
    /// Örnek: <c>GET /api/dashboard/top-products-by-units?startDate=2025-01-01&amp;endDate=2025-12-31</c>
    /// </remarks>
    /// <response code="200">En fazla 10 ürün.</response>
    /// <response code="400">Tarih eksik, ters ya da 1.100 günden uzun.</response>
    /// <response code="503">Veritabanına bağlanılamadı.</response>
    /// <response code="504">Sorgu zaman aşımına uğradı.</response>
    [HttpGet("top-products-by-units")]
    [ProducesResponseType<IReadOnlyList<TopProductByUnitsDto>>(StatusCodes.Status200OK, "application/json")]
    public async Task<ActionResult<IReadOnlyList<TopProductByUnitsDto>>> GetTopProductsByUnits([FromQuery] DateRangeRequest request, CancellationToken cancellationToken)
    {
        return Ok(await _dashboardService.GetTopProductsByUnitsAsync(request, cancellationToken));
    }
}
