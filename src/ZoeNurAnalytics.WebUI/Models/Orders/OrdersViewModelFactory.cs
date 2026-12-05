using System.Globalization;
using ZoeNurAnalytics.Entity.Dashboard;
using ZoeNurAnalytics.Entity.Orders;
using ZoeNurAnalytics.WebUI.Models.Components;
using ZoeNurAnalytics.WebUI.Models.Dashboard;
using ZoeNurAnalytics.WebUI.Services.Api;

namespace ZoeNurAnalytics.WebUI.Models.Orders;

/// <summary>Sipariş Yönetimi için toplanan ham sonuçlar. <see cref="Explore"/> null = API çağrılmadı (geçersiz filtre/kapsam yok).</summary>
public sealed record OrdersData(
    OrdersQuery Query,
    ResolvedDateRange Range,
    ApiResult<DataCoverageDto> Coverage,
    ApiResult<OrderExplorePage>? Explore,
    string? ExportAlert,
    int DrawerTimeoutMs);

/// <summary>
/// API sonuçlarını Sipariş Yönetimi bileşenlerine çevirir (F7 kuralları aynen: değer yalnız başarılı yanıttan; boş ≠ alınamadı;
/// tanımsız değer uydurulmaz). Toplama, filtreleme, sıralama ve sayfalama SQL'de yapıldı; burada yalnız sunum (metin, bağlantı).
/// </summary>
public static class OrdersViewModelFactory
{
    public const string PageTitle = "Sipariş Yönetimi";
    public const string Path = "/Orders";
    public const string ExportPath = "/Orders/Export";
    public const string DetailPathPrefix = "/Orders/Detail/";
    public const string DrawerId = "order-detail-drawer";

    /// <summary>API CSV sınırıyla aynı (Business <c>ValidationLimits.MaxExportRows</c>; testle korunur).</summary>
    public const int ExportRowLimit = 10_000;

    public static OrdersPageViewModel Build(OrdersData data)
    {
        var coverage = data.Coverage.IsSuccess ? data.Coverage.Value : null;
        var page = data.Explore is { IsSuccess: true } ok ? ok.Value : null;

        var header = new PageHeaderModel(PageTitle, "receipt_long",
            coverage is { TotalOrders: > 0 } c
                ? $"{TrFormat.Count(c.TotalOrders)} sentetik e-ticaret siparişi içinde sunucu tarafında filtreleme, arama, sıralama ve sayfalama."
                : "Sentetik e-ticaret siparişleri içinde sunucu tarafında filtreleme, arama, sıralama ve sayfalama.")
        {
            Badge = new BadgeModel("Sentetik Veri", BadgeTone.Slate, "Veriler gerçek değildir; deterministik olarak üretilmiş sentetik veri setidir."),
            GlobalFilter = BuildGlobalFilter(data, page),
        };

        return new OrdersPageViewModel(
            header,
            BuildNotice(data, coverage),
            BuildKpis(data, coverage, page),
            BuildFilter(data.Query),
            BuildTable(data, page),
            new DrawerModel(DrawerId, "Sipariş Detayı")
            {
                Subtitle = "Bir sipariş seçin",
                BodyPartial = "_OrderDetailSkeleton",
                BodyModel = StateMessages.Loading("Sipariş detayı"),
            },
            new OrdersDrawerStates(
                StateMessages.Loading("Sipariş detayı"),
                StateMessages.Unavailable("Sipariş detayı alınamadı: sunucuya ulaşılamıyor."),
                StateMessages.Timeout("Sipariş detayı zamanında gelmedi. Tekrar deneyin."),
                data.DrawerTimeoutMs));
    }

    // ---------- Başlık filtresi ve bilgi şeridi ----------

