using System.Globalization;

namespace ZoeNurAnalytics.WebUI.Models.Dashboard;

/// <summary>
/// Ekran biçimleri — her makinede tr-TR (D74): binlik nokta, ondalık virgül, yüzde işareti önde (%22,38), ₺ önde.
/// Değer YUVARLANIR ama DEĞİŞTİRİLMEZ; tam değer gerektiğinde title özniteliğinde verilir.
/// </summary>
public static class TrFormat
{
    public static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("tr-TR");

    private static readonly string[] MonthsShort = ["Oca", "Şub", "Mar", "Nis", "May", "Haz", "Tem", "Ağu", "Eyl", "Eki", "Kas", "Ara"];

    /// <summary>671.898</summary>
    public static string Count(long value) => value.ToString("N0", Culture);

    /// <summary>₺7.515.908.889 (kuruşsuz, yuvarlanmış).</summary>
    public static string Currency(decimal value) => "₺" + Math.Round(value, 0, MidpointRounding.AwayFromZero).ToString("N0", Culture);

    /// <summary>₺12.575,41 (kuruşlu).</summary>
    public static string CurrencyPrecise(decimal value) => "₺" + value.ToString("N2", Culture);

    /// <summary>₺7,52 Mr · ₺485,2 Mn · ₺12,3 B — kısa gösterim (tam değer title'da).</summary>
    public static string CurrencyCompact(decimal value)
    {
        var abs = Math.Abs(value);
        return abs switch
        {
            >= 1_000_000_000m => "₺" + (value / 1_000_000_000m).ToString("N2", Culture) + " Mr",
            >= 1_000_000m => "₺" + (value / 1_000_000m).ToString("N1", Culture) + " Mn",
            >= 10_000m => "₺" + (value / 1_000m).ToString("N1", Culture) + " B",
            _ => CurrencyPrecise(value),
        };
    }

    /// <summary>%22,38 — SQL'in decimal(5,2) payı olduğu gibi.</summary>
    public static string Percent(decimal value) => "%" + value.ToString("N2", Culture);

    /// <summary>%14,2 — tek ondalık (değişim oranı).</summary>
    public static string Percent1(decimal value) => "%" + value.ToString("N1", Culture);

    /// <summary>Kas 26</summary>
    public static string MonthLabel(int year, int month) => $"{MonthsShort[month - 1]} {year % 100:00}";

    /// <summary>Kasım 2026</summary>
    public static string MonthLong(int year, int month) => new DateTime(year, month, 1).ToString("MMMM yyyy", Culture);

    /// <summary>30.11.2026</summary>
    public static string Date(DateOnly date) => date.ToString("dd.MM.yyyy", Culture);

    /// <summary>01.01.2026 – 30.11.2026</summary>
    public static string Range(DateOnly start, DateOnly end) => start == end ? Date(start) : $"{Date(start)} – {Date(end)}";
}
