using System.Globalization;
using ZoeNurAnalytics.Entity.Dashboard;

namespace ZoeNurAnalytics.WebUI.Models.Dashboard;

/// <summary>Global tarih filtresinin hazır aralıkları + özel aralık. URL değeri <see cref="DashboardDateFilter.Key"/>.</summary>
public enum DateRangePreset { Today, Last7Days, Last30Days, Last90Days, Last365Days, YearToDate, AllData, Custom }

/// <summary>Bir hazır aralığın ekrandaki adı ve URL anahtarı.</summary>
public sealed record DateRangePresetOption(DateRangePreset Preset, string Key, string Label);

/// <summary>
/// Çözümlenmiş filtre. <see cref="IsValid"/> değilse hiçbir API çağrısı yapılmaz, <see cref="Error"/> gösterilir.
/// <see cref="Notices"/>: kullanıcıya açıklamalar (veri kapsamı, kısmi/boş aralık).
/// </summary>
public sealed record ResolvedDateRange(
    DateRangePreset Preset,
    DateOnly? Start,
    DateOnly? End,
    string? Error,
    IReadOnlyList<string> Notices)
{
    public bool IsValid => Error is null && Start is not null && End is not null;

    /// <summary>İki uç dahil gün sayısı.</summary>
    public int Days => IsValid ? End!.Value.DayNumber - Start!.Value.DayNumber + 1 : 0;
}

/// <summary>
/// Global tarih filtresi sözleşmesi (D81, F7 onayı). Bütün KPI, grafik ve tablolar AYNI aralığı kullanır.
/// <list type="bullet">
/// <item>Hazır aralıklar takvimin bugününe DEĞİL, veri setinin son gününe (<c>LastOrderDate</c>, veritabanından) göre hesaplanır.
///       "Bugün" = veri tarihi (sentetik veri: 30.11.2026), takvim günü değil — ekranda açıkça yazılır.</item>
/// <item>Özel aralıkta kullanıcının tarihleri DEĞİŞTİRİLMEZ; veri kapsamı dışına taşan kısım açıklanır.</item>
/// <item>Sahte veri üretilmez; tarih kaydırılmaz.</item>
/// </list>
/// Sorgu dizesi: <c>?range=today|7d|30d|90d|365d|ytd|all</c> ya da <c>?range=custom&amp;start=yyyy-MM-dd&amp;end=yyyy-MM-dd</c>.
/// Varsayılan: <c>ytd</c> (D-B'de seçili sekme "Bu Yıl (YTD)").
/// </summary>
public static class DashboardDateFilter
{
    /// <summary>Business <c>ValidationLimits.MaxRangeDays</c> ve SP 50703 ile aynı (testle korunur).</summary>
    public const int MaxRangeDays = 1100;

    public const DateRangePreset DefaultPreset = DateRangePreset.YearToDate;

    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    public static readonly IReadOnlyList<DateRangePresetOption> Presets =
    [
        new(DateRangePreset.Today, "today", "Bugün"),
        new(DateRangePreset.Last7Days, "7d", "Son 7 Gün"),
        new(DateRangePreset.Last30Days, "30d", "Son 30 Gün"),
        new(DateRangePreset.Last90Days, "90d", "Son 90 Gün"),
        new(DateRangePreset.Last365Days, "365d", "Son 365 Gün"),
        new(DateRangePreset.YearToDate, "ytd", "Bu Yıl (YTD)"),
        new(DateRangePreset.AllData, "all", "Tüm Veri"),
    ];

    public const string CustomKey = "custom";

    public static string Key(DateRangePreset preset) =>
        preset == DateRangePreset.Custom ? CustomKey : Presets.First(p => p.Preset == preset).Key;

    public static string Label(DateRangePreset preset) =>
        preset == DateRangePreset.Custom ? "Özel Aralık" : Presets.First(p => p.Preset == preset).Label;

    /// <summary>Tarih metni: 30.11.2026.</summary>
    public static string Format(DateOnly date) => date.ToString("dd.MM.yyyy", Turkish);

