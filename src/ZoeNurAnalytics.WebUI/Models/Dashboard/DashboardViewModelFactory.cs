using System.Text.Json;
using ZoeNurAnalytics.Entity.Dashboard;
using ZoeNurAnalytics.Entity.Orders;
using ZoeNurAnalytics.Entity.SalesIntelligence;
using ZoeNurAnalytics.WebUI.Models.Components;
using ZoeNurAnalytics.WebUI.Services.Api;

namespace ZoeNurAnalytics.WebUI.Models.Dashboard;

/// <summary>
/// Genel Bakış için API'den gelen ham sonuçlar. Geçersiz filtrede bölüm sonuçları null'dır (API çağrılmadı).
/// </summary>
public sealed record DashboardData(
    ResolvedDateRange Range,
    ApiResult<DataCoverageDto> Coverage,
    (DateOnly Start, DateOnly End)? PreviousPeriod = null,
    ApiResult<DashboardKpiDto>? Kpis = null,
    ApiResult<DashboardKpiDto>? PreviousKpis = null,
    ApiResult<RepeatCustomerRateDto>? RepeatRate = null,
    ApiResult<MonthlySalesTrendDto>? Trend = null,
    ApiResult<IReadOnlyList<TopCategoryDto>>? Categories = null,
    ApiResult<IReadOnlyList<TopCityDto>>? Cities = null,
    ApiResult<IReadOnlyList<OrderStatusShareDto>>? Status = null,
    ApiResult<IReadOnlyList<TopProductDto>>? Products = null,
    ApiResult<IReadOnlyList<TopProductByUnitsDto>>? ProductsByUnits = null);

/// <summary>
/// API sonuçlarını D-B bileşenlerine çevirir. Kurallar (F7 §9):
/// <list type="bullet">
/// <item>Değer yalnız başarılı yanıttan yazılır; hata, bağlantı yok, zaman aşımı ayrı durumlardır ve sayı göstermez.</item>
/// <item>Başarılı ama boş sonuç = <see cref="ComponentState.Empty"/>; gerçek sıfır (0 sipariş) KPI'da "0" olarak yazılır.</item>
/// <item>Tanımsız değer (ör. siparişsiz aralıkta ortalama sepet) uydurulmaz.</item>
/// </list>
/// Hesaplar sunum aritmetiğidir (yüzde değişim, çubuk genişliği, pay); toplama ve sıralama SQL'de yapıldı.
/// </summary>
public static class DashboardViewModelFactory
{
    public const string PageTitle = "Genel Bakış";
    /// <summary>
    /// F8: CSV dışa aktarma (R10) yalnız sipariş listesi içindir (Sipariş Yönetimi). Genel Bakış'ın özetleri dışa aktarılmaz;
    /// düğme "Yakında" değil, gerekçesiyle PASİF (AGENTS §6.6).
    /// </summary>
    public const string ExportPassiveReason = "Genel Bakış özetleri dışa aktarılmaz. Sipariş listesi CSV olarak Sipariş Yönetimi ekranından indirilir.";

    private static readonly JsonSerializerOptions ChartJson = new() { PropertyNamingPolicy = null };

    public static DashboardPageViewModel Build(DashboardData data)
    {
        var range = data.Range;
        var coverage = data.Coverage.IsSuccess ? data.Coverage.Value : null;

        var header = new PageHeaderModel(PageTitle, "analytics", "Sentetik e-ticaret sipariş verisinin konsolide özeti.")
        {
            Badge = new BadgeModel("Sentetik Veri", BadgeTone.Slate, "Veriler gerçek değildir; deterministik olarak üretilmiş sentetik veri setidir."),
            GlobalFilter = BuildFilter(range),
        };

        return new DashboardPageViewModel(
            header,
            BuildNotice(data, coverage),
            BuildKpis(data, coverage),
            BuildTrend(data),
            BuildCategories(data),
            BuildCities(data),
            BuildStatus(data),
            BuildProducts(data),
            BuildProductsByUnits(data));
    }

    // ---------- Filtre ve bilgi şeridi ----------

