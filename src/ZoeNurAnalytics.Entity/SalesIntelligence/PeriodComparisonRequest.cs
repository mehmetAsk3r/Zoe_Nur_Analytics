using ZoeNurAnalytics.Entity.Common;

namespace ZoeNurAnalytics.Entity.SalesIntelligence;

/// <summary>
/// Dönem karşılaştırması (Case §06 S6): ana dönem (<see cref="DateRangeRequest.StartDate"/>–<see cref="DateRangeRequest.EndDate"/>)
/// ile karşılaştırma dönemi. Her iki uç dahil; her dönem ayrı ayrı doğrulanır (zorunlu, sıralı, en fazla 1.100 gün).
/// </summary>
public sealed class PeriodComparisonRequest : DateRangeRequest
{
    /// <summary>Karşılaştırma döneminin başlangıcı (dahil), yyyy-MM-dd. Zorunlu.</summary>
    /// <example>2024-01-01</example>
    public DateOnly? CompareStartDate { get; init; }

    /// <summary>Karşılaştırma döneminin bitişi (dahil), yyyy-MM-dd. Zorunlu; başlangıçtan önce olamaz; en fazla 1.100 gün.</summary>
    /// <example>2024-12-31</example>
    public DateOnly? CompareEndDate { get; init; }
}