    private static GlobalFilterModel BuildGlobalFilter(OrdersData data, OrderExplorePage? page)
    {
        var range = data.Range;
        var keep = data.Query.ToRouteValues(includePage: false)
            .Where(kv => kv.Key is not ("range" or "start" or "end"))
            .ToDictionary(kv => kv.Key, kv => kv.Value);

        var filter = DashboardViewModelFactory.BuildFilter(range) with { Controller = "Orders", Keep = keep, ExportBadge = null };

        if (page is null)
        {
            return filter with { ExportBadge = ComponentStyles.Passive("Liste alınamadığı için dışa aktarma şu an kullanılamıyor.") };
        }
        if (page.TotalCount == 0)
        {
            return filter with { ExportBadge = ComponentStyles.Passive("Dışa aktarılacak kayıt yok: filtreyle eşleşen sipariş bulunmadı.") };
        }

        var exportValues = data.Query.ToRouteValues(includePage: false)
            .Where(kv => kv.Key != "size")
            .ToDictionary(kv => kv.Key, kv => kv.Value);
        var title = page.TotalCount > ExportRowLimit
            ? string.Format(TrFormat.Culture, "CSV en fazla {0:N0} satır içerir: {1:N0} kaydın geçerli sıralamaya göre ilk {0:N0} satırı indirilir.", ExportRowLimit, page.TotalCount)
            : string.Format(TrFormat.Culture, "Filtrelenen {0:N0} kaydı CSV olarak indir (UTF-8, noktalı virgül ayraçlı).", page.TotalCount);
        return filter with { ExportUrl = OrdersQuery.Url(ExportPath, exportValues), ExportTitle = title };
    }

    private static DataNoticeModel BuildNotice(OrdersData data, DataCoverageDto? coverage)
    {
        var range = data.Range;
        var coverageText = coverage?.LastOrderDate is { } last ? $"Sentetik veri seti: {TrFormat.Date(last)} tarihine kadar." : null;
        var todayText = coverage?.LastOrderDate is { } l
            ? $"Hazır aralıklar veri setinin son gününe göre hesaplanır: \"Bugün\" = {TrFormat.Date(l)} (veri tarihi)."
            : null;

        string? rangeText = range.IsValid
            ? $"Seçili aralık: {TrFormat.Range(range.Start!.Value, range.End!.Value)} ({TrFormat.Count(range.Days)} gün) · {DashboardDateFilter.Label(range.Preset)}"
            : null;

        var notices = range.Notices.ToList();
        if (data.Query.Errors.Count > 0)
        {
            notices.AddRange(data.Query.Errors);
        }

        var error = range.Error;
        if (!data.Coverage.IsSuccess)
        {
            error ??= "Veri setinin kapsamı alınamadı.";
            notices.Add(data.Coverage.Message ?? "API'ye ulaşılamıyor.");
        }
        if (error is null && data.Query.Errors.Count > 0)
        {
            error = "Filtre değerlerinden biri geçersiz; düzeltip yeniden deneyin.";
        }
        if (error is null && data.Explore is { Status: ApiResultStatus.BadRequest } bad)
        {
            error = bad.Message;
        }

        return new DataNoticeModel(coverageText, todayText, rangeText, notices, error);
    }

    // ---------- Özet kartları ----------

    private static IReadOnlyList<KpiCardModel> BuildKpis(OrdersData data, DataCoverageDto? coverage, OrderExplorePage? page)
    {
        var count = new KpiCardModel("Filtrelenen Sonuç", "filter_alt", KpiAccent.Blue);
        var volume = new KpiCardModel("Filtrelenen Hacim", "payments", KpiAccent.Lavender);
        var average = new KpiCardModel("Ortalama Sipariş Tutarı", "shopping_bag", KpiAccent.Orange);
        var completion = new KpiCardModel("Teslimat Başarısı", "task_alt", KpiAccent.Mint);

        if (page is null)
        {
            var (state, message) = Failure(data);
            return [count with { State = state, StateMessage = message }, volume with { State = state, StateMessage = message },
                    average with { State = state, StateMessage = message }, completion with { State = state, StateMessage = message }];
        }

        var s = page.Summary;
        string? share = coverage is { TotalOrders: > 0 } c
            ? TrFormat.Percent(Math.Round(s.TotalCount * 100m / c.TotalOrders, 2, MidpointRounding.AwayFromZero))
            : null;

        count = count with
        {
            State = ComponentState.Ready,
            Value = TrFormat.Count(s.TotalCount),
            CountValue = s.TotalCount,
            CountKey = "orders-count",
            ValueTitle = $"{TrFormat.Count(s.TotalCount)} sipariş",
            FooterLabel = "Genel veri tabanındaki payı",
            FooterValue = share ?? "—",
        };
        volume = volume with
        {
            State = ComponentState.Ready,
            Value = TrFormat.Currency(s.TotalAmount),
            CountValue = Math.Round(s.TotalAmount, 0, MidpointRounding.AwayFromZero),
            CountFormat = CountFormat.Currency,
            CountKey = "orders-volume",
            ValueTitle = TrFormat.CurrencyPrecise(s.TotalAmount),
            FooterLabel = "Kapsam",
            FooterValue = "Tüm durumlar · ciro değil",
        };
        average = s.AverageAmount is { } avg
            ? average with
            {
                State = ComponentState.Ready,
                Value = TrFormat.CurrencyPrecise(avg),
                CountValue = avg,
                CountFormat = CountFormat.CurrencyPrecise,
                CountKey = "orders-average",
                FooterLabel = "Hesap",
                FooterValue = "Hacim ÷ sipariş",
            }
            : average with { State = ComponentState.Empty, StateMessage = new StateMessageModel("Tanımsız", "Sipariş olmadığı için ortalama hesaplanmaz.", "block") };
        completion = s.CompletionRate is { } rate
            ? completion with
            {
                State = ComponentState.Ready,
                Value = TrFormat.Percent1(rate),
                ValueTitle = "Teslim ÷ (Teslim + İade + İptal) — R11",
                FooterLabel = "Teslim · İade · İptal",
                FooterValue = $"{TrFormat.Count(s.DeliveredCount)} · {TrFormat.Count(s.ReturnedCount)} · {TrFormat.Count(s.CancelledCount)}",
            }
            : completion with { State = ComponentState.Empty, StateMessage = new StateMessageModel("Tanımsız", "Sonuçlanmış (teslim, iade, iptal) sipariş yok.", "block") };

        return [count, volume, average, completion];
    }