    public static GlobalFilterModel BuildFilter(ResolvedDateRange range)
    {
        var activeKey = DashboardDateFilter.Key(range.Preset);
        var presets = DashboardDateFilter.Presets
            .Select(p => new FilterPresetLinkModel(p.Key, p.Label, p.Preset == range.Preset))
            .ToList();
        return new GlobalFilterModel(
            presets,
            CustomActive: range.Preset == DateRangePreset.Custom,
            CustomStart: range.Start?.ToString("yyyy-MM-dd", TrFormat.Culture),
            CustomEnd: range.End?.ToString("yyyy-MM-dd", TrFormat.Culture),
            RangeLabel: range.IsValid ? TrFormat.Range(range.Start!.Value, range.End!.Value) : "Tarih aralığı",
            ActiveKey: activeKey)
        {
            ExportBadge = ComponentStyles.Passive(ExportPassiveReason),
        };
    }

    private static DataNoticeModel BuildNotice(DashboardData data, DataCoverageDto? coverage)
    {
        var range = data.Range;
        var coverageText = coverage?.LastOrderDate is { } last
            ? $"Sentetik veri seti: {TrFormat.Date(last)} tarihine kadar."
            : null;
        var todayText = coverage?.LastOrderDate is { } l
            ? $"Hazır aralıklar takvimin bugününe değil veri setinin son gününe göre hesaplanır: \"Bugün\" = {TrFormat.Date(l)} (veri tarihi)."
            : null;

        string? rangeText = null;
        var notices = range.Notices.ToList();
        if (range.IsValid)
        {
            rangeText = $"Seçili aralık: {TrFormat.Range(range.Start!.Value, range.End!.Value)} ({TrFormat.Count(range.Days)} gün) · {DashboardDateFilter.Label(range.Preset)}";
            notices.Add(data.PreviousPeriod is { } p
                ? $"Değişim oranları önceki eşit dönemle karşılaştırılır: {TrFormat.Range(p.Start, p.End)}."
                : "Önceki eşit dönem veri kapsamının dışında kaldığı için değişim oranı gösterilmiyor.");
        }

        var error = range.Error;
        if (!data.Coverage.IsSuccess)
        {
            error ??= "Veri setinin kapsamı alınamadı.";
            notices.Add(data.Coverage.Message ?? "API'ye ulaşılamıyor.");
        }

        return new DataNoticeModel(coverageText, todayText, rangeText, notices, error);
    }

    // ---------- KPI kartları ----------

    private static IReadOnlyList<KpiCardModel> BuildKpis(DashboardData data, DataCoverageDto? coverage)
    {
        var orders = new KpiCardModel("Toplam Sipariş", "shopping_cart", KpiAccent.Blue);
        var revenue = new KpiCardModel("Toplam Ciro", "payments", KpiAccent.Lavender);
        var customers = new KpiCardModel("Toplam Müşteri", "group", KpiAccent.Mint);
        var basket = new KpiCardModel("Ortalama Sepet Tutarı (AOV)", "shopping_bag", KpiAccent.Orange);

        if (data.Kpis is not { IsSuccess: true } kpiResult)
        {
            var (state, message) = Failure(data.Kpis, data.Range);
            return [orders with { State = state, StateMessage = message }, revenue with { State = state, StateMessage = message },
                    customers with { State = state, StateMessage = message }, basket with { State = state, StateMessage = message }];
        }

        var k = kpiResult.Value!;
        var prev = data.PreviousKpis is { IsSuccess: true } p ? p.Value : null;
        var period = data.PreviousPeriod;

        // Toplam Sipariş — alt satır: teslim edilen (durum dağılımından; alınamadıysa "—")
        var delivered = data.Status is { IsSuccess: true } s
            ? s.Value!.FirstOrDefault(x => x.Status == OrderStatus.Delivered)?.OrderCount
            : null;
        orders = Ready(orders, "orders", CountFormat.Integer, TrFormat.Count(k.TotalOrders), null, k.TotalOrders, prev?.TotalOrders, period,
            "Teslim edilen", delivered is { } d ? TrFormat.Count(d) + " sipariş" : "—");

        // Toplam Ciro — alt satır: günlük ortalama (seçili aralığın veri kapsamındaki günleri)
        var days = DashboardDateFilter.DaysWithinCoverage(data.Range, coverage);
        revenue = Ready(revenue, "revenue", CountFormat.Currency, TrFormat.Currency(k.Revenue), TrFormat.CurrencyPrecise(k.Revenue), k.Revenue, prev?.Revenue, period,
            "Günlük ortalama", days > 0 ? TrFormat.Currency(k.Revenue / days) : "—");

        // Toplam Müşteri — alt satır: tekrar alışveriş oranı (mevcut repeat-customer-rate ucu)
        var repeat = data.RepeatRate is { IsSuccess: true } r ? r.Value : null;
        customers = Ready(customers, "customers", CountFormat.Integer, TrFormat.Count(k.CustomerCount), null, k.CustomerCount, prev?.CustomerCount, period,
            "Tekrar alışveriş oranı",
            repeat?.RepeatRatePct is { } rate ? $"{TrFormat.Percent(rate)} ({TrFormat.Count(repeat.RepeatCustomers)})" : "—");

        // Ortalama Sepet — tanımsızsa (ciroya giren sipariş yok) değer UYDURULMAZ
        basket = k.AverageBasket is { } aov
            ? Ready(basket, "aov", CountFormat.CurrencyPrecise, TrFormat.CurrencyPrecise(aov), null, aov, prev?.AverageBasket, period,
                "Ciroya giren sipariş", TrFormat.Count(k.RevenueOrders))
            : basket with
            {
                State = ComponentState.Empty,
                StateMessage = StateMessages.Empty("Ciroya giren sipariş yok; ortalama sepet tanımsız."),
            };

        return [orders, revenue, customers, basket];
    }

