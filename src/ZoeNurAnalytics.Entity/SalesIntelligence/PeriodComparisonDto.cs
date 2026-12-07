namespace ZoeNurAnalytics.Entity.SalesIntelligence;

/// <summary>
/// Bir dönemin metrikleri. Kaynak: <c>usp_GetDashboardKpis</c> (sipariş, ciro, ortalama sepet — R1) +
/// <c>usp_GetRepeatCustomerRate</c> (satın alan / tekrar eden müşteri — HAVING). Yeni SQL yok (D119).
/// </summary>
public sealed record PeriodMetricsDto(
    DateOnly StartDate,
    DateOnly EndDate,
    int Days,                     // iki uç dahil gün sayısı
    bool IsWithinDataCoverage,    // dönemin tamamı veri kapsamında (kısmen dışıysa toplamlar eksik veridir)
    int TotalOrders,              // tüm durumlar (R1 "Toplam Sipariş")
    decimal Revenue,              // R1
    int RevenueOrders,            // ciroya giren sipariş
    decimal? AverageBasket,       // R1: Revenue ÷ RevenueOrders; sipariş yoksa null
    int PurchasingCustomers,      // en az 1 ciroya giren siparişi olan müşteri
    int RepeatCustomers,          // en az 2 ciroya giren siparişi olan müşteri
    decimal? RepeatRatePct,       // RepeatCustomers ÷ PurchasingCustomers × 100; müşteri yoksa null
    decimal? RevenuePerCustomer); // Revenue ÷ PurchasingCustomers, 2 hane AwayFromZero (D119); müşteri yoksa null

/// <summary>
/// Ana dönemin karşılaştırma dönemine göre değişimi. Yüzde = (ana − karşılaştırma) ÷ karşılaştırma × 100, 1 hane AwayFromZero
/// (D86 ile aynı). Oran yalnız iki dönem de tamamen veri kapsamındaysa ve karşılaştırma değeri 0/tanımsız değilse yazılır;
/// aksi hâlde null. Tekrar oranı yüzde değil <b>puan</b> farkıdır.
/// </summary>
public sealed record PeriodChangeDto(
    decimal? TotalOrdersPct,
    decimal? RevenuePct,
    decimal? AverageBasketPct,
    decimal? PurchasingCustomersPct,
    decimal? RevenuePerCustomerPct,
    decimal? RepeatRatePointChange);

/// <summary>Değişimin neden yazılmadığı (yazıldıysa <see cref="Available"/>).</summary>
public enum PeriodChangeStatus
{
    Available = 0,
    PeriodOutsideDataCoverage = 1, // dönemlerden en az biri kapsamın tamamen içinde değil: eksik veri "düşüş" gibi görünürdü
}

/// <summary>Dönem karşılaştırması (Case §06 S6).</summary>
public sealed record PeriodComparisonDto(
    PeriodMetricsDto Current,
    PeriodMetricsDto Comparison,
    PeriodChangeStatus ChangeStatus,
    bool SameLength,              // dönem uzunlukları eşit değilse toplamların farkı kısmen uzunluktandır (ekranda söylenmeli)
    PeriodChangeDto Change);
