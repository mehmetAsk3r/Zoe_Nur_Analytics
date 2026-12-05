namespace ZoeNurAnalytics.WebUI.Models.Components;

/// <summary>Boş · yükleniyor · hata · yakında durumlarının ortak metni.</summary>
public sealed record StateMessageModel(string Title, string Message, string Icon);

public static class StateMessages
{
    public static StateMessageModel Loading(string title = "Yükleniyor") =>
        new(title, "Veriler hazırlanıyor…", "progress_activity");

    public static StateMessageModel Empty(string message = "Seçilen ölçütlere uyan kayıt bulunamadı.") =>
        new("Sonuç yok", message, "inbox");

    public static StateMessageModel Error(string message = "Veriler şu an alınamadı. Lütfen biraz sonra tekrar deneyin.") =>
        new("Veri alınamadı", message, "error");

    public static StateMessageModel Unavailable(string message = "API'ye ya da veri kaynağına şu an ulaşılamıyor. API çalışıyor mu?") =>
        new("Bağlantı yok", message, "cloud_off");

    public static StateMessageModel Timeout(string message = "Sorgu zamanında tamamlanmadı. Daha kısa bir aralık deneyin ya da biraz sonra yenileyin.") =>
        new("Zaman aşımı", message, "hourglass_disabled");

    /// <summary>Henüz uygulanmamış bölüm — sahte veri yerine açık bilgi.</summary>
    public static StateMessageModel Pending(string phase) =>
        new("Henüz bağlanmadı", $"Bu bölüm {phase} aşamasında canlı API verisine bağlanacak.", "schedule");
}

/// <summary>KPI kartı (Stitch D-B). <see cref="Value"/> yalnız <see cref="ComponentState.Ready"/>'de gösterilir.</summary>
public sealed record KpiCardModel(string Title, string Icon, KpiAccent Accent)
{
    public ComponentState State { get; init; } = ComponentState.Pending;
    public string? Value { get; init; }
    public string? Change { get; init; }
    /// <summary>Değişim yönü ikonu (arrow_upward / arrow_downward / trending_flat).</summary>
    public string? ChangeIcon { get; init; }
    /// <summary>Değişimin açıklaması (önceki dönem tarihleri) — title ve ekran okuyucu metni.</summary>
    public string? ChangeTitle { get; init; }
    /// <summary>Değerin tam/okunur açıklaması (title).</summary>
    public string? ValueTitle { get; init; }
    public string? FooterLabel { get; init; }
    public string? FooterValue { get; init; }
    public StateMessageModel? StateMessage { get; init; }

    /// <summary>
    /// Sayaç animasyonunun (F7.1, motion-counters.js) hedef sayısı — yalnız Ready'de dolu. Ekranda kalan son metin
    /// HER ZAMAN sunucunun ürettiği <see cref="Value"/>'dur; sayaç yalnız ara kareleri çizer, değeri değiştirmez.
    /// </summary>
    public decimal? CountValue { get; init; }

    public CountFormat CountFormat { get; init; } = CountFormat.Integer;

    /// <summary>Sayacın önceki değerini hatırlamak için kararlı anahtar (ör. "orders"). Filtre değişince eski gerçek değerden başlar.</summary>
    public string? CountKey { get; init; }

    public ComponentStyles.KpiAccentStyle Style => ComponentStyles.Kpi(Accent);
}

/// <summary>Sayaç biçimi — sunucudaki <c>TrFormat</c> ile aynı Türkçe biçimler (motion-counters.js).</summary>
public enum CountFormat
{
    /// <summary>671.898</summary>
    Integer,
    /// <summary>₺7.515.908.889 (kuruşsuz)</summary>
    Currency,
    /// <summary>₺12.575,41</summary>
    CurrencyPrecise,
}

/// <summary>Sayaç öznitelikleri (data-zn-count…) — kültürden bağımsız sayı ve biçim anahtarı.</summary>
public static class CountAttributes
{
    public static string? Number(decimal? value) => value?.ToString(System.Globalization.CultureInfo.InvariantCulture);

    public static string Format(CountFormat format) => format switch
    {
        CountFormat.Currency => "currency0",
        CountFormat.CurrencyPrecise => "currency2",
        _ => "int",
    };
}

/// <summary>Sayfa başlığı kartı (D-B "Title &amp; Executive Action Bar").</summary>
public sealed record PageHeaderModel(string Title, string Icon, string Description)
{
    public BadgeModel? Badge { get; init; }

    /// <summary>Doluysa başlığın sağında global tarih filtresi (GlobalFilterBar ViewComponent) çizilir (F7).</summary>
    public Dashboard.GlobalFilterModel? GlobalFilter { get; init; }
}