    private static KpiCardModel Ready(KpiCardModel card, string countKey, CountFormat countFormat, string value, string? valueTitle, decimal current, decimal? previous,
        (DateOnly Start, DateOnly End)? period, string footerLabel, string footerValue)
    {
        var (change, icon, title) = Change(current, previous, period);
        return card with
        {
            State = ComponentState.Ready,
            Value = value,
            ValueTitle = valueTitle,
            CountValue = current,
            CountFormat = countFormat,
            CountKey = countKey,
            Change = change,
            ChangeIcon = icon,
            ChangeTitle = title,
            FooterLabel = footerLabel,
            FooterValue = footerValue,
        };
    }

    /// <summary>
    /// Yüzde değişim = (cari − önceki) ÷ önceki × 100. Önceki dönem kapsam dışındaysa ya da önceki değer 0/tanımsızsa
    /// oran YAZILMAZ (sahte artış/azalış yok).
    /// </summary>
    public static (string? Text, string? Icon, string? Title) Change(decimal current, decimal? previous, (DateOnly Start, DateOnly End)? period)
    {
        if (period is not { } p || previous is not { } prev || prev == 0)
        {
            return (null, null, null);
        }
        var pct = Math.Round((current - prev) / prev * 100m, 1, MidpointRounding.AwayFromZero);
        var (sign, icon, word) = pct switch
        {
            > 0 => ("+", "arrow_upward", "artış"),
            < 0 => ("−", "arrow_downward", "azalış"),
            _ => ("", "trending_flat", "değişim yok"),
        };
        return ($"{sign}{TrFormat.Percent1(Math.Abs(pct))}", icon,
            $"Önceki eşit döneme ({TrFormat.Range(p.Start, p.End)}) göre {word}");
    }

    // ---------- Trend ----------

