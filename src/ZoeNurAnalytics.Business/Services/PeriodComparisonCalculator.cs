using ZoeNurAnalytics.Entity.Dashboard;
using ZoeNurAnalytics.Entity.SalesIntelligence;

namespace ZoeNurAnalytics.Business.Services;

/// <summary>
/// S6 · Dönem karşılaştırması (D119). Toplamlar SQL'den (mevcut KPI ve tekrar oranı prosedürleri); burada yalnız iki dönemin
/// metrikleri birleştirilir ve değişim hesaplanır. Değişim kuralı Genel Bakış'ınkiyle aynıdır (D86):
/// yüzde = (ana − karşılaştırma) ÷ karşılaştırma × 100, 1 hane, <see cref="MidpointRounding.AwayFromZero"/>; iki dönemden biri
/// veri kapsamının tamamen içinde değilse ya da karşılaştırma değeri 0/tanımsızsa yazılmaz (eksik veri sahte düşüş gibi görünmesin).
/// </summary>
public static class PeriodComparisonCalculator
{
    public static PeriodMetricsDto Metrics(
        DateOnly startDate, DateOnly endDate, DashboardKpiDto kpis, RepeatCustomerRateDto repeat, DataCoverageDto coverage)
    {
        var withinCoverage = coverage.FirstOrderDate is { } first && coverage.LastOrderDate is { } last
                             && startDate >= first && endDate <= last;

        // Müşteri başına ciro: payda satın alan müşteri (ciroya giren en az 1 siparişi olan) → pay ile aynı tanımdaki kitle.
        decimal? revenuePerCustomer = repeat.PurchasingCustomers > 0
            ? Math.Round(kpis.Revenue / repeat.PurchasingCustomers, 2, MidpointRounding.AwayFromZero)
            : null;

        return new PeriodMetricsDto(
            startDate, endDate, endDate.DayNumber - startDate.DayNumber + 1, withinCoverage,
            kpis.TotalOrders, kpis.Revenue, kpis.RevenueOrders, kpis.AverageBasket,
            repeat.PurchasingCustomers, repeat.RepeatCustomers, repeat.RepeatRatePct, revenuePerCustomer);
    }

    public static PeriodComparisonDto Compare(PeriodMetricsDto current, PeriodMetricsDto comparison)
    {
        var available = current.IsWithinDataCoverage && comparison.IsWithinDataCoverage;

        var change = available
            ? new PeriodChangeDto(
                Percent(current.TotalOrders, comparison.TotalOrders),
                Percent(current.Revenue, comparison.Revenue),
                Percent(current.AverageBasket, comparison.AverageBasket),
                Percent(current.PurchasingCustomers, comparison.PurchasingCustomers),
                Percent(current.RevenuePerCustomer, comparison.RevenuePerCustomer),
                current.RepeatRatePct is { } a && comparison.RepeatRatePct is { } b ? a - b : null)
            : new PeriodChangeDto(null, null, null, null, null, null);

        return new PeriodComparisonDto(
            current,
            comparison,
            available ? PeriodChangeStatus.Available : PeriodChangeStatus.PeriodOutsideDataCoverage,
            current.Days == comparison.Days,
            change);
    }

    /// <summary>D86 formülü; karşılaştırma değeri 0 ya da tanımsızsa oran yoktur.</summary>
    public static decimal? Percent(decimal? current, decimal? comparison) =>
        current is { } c && comparison is { } p && p != 0
            ? Math.Round((c - p) / p * 100m, 1, MidpointRounding.AwayFromZero)
            : null;
}