    // ---------- Filtre kartı ----------

    public static OrdersFilterModel BuildFilter(OrdersQuery query)
    {
        var cities = new List<SelectOptionModel> { new("", "Tüm iller (81)", query.City is null) };
        cities.AddRange(TurkishCities.Alphabetical.Select(c =>
            new SelectOptionModel(c.Id.ToString(CultureInfo.InvariantCulture), $"{c.Name} ({OrderText.Plate(c.Id)})", query.City == c.Id)));

        var statuses = new List<SelectOptionModel> { new("", "Tüm durumlar", query.Status is null) };
        statuses.AddRange(Enum.GetValues<OrderStatus>().Select(st =>
            new SelectOptionModel(((byte)st).ToString(CultureInfo.InvariantCulture), OrderText.Status(st), query.Status == st)));

        // Form gönderilince korunacaklar: tarih (başlıktaki filtre), sıralama, sayfa boyutu. Sayfa numarası düşer.
        var hidden = query.ToRouteValues(includePage: false)
            .Where(kv => kv.Key is "range" or "start" or "end" or "sort" or "dir" or "size")
            .ToDictionary(kv => kv.Key, kv => kv.Value);

        return new OrdersFilterModel(
            Path,
            query.Search,
            cities,
            statuses,
            query.MinAmount?.ToString(CultureInfo.InvariantCulture),
            query.MaxAmount?.ToString(CultureInfo.InvariantCulture),
            hidden,
            BuildChips(query),
            ResetUrl(query),
            query.HasFilters);
    }

    /// <summary>"Filtreleri Temizle": il, durum, arama ve tutar düşer; tarih aralığı, sıralama ve sayfa boyutu korunur.</summary>
    public static string ResetUrl(OrdersQuery query) =>
        OrdersQuery.Url(Path, (query with { City = null, Status = null, Search = null, MinAmount = null, MaxAmount = null, Page = 1 }).ToRouteValues());

    private static IReadOnlyList<FilterChipModel> BuildChips(OrdersQuery query)
    {
        var chips = new List<FilterChipModel>();
        void Add(string label, OrdersQuery without) =>
            chips.Add(new FilterChipModel(label, OrdersQuery.Url(Path, (without with { Page = 1 }).ToRouteValues()), $"{label} filtresini kaldır"));

        if (query.Search is { } q) { Add($"Arama: {q}", query with { Search = null }); }
        if (query.City is { } city) { Add($"İl: {TurkishCities.Name(city)}", query with { City = null }); }
        if (query.Status is { } status) { Add($"Durum: {OrderText.Status(status)}", query with { Status = null }); }
        if (query.MinAmount is { } min) { Add($"En az: {TrFormat.CurrencyPrecise(min)}", query with { MinAmount = null }); }
        if (query.MaxAmount is { } max) { Add($"En çok: {TrFormat.CurrencyPrecise(max)}", query with { MaxAmount = null }); }
        return chips;
    }

