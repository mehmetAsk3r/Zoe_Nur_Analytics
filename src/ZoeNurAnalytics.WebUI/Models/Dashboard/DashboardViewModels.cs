using ZoeNurAnalytics.WebUI.Models.Components;

namespace ZoeNurAnalytics.WebUI.Models.Dashboard;

/// <summary>Global filtrede bir hazır aralık bağlantısı (GET ?range=key).</summary>
public sealed record FilterPresetLinkModel(string Key, string Label, bool IsActive);

/// <summary>
/// D-B başlık eylem çubuğu: hazır aralık sekmeleri · özel tarih aralığı · dışa aktar · verileri yenile.
/// Çalışır: sekmeler ve özel aralık sayfayı aynı sözleşmeyle yeniden ister (GET, sorgu dizesi).
/// F8: hangi sayfanın filtresi olduğu (<see cref="Controller"/>) ve tarih değişirken KORUNACAK diğer sorgu değerleri
/// (<see cref="Keep"/>: Sipariş Yönetimi'nde il, durum, arama, tutar, sıralama, sayfa boyutu) parametre oldu.
/// Dışa aktar: <see cref="ExportUrl"/> doluysa çalışan indirme bağlantısı; değilse pasif ve <see cref="ExportBadge"/> ile gerekçeli.
/// </summary>
public sealed record GlobalFilterModel(
    IReadOnlyList<FilterPresetLinkModel> Presets,
    bool CustomActive,
    string? CustomStart,      // yyyy-MM-dd (input type=date değeri)
    string? CustomEnd,
    string RangeLabel,        // "01.01.2026 – 30.11.2026" ya da "Tarih aralığı"
    string ActiveKey)         // yenile bağlantısı için
{
    public string Controller { get; init; } = "Dashboard";
    public IReadOnlyDictionary<string, string> Keep { get; init; } = new Dictionary<string, string>();
    public string? ExportUrl { get; init; }
    public string? ExportTitle { get; init; }
    public BadgeModel? ExportBadge { get; init; }

    /// <summary>Bağlantının bütün sorgu değerleri: korunanlar + tarih.</summary>
    public IDictionary<string, string> RouteFor(string range, string? start = null, string? end = null)
    {
        var values = new Dictionary<string, string>(Keep) { ["range"] = range };
        if (start is not null) { values["start"] = start; }
        if (end is not null) { values["end"] = end; }
        return values;
    }
}

/// <summary>Veri kapsamı şeridi: sentetik veri setinin son tarihi, seçili aralık ve açıklamalar.</summary>
public sealed record DataNoticeModel(
    string? CoverageText,          // "Sentetik veri seti: 30.11.2026 tarihine kadar."
    string? TodayExplanation,      // hazır filtrelerin veri tarihine göre çalıştığı
    string? RangeText,             // "Seçili aralık: … (334 gün)"
    IReadOnlyList<string> Notices, // kısmi / kapsam dışı aralık
    string? Error);                // geçersiz filtre ya da kapsam alınamadı

/// <summary>Sıralı liste satırı (D-B "Gelire Göre İlk 10 Kategori": ad · tutar · pay · çubuk).</summary>
public sealed record RankingItemModel(int Rank, string Name, string ValueText, string? ShareText, int BarPercent, string Detail);

public sealed record RankingListModel(string Id, string Title, string Subtitle)
{
    public ComponentState State { get; init; } = ComponentState.Loading;
    public StateMessageModel? StateMessage { get; init; }
    public IReadOnlyList<RankingItemModel> Items { get; init; } = [];
    public string? Badge { get; init; }
}

/// <summary>İl kutucuğu (D-B "Satışlara Göre İlk 10 İl": plaka · ad · sipariş · pay).</summary>
public sealed record CityTileModel(string PlateCode, string Name, string OrdersText, string RevenueText, string ShareText, bool IsTop);

public sealed record CityGridModel(string Id, string Title, string Subtitle)
{
    public ComponentState State { get; init; } = ComponentState.Loading;
    public StateMessageModel? StateMessage { get; init; }
    public IReadOnlyList<CityTileModel> Items { get; init; } = [];
    public BadgeModel? MapBadge { get; init; }
}

/// <summary>Donut lejant satırı (D-B "Status Legend &amp; Breakdown").</summary>
public sealed record StatusLegendItemModel(string Label, string DotClass, string CountText, string ShareText, string ShareClass);

public sealed record StatusDonutModel(string Id, string Title, string Subtitle)
{
    public ComponentState State { get; init; } = ComponentState.Loading;
    public StateMessageModel? StateMessage { get; init; }
    public string? ConfigJson { get; init; }
    public string? CenterValue { get; init; }
    /// <summary>Ortadaki toplamın sayacı (F7.1); son metin yine <see cref="CenterValue"/>.</summary>
    public long? CenterCount { get; init; }
    public string CenterLabel { get; init; } = "Toplam Sipariş";
    public IReadOnlyList<StatusLegendItemModel> Items { get; init; } = [];
}

/// <summary>Ürün tablosu satırı (D-B "En Çok Satan İlk 10 Ürün"; "Durum/Stokta" yerine "Ciro Payı", R3).</summary>
public sealed record ProductRowModel(int Rank, string Name, string Sku, string Category, string UnitsText, string RevenueText, string ShareText);

/// <summary>Genel Bakış (F7/F10-B1): D-B'deki sırayla bütün bölümler.</summary>
public sealed record DashboardPageViewModel(
    PageHeaderModel Header,
    DataNoticeModel Notice,
    IReadOnlyList<KpiCardModel> Kpis,
    ChartContainerModel Trend,
    RankingListModel Categories,
    CityGridModel Cities,
    StatusDonutModel Status,
    TableContainerModel Products,
    TableContainerModel ProductsByUnits);