/// <summary>Filtre çubuğundaki tek alan (S-B "Analiz Parametreleri &amp; Filtreler").</summary>
public sealed record FilterFieldModel(string Label, string Icon, string Placeholder, string IconTone = "text-primary");

/// <summary>
/// Filtre çubuğu. <see cref="IsEnabled"/> false ise alanlar ve düğmeler devre dışıdır, "Yakında" rozeti görünür.
/// Gerçek filtre davranışı F7/F8/F9'da bağlanır (URL sorgu dizesi, docs/api.md).
/// </summary>
public sealed record FilterBarModel(string Title, IReadOnlyList<FilterFieldModel> Fields)
{
    public IReadOnlyList<string> Presets { get; init; } = [];
    public bool IsEnabled { get; init; }
    public string? Note { get; init; }
    public BadgeModel? PendingBadge { get; init; }
}

/// <summary>
/// Sayfalama. F6/F7'de toplam kayıt API'de yoktu (TD12) → "sonraki sayfa var mı" sayfadaki satır sayısından çıkarılıyordu.
/// F8: Order Explorer toplamı bilir (<see cref="TotalCount"/> + <see cref="TotalPages"/>) ve sayfa geçişi GERÇEK bağlantılardır
/// (<see cref="Links"/>: GET sorgu dizesi; JavaScript gerekmez). Links yoksa eski düğme biçimi çizilir (bileşen kataloğu).
/// </summary>
public sealed record PaginationModel(int PageNumber, int PageSize, int ItemCount)
{
    public static readonly IReadOnlyList<int> PageSizes = [25, 50, 100];

    public bool IsEnabled { get; init; } = true;
    public long? TotalCount { get; init; }
    public int? TotalPages { get; init; }
    public PageLinksModel? Links { get; init; }

    public bool HasPrevious => IsEnabled && PageNumber > 1;
    public bool HasNext => IsEnabled && (TotalPages is { } pages ? PageNumber < pages : ItemCount >= PageSize);
    public int FirstItem => ItemCount == 0 ? 0 : (PageNumber - 1) * PageSize + 1;
    public int LastItem => ItemCount == 0 ? 0 : FirstItem + ItemCount - 1;
}

/// <summary>Sayfa bağlantıları (F8). <see cref="PageLinkModel.Number"/> null = "…" (atlanan sayfalar).</summary>
public sealed record PageLinksModel(
    string? FirstUrl,
    string? PreviousUrl,
    string? NextUrl,
    string? LastUrl,
    IReadOnlyList<PageLinkModel> Pages,
    IReadOnlyList<PageSizeLinkModel> Sizes);

public sealed record PageLinkModel(int? Number, string? Url, bool IsCurrent);

public sealed record PageSizeLinkModel(int Size, string Url, bool IsCurrent);

/// <summary>Grafik kutusu (D-B kart başlığı + lejant). Tuval yalnız <see cref="ComponentState.Ready"/>'de çizilir.</summary>
public sealed record ChartContainerModel(string Id, string Title, string Subtitle)
{
    public ComponentState State { get; init; } = ComponentState.Pending;
    public StateMessageModel? StateMessage { get; init; }
    public IReadOnlyList<ChartLegendItem> Legend { get; init; } = [];
    public string HeightClass { get; init; } = "h-80";
    /// <summary>Chart.js yapılandırması (JSON). data-chart özniteliğine KODLANARAK yazılır; Html.Raw yok.</summary>
    public string? ConfigJson { get; init; }
}

public sealed record ChartLegendItem(string Label, string SwatchClass);

/// <summary>Tablo kutusu (D-B "High Density Responsive Table"). Satırlar <see cref="RowsPartial"/> ile çizilir.</summary>
public sealed record TableContainerModel(string Title, string Subtitle, IReadOnlyList<TableColumn> Columns)
{
    public ComponentState State { get; init; } = ComponentState.Pending;
    public StateMessageModel? StateMessage { get; init; }
    public string? RowsPartial { get; init; }
    public object? RowsModel { get; init; }
    public PaginationModel? Pagination { get; init; }
}

public sealed record TableColumn(string Title, string AlignClass = "");

/// <summary>Sağdan açılan çekmece. Gövde <see cref="BodyPartial"/> ile doldurulur (sipariş detayı F8).</summary>
public sealed record DrawerModel(string Id, string Title)
{
    public string? Subtitle { get; init; }
    public string? BodyPartial { get; init; }
    public object? BodyModel { get; init; }
    public StateMessageModel? StateMessage { get; init; }
}