    // ---------- Tablo ----------

    private static OrdersTableModel BuildTable(OrdersData data, OrderExplorePage? page)
    {
        var query = data.Query;
        var sortText = query.Sort switch
        {
            OrderSortField.Date => query.Dir == SortDirection.Desc ? "sipariş tarihi (yeniden eskiye)" : "sipariş tarihi (eskiden yeniye)",
            OrderSortField.Amount => query.Dir == SortDirection.Desc ? "tutar (yüksekten düşüğe)" : "tutar (düşükten yükseğe)",
            OrderSortField.OrderNo => query.Dir == SortDirection.Desc ? "sipariş no (Z→A)" : "sipariş no (A→Z)",
            OrderSortField.Customer => query.Dir == SortDirection.Desc ? "müşteri adı (Z→A)" : "müşteri adı (A→Z)",
            _ => "",
        };

        var table = new OrdersTableModel("Sipariş Listesi", $"Sıralama: {sortText}", BuildColumns(query))
        {
            Alert = data.ExportAlert,
        };

        if (page is null)
        {
            var (state, message) = Failure(data);
            return table with { State = state, StateMessage = message };
        }

        var pagination = BuildPagination(query, page);
        if (page.Items.Count == 0)
        {
            var message = page.TotalCount == 0
                ? StateMessages.Empty(query.HasFilters
                    ? "Seçilen filtrelere uyan sipariş bulunamadı. Filtreleri gevşetin ya da temizleyin."
                    : "Seçilen tarih aralığında sipariş yok.")
                : StateMessages.Empty(string.Format(TrFormat.Culture, "Bu sayfa boş: sonuç {0:N0} sayfa. Son sayfaya gidin.", page.TotalPages));
            return table with { State = ComponentState.Empty, StateMessage = message, Pagination = pagination };
        }

        return table with
        {
            State = ComponentState.Ready,
            Rows = page.Items.Select(Row).ToList(),
            Pagination = pagination,
        };
    }

    private static OrderRowModel Row(OrderExploreItemDto item) => new(
        item.OrderId,
        item.OrderNo,
        item.CustomerName,
        OrderText.Initials(item.CustomerName),
        item.CustomerEmail,
        item.CustomerNo,
        OrderText.Segment(item.CustomerSegment),
        OrderText.Plate(item.CityId),
        item.CityName,
        OrderText.ShortDate(item.OrderDate),
        OrderText.Time(item.OrderDate),
        TrFormat.CurrencyPrecise(item.TotalAmount),
        OrderText.PaymentMethod(item.PaymentMethod),
        OrderText.PaymentIcon(item.PaymentMethod),
        ComponentStyles.ForOrderStatus(item.Status),
        DetailPathPrefix + item.OrderId.ToString(CultureInfo.InvariantCulture));

    /// <summary>
    /// Kolon başlıkları. Sıralanabilir kolon bir bağlantıdır: aynı kolona tıklamak yönü çevirir, yeni kolon kendi doğal
    /// yönüyle başlar (tarih ve tutar: azalan · sipariş no ve müşteri: artan). Sayfa 1'e döner.
    /// </summary>
    private static IReadOnlyList<SortableColumnModel> BuildColumns(OrdersQuery query)
    {
        SortableColumnModel Sortable(string title, OrderSortField field, SortDirection natural, string align = "")
        {
            var active = query.Sort == field;
            var nextDir = active ? (query.Dir == SortDirection.Desc ? SortDirection.Asc : SortDirection.Desc) : natural;
            var url = OrdersQuery.Url(Path, (query with { Sort = field, Dir = nextDir, Page = 1 }).ToRouteValues());
            var aria = active ? (query.Dir == SortDirection.Desc ? "descending" : "ascending") : "none";
            var icon = active ? (query.Dir == SortDirection.Desc ? "arrow_downward" : "arrow_upward") : "unfold_more";
            var label = $"{title} kolonuna göre {(nextDir == SortDirection.Desc ? "azalan" : "artan")} sırala";
            return new SortableColumnModel(title, align, url, aria, icon, label);
        }

        return
        [
            Sortable("Sipariş No", OrderSortField.OrderNo, SortDirection.Asc),
            Sortable("Müşteri", OrderSortField.Customer, SortDirection.Asc),
            new("İl", "", null, "none", null, null),
            Sortable("Tarih", OrderSortField.Date, SortDirection.Desc),
            Sortable("Tutar", OrderSortField.Amount, SortDirection.Desc, "text-right"),
            new("Ödeme", "", null, "none", null, null),
            new("Durum", "text-center", null, "none", null, null),
            new("İşlem", "text-right", null, "none", null, null),
        ];
    }

