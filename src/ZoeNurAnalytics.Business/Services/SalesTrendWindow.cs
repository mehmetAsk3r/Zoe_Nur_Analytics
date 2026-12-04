using ZoeNurAnalytics.Entity.Dashboard;

namespace ZoeNurAnalytics.Business.Services;

/// <summary>
/// Aylık trend penceresinin kuralı (D85). Trend her zaman <b>seçili aralığın bitiş tarihinin ayı dahil son 12 takvim ayını</b>
/// gösterir: KPI'lar ve tablolar seçili aralığın tamamını, trend ise o aralığın sonuna kadarki 12 ayı anlatır.
/// Seçili aralıkla kesişen aylar işaretlenir (ekranda koyu renk), son ay bitiş gününde kesildiyse "kısmi ay" olur.
/// Hesap yalnız takvim aritmetiğidir; satış verisi SQL'den gelir.
/// </summary>
public static class SalesTrendWindow
{
    public const int Months = 12;

    /// <summary>Pencere: bitiş ayının 1'i − 11 ay … bitiş tarihi (en fazla 366 gün, SP sınırının altında).</summary>
    public static (DateOnly Start, DateOnly End) For(DateOnly selectedEnd)
    {
        var endMonthStart = new DateOnly(selectedEnd.Year, selectedEnd.Month, 1);
        return (endMonthStart.AddMonths(-(Months - 1)), selectedEnd);
    }

    public static MonthlySalesTrendDto Build(
        DateOnly selectedStart, DateOnly selectedEnd, IReadOnlyList<MonthlySalesDto> months)
    {
        var (windowStart, windowEnd) = For(selectedEnd);

        var points = months.Select(m =>
        {
            var monthStart = new DateOnly(m.Year, m.Month, 1);
            var monthEnd = monthStart.AddMonths(1).AddDays(-1);
            return new MonthlySalesPointDto(
                m.Year, m.Month, m.OrderCount, m.Revenue, m.RevenueOrders,
                IsPartialMonth: monthEnd > windowEnd,
                IsInSelectedRange: monthStart <= selectedEnd && monthEnd >= selectedStart);
        }).ToList();

        return new MonthlySalesTrendDto(windowStart, windowEnd, selectedStart, selectedEnd, points);
    }
}
