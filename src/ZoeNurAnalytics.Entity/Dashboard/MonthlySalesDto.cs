namespace ZoeNurAnalytics.Entity.Dashboard;

/// <summary>
/// Bir ayın satışları — <c>dbo.usp_GetMonthlySalesTrend</c> sonuç kolonlarıyla aynı ad ve sırada.
/// Sipariş adedi bütün durumları, ciro ve ciroya giren sipariş durum 4/5 hariç (R1).
/// </summary>
public sealed record MonthlySalesDto(
    int Year,            // int
    int Month,           // int, 1–12
    int OrderCount,      // int — tüm durumlar
    decimal Revenue,     // decimal(38,2) — R1
    int RevenueOrders);  // int — ciroya giren sipariş

/// <summary>Trend grafiğinin bir noktası: ayın satışları + seçili aralıkla ilişkisi (Business hesaplar).</summary>
public sealed record MonthlySalesPointDto(
    int Year,
    int Month,
    int OrderCount,
    decimal Revenue,
    int RevenueOrders,
    bool IsPartialMonth,      // ay, pencerenin bitiş gününde kesildi (ayın tamamı değil)
    bool IsInSelectedRange);  // ay, kullanıcının seçtiği tarih aralığıyla kesişiyor

/// <summary>
/// Aylık satış trendi. Pencere her zaman seçili aralığın <b>bitiş tarihinin ayı dahil son 12 takvim ayıdır</b>
/// (<see cref="WindowStart"/> = o ayın 1'i − 11 ay, <see cref="WindowEnd"/> = bitiş tarihi). Seçili aralıkla kesişen aylar
/// <see cref="MonthlySalesPointDto.IsInSelectedRange"/> ile işaretlenir (D85). Satışı olmayan ay listede yoktur
/// (veri kapsamı dışındaki aylar uydurulmaz).
/// </summary>
public sealed record MonthlySalesTrendDto(
    DateOnly WindowStart,
    DateOnly WindowEnd,
    DateOnly SelectedStart,
    DateOnly SelectedEnd,
    IReadOnlyList<MonthlySalesPointDto> Months);