    private static ChartContainerModel BuildTrend(DashboardData data)
    {
        var chart = new ChartContainerModel("dashboard-trend", "Aylık Ciro ve Sipariş Hacmi Trendi (Son 12 Ay)",
            "Seçili aralığın bitiş ayı dahil son 12 takvim ayı · koyu çubuk: seçili aralıktaki aylar")
        {
            Legend =
            [
                new("Ciro (₺ Milyon)", "w-3.5 h-3 rounded bg-gradient-to-t from-[#93B4F5] to-[#C4B5FD]"),
                new("Sipariş Hacmi (Bin Adet)", "w-3.5 h-1.5 rounded-full bg-[#10B981]"),
            ],
        };

        if (data.Trend is not { IsSuccess: true } result)
        {
            var (state, message) = Failure(data.Trend, data.Range);
            return chart with { State = state, StateMessage = message };
        }

        var trend = result.Value!;
        if (trend.Months.Count == 0)
        {
            return chart with
            {
                State = ComponentState.Empty,
                StateMessage = StateMessages.Empty($"{TrFormat.Range(trend.WindowStart, trend.WindowEnd)} penceresinde satış yok."),
            };
        }

        var partial = trend.Months.Any(m => m.IsPartialMonth);
        var first = trend.Months[0];
        var last = trend.Months[^1];
        var subtitle = $"{TrFormat.MonthLabel(first.Year, first.Month)} – {TrFormat.MonthLabel(last.Year, last.Month)} · seçili aralığın bitiş ayı dahil son 12 ay · koyu çubuk: seçili aralık"
                       + (partial ? $" · * kısmi ay ({TrFormat.Date(trend.WindowEnd)} tarihine kadar)" : "");

        var config = new
        {
            type = "bar",
            data = new
            {
                labels = trend.Months.Select(m => TrFormat.MonthLabel(m.Year, m.Month) + (m.IsPartialMonth ? "*" : "")).ToArray(),
                datasets = new object[]
                {
                    new
                    {
                        type = "bar", label = "Ciro (₺ Milyon)", yAxisID = "y", order = 2,
                        data = trend.Months.Select(m => Math.Round(m.Revenue / 1_000_000m, 2)).ToArray(),
                        borderRadius = 6, maxBarThickness = 38,
                    },
                    new
                    {
                        type = "line", label = "Sipariş Hacmi (Bin Adet)", yAxisID = "y1", order = 1,
                        data = trend.Months.Select(m => Math.Round(m.OrderCount / 1_000m, 2)).ToArray(),
                        borderColor = "#10B981", backgroundColor = "#10B981", borderWidth = 2.5, tension = 0.35,
                        pointRadius = 3, pointBackgroundColor = "#ffffff", pointBorderWidth = 2,
                    },
                },
            },
            options = new
            {
                interaction = new { mode = "index", intersect = false },
                scales = new
                {
                    x = new { grid = new { display = false } },
                    y = new { position = "left", beginAtZero = true, title = new { display = true, text = "₺ Milyon" } },
                    y1 = new { position = "right", beginAtZero = true, grid = new { drawOnChartArea = false }, title = new { display = true, text = "Bin adet" } },
                },
            },
            // chart-setup.js: biçimlendiriciler ve D-B çubuk degrade'si (seçili aralık dışı aylar soluk)
            zn = new { format = "trend", inRange = trend.Months.Select(m => m.IsInSelectedRange).ToArray() },
        };

        return chart with { State = ComponentState.Ready, Subtitle = subtitle, ConfigJson = JsonSerializer.Serialize(config, ChartJson) };
    }

    // ---------- Kategoriler ----------

    private static RankingListModel BuildCategories(DashboardData data)
    {
        var list = new RankingListModel("dashboard-categories", "Gelire Göre İlk 10 Kategori", "Ciro (iptal ve iade hariç) ve toplam ciro içindeki pay");
        if (data.Categories is not { IsSuccess: true } result)
        {
            var (state, message) = Failure(data.Categories, data.Range);
            return list with { State = state, StateMessage = message };
        }

        var rows = result.Value!;
        if (rows.Count == 0)
        {
            return list with { State = ComponentState.Empty, StateMessage = StateMessages.Empty("Seçilen aralıkta satış yok.") };
        }

        // Pay paydası = aynı aralığın KPI cirosu (= 30 kategorinin toplamı). KPI alınamadıysa pay yazılmaz.
        var total = data.Kpis is { IsSuccess: true } k && k.Value!.Revenue > 0 ? k.Value.Revenue : (decimal?)null;
        var max = rows.Max(c => c.Revenue);
        var items = rows.Select((c, i) => new RankingItemModel(
            i + 1, c.CategoryName, TrFormat.Currency(c.Revenue),
            total is { } t ? TrFormat.Percent(Math.Round(c.Revenue / t * 100m, 2, MidpointRounding.AwayFromZero)) : null,
            BarPercent(c.Revenue, max),
            $"{TrFormat.Count(c.UnitsSold)} adet · {TrFormat.Count(c.OrderCount)} sipariş")).ToList();

        return list with { State = ComponentState.Ready, Items = items, Badge = $"İlk {items.Count} kategori" };
    }

