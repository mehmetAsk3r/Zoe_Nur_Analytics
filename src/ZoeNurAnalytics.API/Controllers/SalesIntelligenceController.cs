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

    /// <summary>Ciroya göre ilk 20 müşteri (Case §06 S1).</summary>
    /// <remarks>
    /// Kaynak: <c>dbo.usp_GetTopCustomers</c>. Ciro = iptal/iade olmayan siparişlerin ara toplamı (R1); sıralama ciro azalan,
    /// eşitlikte müşteri no. Pay = aralığın toplam cirosu içindeki yüzde. İl müşterinin güncel adresidir; e-posta dönmez.
    /// Sayfalama yok (R10). Aralıkta satış yoksa boş liste (200).
    ///
    /// Örnek: <c>GET /api/sales-intelligence/top-customers?startDate=2025-01-01&amp;endDate=2025-12-31</c>
    /// </remarks>
    /// <response code="200">En fazla 20 müşteri.</response>
    /// <response code="400">Tarih eksik, ters ya da 1.100 günden uzun.</response>
    /// <response code="503">Veritabanına bağlanılamadı.</response>
    /// <response code="504">Sorgu zaman aşımına uğradı.</response>
    [HttpGet("top-customers")]
    [ProducesResponseType<IReadOnlyList<TopCustomerDto>>(StatusCodes.Status200OK, "application/json")]
    public async Task<ActionResult<IReadOnlyList<TopCustomerDto>>> GetTopCustomers([FromQuery] DateRangeRequest request, CancellationToken cancellationToken)
    {
        return Ok(await _salesIntelligenceService.GetTopCustomersAsync(request, cancellationToken));
    }

    /// <summary>Kategorilerin aylık performansı: aralığın cirosuna göre ilk 5 kategori (Case §06 S3).</summary>
    /// <remarks>
    /// Kaynak: <c>dbo.usp_GetCategoryMonthlySales</c>. <c>months</c> en az bir kategorinin satışı olan aylardır; her serinin
    /// <c>revenue</c> ve <c>unitsSold</c> dizileri bu aylarla aynı sıradadır (o ayda satışı olmayan kategori 0). Aralığın başında
    /// ya da sonunda kesilen ay <c>isPartialMonth</c>. Verisiz ay listede yoktur. Aralıkta satış yoksa iki liste de boş (200).
    ///
    /// Örnek: <c>GET /api/sales-intelligence/category-trend?startDate=2025-01-01&amp;endDate=2025-12-31</c>
    /// </remarks>
    /// <response code="200">Aylar ve en fazla 5 seri.</response>
    /// <response code="400">Tarih eksik, ters ya da 1.100 günden uzun.</response>
    /// <response code="503">Veritabanına bağlanılamadı.</response>
    /// <response code="504">Sorgu zaman aşımına uğradı.</response>
    [HttpGet("category-trend")]
    [ProducesResponseType<CategoryTrendDto>(StatusCodes.Status200OK, "application/json")]
    public async Task<ActionResult<CategoryTrendDto>> GetCategoryTrend([FromQuery] DateRangeRequest request, CancellationToken cancellationToken)
    {
        return Ok(await _salesIntelligenceService.GetCategoryTrendAsync(request, cancellationToken));
    }

    /// <summary>Dönem karşılaştırması: ana dönem ile karşılaştırma döneminin metrikleri ve değişimi (Case §06 S6).</summary>
    /// <remarks>
    /// Kaynak: <c>dbo.usp_GetDashboardKpis</c> + <c>dbo.usp_GetRepeatCustomerRate</c> (her dönem için) ve <c>dbo.usp_GetDataCoverage</c>.
    /// Yüzde değişim = (ana − karşılaştırma) ÷ karşılaştırma × 100, 1 hane; iki dönem de veri kapsamının tamamen içinde değilse
    /// (<c>changeStatus = 1</c>) ya da karşılaştırma değeri 0 ise <c>null</c>. Tekrar oranı değişimi yüzde puandır.
    /// <c>sameLength = false</c> ise toplamların farkı kısmen dönem uzunluğundandır.
    ///
    /// Örnek: <c>GET /api/sales-intelligence/period-comparison?startDate=2025-01-01&amp;endDate=2025-12-31&amp;compareStartDate=2024-01-01&amp;compareEndDate=2024-12-31</c>
    /// </remarks>
    /// <response code="200">İki dönem ve değişim.</response>
    /// <response code="400">Dönemlerden birinin tarihi eksik, ters ya da 1.100 günden uzun.</response>
    /// <response code="503">Veritabanına bağlanılamadı.</response>
    /// <response code="504">Sorgu zaman aşımına uğradı.</response>
    [HttpGet("period-comparison")]
    [ProducesResponseType<PeriodComparisonDto>(StatusCodes.Status200OK, "application/json")]
    public async Task<ActionResult<PeriodComparisonDto>> ComparePeriods([FromQuery] PeriodComparisonRequest request, CancellationToken cancellationToken)
    {
        return Ok(await _salesIntelligenceService.ComparePeriodsAsync(request, cancellationToken));
    }
}