    /// <summary>
    /// URL değerlerini aralığa çevirir. <paramref name="coverage"/> null ise veri kapsamı alınamamıştır:
    /// hazır aralıklar hesaplanamaz (tahmin edilmez), özel aralık kapsam notu olmadan kullanılır.
    /// </summary>
    public static ResolvedDateRange Resolve(string? range, DateOnly? start, DateOnly? end, DataCoverageDto? coverage)
    {
        var preset = ParsePreset(range, start, end);
        var first = coverage?.FirstOrderDate;
        var last = coverage?.LastOrderDate;

        if (preset == DateRangePreset.Custom)
        {
            return ResolveCustom(start, end, first, last);
        }

        if (first is null || last is null)
        {
            return new(preset, null, null,
                "Veri setinin kapsamı alınamadığı için hazır tarih aralığı hesaplanamadı.", []);
        }

        var to = last.Value;
        var from = preset switch
        {
            DateRangePreset.Today => to,
            DateRangePreset.Last7Days => to.AddDays(-6),
            DateRangePreset.Last30Days => to.AddDays(-29),
            DateRangePreset.Last90Days => to.AddDays(-89),
            DateRangePreset.Last365Days => to.AddDays(-364),
            DateRangePreset.YearToDate => new DateOnly(to.Year, 1, 1),
            DateRangePreset.AllData => first.Value,
            _ => throw new ArgumentOutOfRangeException(nameof(range)),
        };

        var notices = new List<string>();
        if (preset == DateRangePreset.Today)
        {
            notices.Add($"\"Bugün\" takvimin bugünü değil, veri setinin son günüdür ({Format(to)}).");
        }
        if (from < first.Value)
        {
            // Hazır aralık veri başlangıcından önceye uzanıyor: aralık KESİLMEZ (aynı uzunlukta kalır), açıklanır.
            notices.Add($"Aralığın {Format(from)} – {Format(first.Value.AddDays(-1))} kısmında veri yok (veri {Format(first.Value)} tarihinde başlıyor).");
        }

        if (to.DayNumber - from.DayNumber > MaxRangeDays)
        {
            return new(preset, null, null,
                string.Format(Turkish, "Seçilen aralık {0:N0} günü aşıyor; daha kısa bir aralık seçin.", MaxRangeDays), notices);
        }

        return new(preset, from, to, null, notices);
    }

    private static ResolvedDateRange ResolveCustom(DateOnly? start, DateOnly? end, DateOnly? first, DateOnly? last)
    {
        if (start is null || end is null)
        {
            return new(DateRangePreset.Custom, start, end, "Özel aralık için başlangıç ve bitiş tarihi seçin.", []);
        }
        if (start > end)
        {
            return new(DateRangePreset.Custom, start, end, "Bitiş tarihi başlangıç tarihinden önce olamaz.", []);
        }
        if (end.Value.DayNumber - start.Value.DayNumber > MaxRangeDays)
        {
            return new(DateRangePreset.Custom, start, end,
                string.Format(Turkish, "Tarih aralığı en fazla {0:N0} gün olabilir.", MaxRangeDays), []);
        }

        var notices = new List<string>();
        if (first is { } f && last is { } l)
        {
            if (end < f || start > l)
            {
                notices.Add($"Seçilen aralık veri kapsamının tamamen dışında (veri: {Format(f)} – {Format(l)}). Sonuçlar boş; tarihleriniz değiştirilmedi.");
            }
            else if (start < f || end > l)
            {
                var from = start < f ? f : start.Value;
                var to = end > l ? l : end.Value;
                notices.Add($"Seçilen aralığın yalnız {Format(from)} – {Format(to)} kısmında veri var (veri: {Format(f)} – {Format(l)}). Tarihleriniz değiştirilmedi.");
            }
        }

        return new(DateRangePreset.Custom, start, end, null, notices);
    }

    private static DateRangePreset ParsePreset(string? range, DateOnly? start, DateOnly? end)
    {
        if (string.Equals(range, CustomKey, StringComparison.OrdinalIgnoreCase))
        {
            return DateRangePreset.Custom;
        }
        var match = Presets.FirstOrDefault(p => string.Equals(p.Key, range, StringComparison.OrdinalIgnoreCase));
        if (match is not null)
        {
            return match.Preset;
        }
        // range yok ama tarihler var → özel aralık; tanımsız değer → varsayılan.
        return range is null && (start is not null || end is not null) ? DateRangePreset.Custom : DefaultPreset;
    }

    /// <summary>
    /// KPI karşılaştırması için önceki dönem: aynı uzunlukta, hemen önceki günler. Yalnız SEÇİLİ aralık da önceki dönem de
    /// tamamen veri kapsamındaysa döner; aksi hâlde null. (Kapsam dışındaki günlerin "0"ı satış olmadığı için değil veri
    /// olmadığı için sıfırdır: onunla oran hesaplamak sahte bir "−%100" üretirdi.)
    /// </summary>
    public static (DateOnly Start, DateOnly End)? PreviousPeriod(ResolvedDateRange range, DataCoverageDto? coverage)
    {
        if (!range.IsValid || coverage?.FirstOrderDate is not { } first || coverage.LastOrderDate is not { } last
            || range.Start!.Value < first || range.End!.Value > last)
        {
            return null;
        }
        var prevEnd = range.Start!.Value.AddDays(-1);
        var prevStart = prevEnd.AddDays(-(range.Days - 1));
        return prevStart >= first && prevEnd <= last ? (prevStart, prevEnd) : null;
    }

    /// <summary>Seçili aralığın veri kapsamıyla kesişen gün sayısı (günlük ortalama için); kesişim yoksa 0.</summary>
    public static int DaysWithinCoverage(ResolvedDateRange range, DataCoverageDto? coverage)
    {
        if (!range.IsValid || coverage?.FirstOrderDate is not { } first || coverage.LastOrderDate is not { } last)
        {
            return 0;
        }
        var from = range.Start!.Value > first ? range.Start.Value : first;
        var to = range.End!.Value < last ? range.End.Value : last;
        return to < from ? 0 : to.DayNumber - from.DayNumber + 1;
    }
}