    /// <summary>Çubuk genişliği: en yüksek değere göre %; sıfırdan büyük değer en az %2 görünür.</summary>
    public static int BarPercent(decimal value, decimal max) =>
        max <= 0 || value <= 0 ? 0 : Math.Max(2, (int)Math.Round(value / max * 100m, MidpointRounding.AwayFromZero));

    // ---------- İller ----------

    private static CityGridModel BuildCities(DashboardData data)
    {
        var grid = new CityGridModel("dashboard-cities", "Satışlara Göre İlk 10 İl (Türkiye)", "Teslimat iline göre ciro ve toplam ciro içindeki pay")
        {
            MapBadge = ComponentStyles.Passive("Harita detayı bu sürümün kapsamında değil (R10)."),
        };
        if (data.Cities is not { IsSuccess: true } result)
        {
            var (state, message) = Failure(data.Cities, data.Range);
            return grid with { State = state, StateMessage = message };
        }

        var rows = result.Value!;
        if (rows.Count == 0)
        {
            return grid with { State = ComponentState.Empty, StateMessage = StateMessages.Empty("Seçilen aralıkta satış yok.") };
        }

        var items = rows.Select((c, i) => new CityTileModel(
            c.CityId.ToString("00", TrFormat.Culture), c.CityName,
            $"{TrFormat.Count(c.OrderCount)} sipariş", TrFormat.CurrencyCompact(c.Revenue),
            TrFormat.Percent(c.RevenueSharePct), i == 0)).ToList();
        return grid with { State = ComponentState.Ready, Items = items };
    }

    // ---------- Sipariş durumu ----------

    private static StatusDonutModel BuildStatus(DashboardData data)
    {
        var donut = new StatusDonutModel("dashboard-status", "Sipariş Durumu Dağılımı", "Tüm siparişlerin durumlara göre dağılımı");
        if (data.Status is not { IsSuccess: true } result)
        {
            var (state, message) = Failure(data.Status, data.Range);
            return donut with { State = state, StateMessage = message };
        }

        // Lejant sırası D-B'deki gibi: Teslim · Kargoda · Hazırlanıyor · İptal · İade
        OrderStatus[] order = [OrderStatus.Delivered, OrderStatus.Shipped, OrderStatus.Preparing, OrderStatus.Cancelled, OrderStatus.Returned];
        var rows = order.Select(st => result.Value!.FirstOrDefault(x => x.Status == st) ?? new OrderStatusShareDto(st, 0, null)).ToList();
        var total = rows.Sum(r => (long)r.OrderCount);
        if (total == 0)
        {
            return donut with { State = ComponentState.Empty, StateMessage = StateMessages.Empty("Seçilen aralıkta sipariş yok.") };
        }

        var items = rows.Select(r =>
        {
            var (_, dot, label) = ComponentStyles.ForStatusChart(r.Status);
            return new StatusLegendItemModel(label, dot, TrFormat.Count(r.OrderCount),
                r.SharePct is { } pct ? TrFormat.Percent(pct) : "—", ComponentStyles.StatusShareText(r.Status));
        }).ToList();

        var config = new
        {
            type = "doughnut",
            data = new
            {
                labels = rows.Select(r => ComponentStyles.ForStatusChart(r.Status).Label).ToArray(),
                datasets = new object[]
                {
                    new
                    {
                        data = rows.Select(r => r.OrderCount).ToArray(),
                        backgroundColor = rows.Select(r => ComponentStyles.ForStatusChart(r.Status).Hex).ToArray(),
                        borderColor = "#ffffff", borderWidth = 2, hoverOffset = 4,
                    },
                },
            },
            options = new { cutout = "72%" },
            zn = new { format = "donut", shares = rows.Select(r => r.SharePct).ToArray() },
        };

        return donut with
        {
            State = ComponentState.Ready,
            Items = items,
            CenterValue = TrFormat.Count(total),
            CenterCount = total,
            ConfigJson = JsonSerializer.Serialize(config, ChartJson),
        };
    }