    /// <summary>İlk · önceki · (1 … p−1 p p+1 … son) · sonraki · son; sayfa boyutu bağlantıları 1. sayfaya döner.</summary>
    public static PaginationModel BuildPagination(OrdersQuery query, OrderExplorePage page)
    {
        var total = Math.Max(page.TotalPages, 0);
        var current = query.Page;
        string UrlFor(int number) => OrdersQuery.Url(Path, (query with { Page = number }).ToRouteValues());

        var numbers = new SortedSet<int>();
        if (total > 0)
        {
            numbers.Add(1);
            numbers.Add(total);
            for (var p = Math.Max(1, current - 1); p <= Math.Min(total, current + 1); p++) { numbers.Add(p); }
        }

        var pages = new List<PageLinkModel>();
        var previous = 0;
        foreach (var n in numbers)
        {
            if (previous > 0 && n - previous > 1) { pages.Add(new PageLinkModel(null, null, false)); }
            pages.Add(new PageLinkModel(n, n == current ? null : UrlFor(n), n == current));
            previous = n;
        }

        var sizes = OrdersQuery.PageSizes
            .Select(size => new PageSizeLinkModel(size, OrdersQuery.Url(Path, (query with { Size = size, Page = 1 }).ToRouteValues()), size == query.Size))
            .ToList();

        var links = new PageLinksModel(
            FirstUrl: current > 1 && total > 0 ? UrlFor(1) : null,
            PreviousUrl: current > 1 && total > 0 ? UrlFor(Math.Min(current - 1, total)) : null,
            NextUrl: current < total ? UrlFor(current + 1) : null,
            LastUrl: current < total || (current > total && total > 0) ? UrlFor(total) : null,
            pages,
            sizes);

        return new PaginationModel(current, query.Size, page.Items.Count)
        {
            TotalCount = page.TotalCount,
            TotalPages = total,
            Links = links,
        };
    }

    // ---------- Durumlar ----------

    private static (ComponentState State, StateMessageModel Message) Failure(OrdersData data)
    {
        if (data.Explore is null && data.Query.Errors.Count > 0)
        {
            return (ComponentState.Error, new StateMessageModel("Filtre geçersiz", data.Query.Errors[0], "filter_alt_off"));
        }
        if (data.Explore is { Status: ApiResultStatus.BadRequest } bad)
        {
            return (ComponentState.Error, new StateMessageModel("Filtre reddedildi", bad.Message ?? "Filtre değerleri geçersiz.", "filter_alt_off"));
        }
        return DashboardViewModelFactory.Failure(data.Explore, data.Range);
    }

    // ---------- Sipariş detayı ----------

    public static OrderDetailResultModel BuildDetail(ApiResult<OrderDetailDto> result)
    {
        if (result.IsSuccess)
        {
            return new OrderDetailResultModel(Detail(result.Value!), ComponentState.Ready, null, 200);
        }
        return result.Status switch
        {
            ApiResultStatus.NotFound => new(null, ComponentState.Empty,
                new StateMessageModel("Sipariş bulunamadı", "Bu numarada bir sipariş yok ya da kaldırılmış.", "search_off"), 404),
            ApiResultStatus.BadRequest => new(null, ComponentState.Error,
                new StateMessageModel("Geçersiz sipariş", result.Message ?? "Sipariş numarası geçersiz.", "error"), 400),
            ApiResultStatus.Unavailable => new(null, ComponentState.Unavailable, StateMessages.Unavailable(result.Message ?? "API'ye ulaşılamıyor."), 503),
            ApiResultStatus.Timeout => new(null, ComponentState.Timeout, StateMessages.Timeout(result.Message ?? "Sorgu zamanında tamamlanmadı."), 504),
            _ => new(null, ComponentState.Error, StateMessages.Error(result.Message ?? "Sipariş detayı alınamadı."), 502),
        };
    }

