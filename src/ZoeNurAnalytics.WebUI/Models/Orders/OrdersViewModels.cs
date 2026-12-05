using ZoeNurAnalytics.WebUI.Models.Components;
using ZoeNurAnalytics.WebUI.Models.Dashboard;

namespace ZoeNurAnalytics.WebUI.Models.Orders;

/// <summary>Sipariş Yönetimi (F8): tasarımdaki sırayla bütün bölümler.</summary>
public sealed record OrdersPageViewModel(
    PageHeaderModel Header,
    DataNoticeModel Notice,
    IReadOnlyList<KpiCardModel> Kpis,
    OrdersFilterModel Filter,
    OrdersTableModel Table,
    DrawerModel Drawer,
    OrdersDrawerStates DrawerStates);

/// <summary>Seçim kutusu seçeneği (değer URL'deki değerdir).</summary>
public sealed record SelectOptionModel(string Value, string Label, bool IsSelected);

/// <summary>Etkin filtre çipi: metin + o filtreyi kaldıran bağlantı.</summary>
public sealed record FilterChipModel(string Label, string RemoveUrl, string RemoveLabel);

/// <summary>
/// "Gelişmiş Operasyonel Filtreler" kartı: GET formu (/Orders). Tarih aralığı başlıktaki global filtrede; burada gizli alanla korunur.
/// Sıralama ve sayfa boyutu da gizli alanla korunur; sayfa numarası düşer (filtre değişince 1. sayfa).
/// </summary>
public sealed record OrdersFilterModel(
    string Action,
    string? Search,
    IReadOnlyList<SelectOptionModel> Cities,
    IReadOnlyList<SelectOptionModel> Statuses,
    string? MinAmount,
    string? MaxAmount,
    IReadOnlyDictionary<string, string> Hidden,
    IReadOnlyList<FilterChipModel> Chips,
    string ResetUrl,
    bool HasFilters);

/// <summary>Sıralanabilir kolon başlığı. <see cref="SortUrl"/> null ise kolon sıralanmaz.</summary>
public sealed record SortableColumnModel(string Title, string AlignClass, string? SortUrl, string AriaSort, string? Icon, string? SortLabel);

/// <summary>Tablo satırı — bütün metinler sunucuda biçimlenir (tr-TR), Razor yalnız yazar.</summary>
public sealed record OrderRowModel(
    int OrderId,
    string OrderNo,
    string CustomerName,
    string Initials,
    string CustomerContact,
    string CustomerNo,
    BadgeModel Segment,
    string CityPlate,
    string CityName,
    string DateText,
    string TimeText,
    string AmountText,
    string PaymentText,
    string PaymentIcon,
    BadgeModel Status,
    string DetailUrl);

/// <summary>CSV dışa aktarma çubuğu (tablo başlığının sağı).</summary>
public sealed record OrdersExportModel(string? Url, string? Note, string? DisabledReason, int RowLimit);

public sealed record OrdersTableModel(string Title, string Subtitle, IReadOnlyList<SortableColumnModel> Columns)
{
    public ComponentState State { get; init; } = ComponentState.Loading;
    public StateMessageModel? StateMessage { get; init; }
    public IReadOnlyList<OrderRowModel> Rows { get; init; } = [];
    public PaginationModel? Pagination { get; init; }
    public OrdersExportModel? Export { get; init; }
    /// <summary>İstemci tarafı geri bildirimi (ör. CSV 429) — üstte uyarı olarak gösterilir.</summary>
    public string? Alert { get; init; }
}

/// <summary>
/// Çekmecenin istemcide çizilen durumları (fetch hiç yanıt alamadığında: ağ yok / zaman aşımı). Sunucunun yanıt verdiği her durum
/// (404, 503, 504, 400) sunucuda çizilmiş parça olarak gelir. Metinler burada: JS metin üretmez, şablonu kopyalar.
/// </summary>
public sealed record OrdersDrawerStates(StateMessageModel Loading, StateMessageModel Unavailable, StateMessageModel Timeout, int TimeoutMs);

// ---------- Sipariş detayı ----------

/// <summary>Çekmece başlığındaki ve gövdesindeki her şey (bkz. OrderDetailDto: yalnız veritabanındaki gerçek alanlar).</summary>
public sealed record OrderDetailViewModel(
    int OrderId,
    string OrderNo,
    BadgeModel Status,
    string Subtitle,
    OrderCustomerModel Customer,
    OrderAddressModel Address,
    IReadOnlyList<OrderTimelineEventModel> Timeline,
    string? TimelineNote,
    IReadOnlyList<OrderLineModel> Lines,
    IReadOnlyList<OrderMoneyRowModel> Money,
    string TotalText,
    OrderPaymentModel? Payment);

public sealed record OrderCustomerModel(string Name, string Initials, BadgeModel Segment, string Email, string CustomerNo);

public sealed record OrderAddressModel(string Line, string CityText, string Region);

/// <summary>Zaman çizelgesi olayı. <see cref="Tone"/>: nokta rengi sınıfı (TAM metin, Tailwind tarar).</summary>
public sealed record OrderTimelineEventModel(string Title, string WhenText, string WhenIso, string DotClass);

public sealed record OrderLineModel(string ProductName, string Sku, string CategoryName, string QuantityText, string UnitPriceText, string LineTotalText);

public sealed record OrderMoneyRowModel(string Label, string ValueText, string ValueClass);

public sealed record OrderPaymentModel(string MethodText, string MethodIcon, BadgeModel Status, string AmountText, string? AmountNote);

/// <summary>Detay isteğinin sonucu: ya dolu model ya da durum (404/503/504/hata).</summary>
public sealed record OrderDetailResultModel(OrderDetailViewModel? Detail, ComponentState State, StateMessageModel? Message, int StatusCode);