    // ---------- Ürünler ----------

    private static TableContainerModel BuildProducts(DashboardData data)
    {
        var table = new TableContainerModel("En Çok Satan İlk 10 Ürün (Satış Adedi & Ciro)", "Ciroya göre ilk 10 ürün · Ciro Payı: aralığın toplam cirosu içindeki pay (stok bilgisi yok)",
            [new("#", "text-center w-10"), new("Ürün & SKU"), new("Kategori"), new("Satış Adedi", "text-right"), new("Toplam Ciro", "text-right"), new("Ciro Payı", "text-center")]);

        if (data.Products is not { IsSuccess: true } result)
        {
            var (state, message) = Failure(data.Products, data.Range);
            return table with { State = state, StateMessage = message };
        }

        var rows = result.Value!;
        if (rows.Count == 0)
        {
            return table with { State = ComponentState.Empty, StateMessage = StateMessages.Empty("Seçilen aralıkta satış yok.") };
        }

        var items = rows.Select((p, i) => new ProductRowModel(
            i + 1, p.ProductName, p.Sku, p.CategoryName, TrFormat.Count(p.UnitsSold) + " adet",
            TrFormat.Currency(p.Revenue), TrFormat.Percent(p.RevenueSharePct))).ToList();
        return table with { State = ComponentState.Ready, RowsPartial = "_TopProductRows", RowsModel = items };
    }

    private static TableContainerModel BuildProductsByUnits(DashboardData data)
    {
        var table = new TableContainerModel("Satış Adedine Göre İlk 10 Ürün (D11)", "Satış adedi azalan sıralama · Ciro ve Ciro Payı aynı R1 tanımıyla",
            [new("#", "text-center w-10"), new("Ürün & SKU"), new("Kategori"), new("Satış Adedi", "text-right"), new("Toplam Ciro", "text-right"), new("Ciro Payı", "text-center")]);

        if (data.ProductsByUnits is not { IsSuccess: true } result)
        {
            var (state, message) = Failure(data.ProductsByUnits, data.Range);
            return table with { State = state, StateMessage = message };
        }

        var rows = result.Value!;
        if (rows.Count == 0)
        {
            return table with { State = ComponentState.Empty, StateMessage = StateMessages.Empty("Seçilen aralıkta satış yok.") };
        }

        var items = rows.Select((p, i) => new ProductRowModel(
            i + 1, p.ProductName, p.Sku, p.CategoryName, TrFormat.Count(p.UnitsSold) + " adet",
            TrFormat.Currency(p.Revenue), TrFormat.Percent(p.RevenueSharePct))).ToList();
        return table with { State = ComponentState.Ready, RowsPartial = "_TopProductRows", RowsModel = items };
    }

    // ---------- Ortak ----------

    /// <summary>Başarısız (ya da hiç yapılmamış) çağrının bileşen durumu ve mesajı.</summary>
    public static (ComponentState State, StateMessageModel Message) Failure<T>(ApiResult<T>? result, ResolvedDateRange range)
    {
        if (result is null)
        {
            // Çağrı yapılmadı: geçersiz filtre ya da kapsam alınamadı.
            return range.Error is not null && range.Error.StartsWith("Veri setinin kapsamı", StringComparison.Ordinal)
                ? (ComponentState.Unavailable, StateMessages.Unavailable(range.Error))
                : (ComponentState.Error, new StateMessageModel("Tarih aralığı geçersiz", range.Error ?? "Geçerli bir tarih aralığı seçin.", "event_busy"));
        }

        return result.Status switch
        {
            ApiResultStatus.Unavailable => (ComponentState.Unavailable, StateMessages.Unavailable(result.Message ?? "API'ye ulaşılamıyor.")),
            ApiResultStatus.Timeout => (ComponentState.Timeout, StateMessages.Timeout(result.Message ?? "Sorgu zamanında tamamlanmadı.")),
            ApiResultStatus.BadRequest => (ComponentState.Error, new StateMessageModel("İstek reddedildi", result.Message ?? "İstek parametreleri geçersiz.", "event_busy")),
            _ => (ComponentState.Error, StateMessages.Error(result.Message ?? "Veriler şu an alınamadı.")),
        };
    }
}