    public static OrderDetailViewModel Detail(OrderDetailDto d)
    {
        var payment = d.Payment;
        var subtitleParts = new List<string> { OrderText.LongDateTime(d.OrderDate) };
        if (payment is not null) { subtitleParts.Add(OrderText.PaymentMethod(payment.Method)); }

        // Zaman çizelgesi YALNIZ veritabanındaki gerçek zaman damgalarından (en yeni üstte). "Hazırlandı" anı, kargo firması,
        // takip numarası şemada yok: uydurulmaz.
        var events = new List<(DateTime At, string Title, string Dot)> { (d.OrderDate, "Sipariş alındı", "bg-slate-400") };
        if (payment?.PaidAt is { } paid) { events.Add((paid, "Ödeme tahsil edildi", "bg-indigo-500")); }
        if (d.ShippedAt is { } shipped) { events.Add((shipped, "Kargoya verildi", "bg-blue-500")); }
        if (d.DeliveredAt is { } delivered) { events.Add((delivered, "Teslim edildi", "bg-emerald-500")); }
        if (payment?.RefundedAt is { } refunded) { events.Add((refunded, "Ödeme iade edildi", "bg-amber-500")); }
        var timeline = events
            .OrderByDescending(e => e.At)
            .Select(e => new OrderTimelineEventModel(e.Title, OrderText.LongDateTime(e.At),
                e.At.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture), e.Dot))
            .ToList();

        var note = d.Status switch
        {
            OrderStatus.Cancelled => "Güncel durum: İptal. İptalin zamanı veritabanında tutulmuyor; yalnız kayıtlı zamanlar gösterilir.",
            OrderStatus.Returned => "Güncel durum: İade. İade talebinin zamanı veritabanında tutulmuyor; yalnız kayıtlı zamanlar gösterilir.",
            _ => "Yalnız veritabanında kayıtlı zamanlar gösterilir (kargo firması ve takip numarası tutulmaz).",
        };

        var money = new List<OrderMoneyRowModel>
        {
            new("Ara Toplam", TrFormat.CurrencyPrecise(d.Subtotal), "text-on-surface"),
            new("İndirim", d.DiscountAmount > 0 ? "−" + TrFormat.CurrencyPrecise(d.DiscountAmount) : TrFormat.CurrencyPrecise(0), d.DiscountAmount > 0 ? "text-rose-700" : "text-on-surface"),
            new("Kargo Ücreti", d.ShippingFee > 0 ? TrFormat.CurrencyPrecise(d.ShippingFee) : "Ücretsiz", d.ShippingFee > 0 ? "text-on-surface" : "text-emerald-700"),
        };

        OrderPaymentModel? paymentModel = payment is null
            ? null
            : new OrderPaymentModel(
                OrderText.PaymentMethod(payment.Method),
                OrderText.PaymentIcon(payment.Method),
                OrderText.PaymentStatus(payment.Status),
                TrFormat.CurrencyPrecise(payment.Amount),
                payment.Amount != d.TotalAmount ? "Ödeme tutarı sipariş toplamından farklı (veritabanındaki değer gösterilir)." : null);

        return new OrderDetailViewModel(
            d.OrderId,
            d.OrderNo,
            ComponentStyles.ForOrderStatus(d.Status),
            string.Join(" • ", subtitleParts),
            new OrderCustomerModel(d.CustomerName, OrderText.Initials(d.CustomerName), OrderText.Segment(d.CustomerSegment), d.CustomerEmail, d.CustomerNo),
            new OrderAddressModel(d.ShipAddressLine, $"{d.ShipCityName} ({OrderText.Plate(d.ShipCityId)})", d.ShipRegion),
            timeline,
            note,
            d.Lines.Select(l => new OrderLineModel(
                l.ProductName, l.Sku, l.CategoryName,
                string.Format(TrFormat.Culture, "{0:N0} adet", l.Quantity),
                TrFormat.CurrencyPrecise(l.UnitPrice),
                TrFormat.CurrencyPrecise(l.LineTotal))).ToList(),
            money,
            TrFormat.CurrencyPrecise(d.TotalAmount),
            paymentModel);
    }
}
