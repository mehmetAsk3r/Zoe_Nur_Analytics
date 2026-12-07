using System.Text.Json;
using ZoeNurAnalytics.Entity.Dashboard;
using ZoeNurAnalytics.Entity.SalesIntelligence;
using ZoeNurAnalytics.WebUI.Models.Components;
using ZoeNurAnalytics.WebUI.Models.Dashboard;
using ZoeNurAnalytics.WebUI.Services.Api;
using ZoeNurAnalytics.WebUI.Services.Dashboard;
using ZoeNurAnalytics.WebUI.Services.SalesIntelligence;

namespace ZoeNurAnalytics.WebUI.Models.SalesIntelligence;

public sealed record SalesIntelligenceData(
    ResolvedDateRange Range,
    ApiResult<DataCoverageDto> Coverage,
    ResolvedComparison Comparison,
    ApiResult<IReadOnlyList<TopCategoryDto>>? Categories = null,
    ApiResult<RepeatCustomerRateDto>? RepeatRate = null,
    ApiResult<IReadOnlyList<TopCustomerDto>>? Customers = null,
    ApiResult<CategoryTrendDto>? CategoryTrend = null,
    ApiResult<PeriodComparisonDto>? PeriodComparison = null,
    ApiResult<IReadOnlyList<TopCityDto>>? Cities = null,
    ApiResult<IReadOnlyList<TopProductDto>>? Products = null);

public static class SalesIntelligenceViewModelFactory
{
    public const string PageTitle = "Satış Analitiği";
    private static readonly JsonSerializerOptions ChartJson = new() { PropertyNamingPolicy = null };

    public static SalesIntelligencePageViewModel Build(SalesIntelligenceData data)
    {
        var range = data.Range;
        var coverage = data.Coverage.IsSuccess ? data.Coverage.Value : null;

        var header = new PageHeaderModel(PageTitle, "insights", "Dönem karşılaştırmalı satış, kategori ve müşteri analizleri.")
        {
            Badge = new BadgeModel("Sentetik Veri", BadgeTone.Slate, "Veriler gerçektir yerine deterministik olarak üretilmiş sentetik veri setidir."),
            GlobalFilter = BuildFilter(range, data.Comparison),
        };

        return new SalesIntelligencePageViewModel(
            header,
            BuildNotice(data, coverage),
            BuildComparisonFilter(data.Comparison),
            BuildKpis(data),
            BuildPeriodComparisonCard(data),
            BuildCategoryComparisonChart(data),
            BuildCategoryTrend(data),
            BuildTopCustomers(data),
            BuildTopCities(data),
            BuildTopProducts(data),
            BuildTopCategories(data),
            BuildRepeatRate(data));
    }

    public static GlobalFilterModel BuildFilter(ResolvedDateRange range, ResolvedComparison comparison)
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
            Controller = "SalesIntelligence",
            Keep = BuildCompareKeep(comparison),
            ExportBadge = ComponentStyles.Passive("Dışa aktarma yalnızca Sipariş Yönetimi ekranında sunulur."),
        };
    }

    private static IReadOnlyDictionary<string, string> BuildCompareKeep(ResolvedComparison comparison)
    {
        var keep = new Dictionary<string, string> { ["compare"] = comparison.Key };
        if (comparison.Key == SalesIntelligencePageService.CompareCustom)
        {
            if (comparison.Start is { } s) keep["compareStart"] = s.ToString("yyyy-MM-dd", TrFormat.Culture);
            if (comparison.End is { } e) keep["compareEnd"] = e.ToString("yyyy-MM-dd", TrFormat.Culture);
        }
        return keep;
    }

    private static ComparisonFilterModel BuildComparisonFilter(ResolvedComparison comparison)
    {
        var presets = new[]
        {
            new ComparePresetOption(SalesIntelligencePageService.ComparePrevious, "Önceki Eşit Dönem", comparison.Key == SalesIntelligencePageService.ComparePrevious),
            new ComparePresetOption(SalesIntelligencePageService.ComparePreviousYear, "Önceki Yıl (Aynı Dönem)", comparison.Key == SalesIntelligencePageService.ComparePreviousYear),
            new ComparePresetOption(SalesIntelligencePageService.CompareCustom, "Özel Dönem", comparison.Key == SalesIntelligencePageService.CompareCustom),
        };
        return new ComparisonFilterModel(
            presets,
            comparison.Key == SalesIntelligencePageService.CompareCustom,
            comparison.Start?.ToString("yyyy-MM-dd", TrFormat.Culture),
            comparison.End?.ToString("yyyy-MM-dd", TrFormat.Culture),
            comparison.IsValid ? TrFormat.Range(comparison.Start!.Value, comparison.End!.Value) : "Karşılaştırma dönemi",
            comparison.Error);
    }

    private static DataNoticeModel BuildNotice(SalesIntelligenceData data, DataCoverageDto? coverage)
    {
        var range = data.Range;
        var coverageText = coverage?.LastOrderDate is { } last
            ? $"Sentetik veri seti: {TrFormat.Date(last)} tarihine kadar."
            : null;
        var todayText = coverage?.LastOrderDate is { } l
            ? $"Hazır aralıklar takvimin bugünü değil, veri setinin son gününe göre hesaplanır: \"Bugün\" = {TrFormat.Date(l)} (veri tarihi)."
            : null;

        string? rangeText = null;
        var notices = range.Notices.ToList();
        if (range.IsValid)
        {
            rangeText = $"Seçili ana dönem: {TrFormat.Range(range.Start!.Value, range.End!.Value)} ({TrFormat.Count(range.Days)} gün) - {DashboardDateFilter.Label(range.Preset)}";
        }
        if (data.Comparison.IsValid)
        {
            rangeText = (rangeText is null ? "" : rangeText + " | ") + $"Karşılaştırma: {TrFormat.Range(data.Comparison.Start!.Value, data.Comparison.End!.Value)}";
        }
        foreach (var n in data.Comparison.Notes) notices.Add(n);

        var error = range.Error ?? data.Comparison.Error;
        if (!data.Coverage.IsSuccess)
        {
            error ??= "Veri setinin kapsamı alınamadı.";
            notices.Add(data.Coverage.Message ?? "API'ye ulaşılamıyor.");
        }
        return new DataNoticeModel(coverageText, todayText, rangeText, notices, error);
    }

    // ---------- KPI'lar (S4/S6 özet) ----------
    private static IReadOnlyList<KpiCardModel> BuildKpis(SalesIntelligenceData data)
    {
        var revenue = new KpiCardModel("Toplam Ciro", "payments", KpiAccent.Blue);
        var orders = new KpiCardModel("Sipariş Sayısı", "receipt_long", KpiAccent.Lavender);
        var repeat = new KpiCardModel("Tekrar Alışveriş Oranı", "autorenew", KpiAccent.Mint);
        var rpc = new KpiCardModel("Müşteri Başına Ortalama Ciro", "person", KpiAccent.Orange);

        var cmp = data.PeriodComparison;
        if (cmp is not { IsSuccess: true })
        {
            var (state, message) = DashboardViewModelFactory.Failure(cmp, data.Range);
            return [revenue with { State = state, StateMessage = message }, orders with { State = state, StateMessage = message },
                    repeat with { State = state, StateMessage = message }, rpc with { State = state, StateMessage = message }];
        }

        var c = cmp.Value!;
        var cur = c.Current;
        var change = c.Change;
        var canShow = c.ChangeStatus == PeriodChangeStatus.Available;

        revenue = Kpi(revenue, "revenue", CountFormat.Currency, TrFormat.Currency(cur.Revenue), TrFormat.CurrencyPrecise(cur.Revenue), cur.Revenue,
            canShow ? change.RevenuePct : null, c.Comparison, "Ciroya giren sipariş", TrFormat.Count(cur.RevenueOrders));
        orders = Kpi(orders, "orders", CountFormat.Integer, TrFormat.Count(cur.TotalOrders), null, cur.TotalOrders,
            canShow ? change.TotalOrdersPct : null, c.Comparison, "Gün sayısı", TrFormat.Count(cur.Days));

        if (cur.RepeatRatePct is { } rate)
        {
            repeat = repeat with
            {
                State = ComponentState.Ready,
                Value = TrFormat.Percent(rate),
                Change = canShow && change.RepeatRatePointChange is { } rp ? FormatPointChange(rp) : null,
                ChangeIcon = canShow ? IconFor(change.RepeatRatePointChange) : null,
                ChangeTitle = canShow && change.RepeatRatePointChange is { } rp2 ? PointChangeTitle(rp2, c.Comparison) : null,
                FooterLabel = "Tekrar eden / satın alan",
                FooterValue = $"{TrFormat.Count(cur.RepeatCustomers)} / {TrFormat.Count(cur.PurchasingCustomers)}"
            };
        }
        else
        {
            repeat = repeat with { State = ComponentState.Empty, StateMessage = StateMessages.Empty("Seçilen dönemde satın alan müşteri yok; tekrar alışveriş oranı tanımsız.") };
        }

        if (cur.RevenuePerCustomer is { } per)
        {
            rpc = Kpi(rpc, "revenue-per-customer", CountFormat.CurrencyPrecise, TrFormat.CurrencyPrecise(per), null, per,
                canShow ? change.RevenuePerCustomerPct : null, c.Comparison, "Satın alan müşteri", TrFormat.Count(cur.PurchasingCustomers));
        }
        else
        {
            rpc = rpc with { State = ComponentState.Empty, StateMessage = StateMessages.Empty("Satın alan müşteri yok; müşteri başına ciro tanımsız.") };
        }

        return [revenue, orders, repeat, rpc];
    }

    private static KpiCardModel Kpi(KpiCardModel card, string key, CountFormat fmt, string value, string? title, decimal count, decimal? changePct, PeriodMetricsDto comparison, string footerLabel, string footerValue)
    {
        var (change, icon, changeTitle) = ChangeFromPct(changePct, comparison);
        return card with
        {
            State = ComponentState.Ready, Value = value, ValueTitle = title, CountValue = count, CountFormat = fmt, CountKey = key,
            Change = change, ChangeIcon = icon, ChangeTitle = changeTitle, FooterLabel = footerLabel, FooterValue = footerValue,
        };
    }

    private static (string? Text, string? Icon, string? Title) ChangeFromPct(decimal? pct, PeriodMetricsDto comparison)
    {
        if (pct is not { } v) return (null, null, null);
        var (sign, icon, word) = v switch { > 0 => ("+", "arrow_upward", "artış"), < 0 => ("-", "arrow_downward", "azalış"), _ => ("", "trending_flat", "değişim yok") };
        return ($"{sign}{TrFormat.Percent1(Math.Abs(v))}", icon, $"Karşılaştırma dönemine ({TrFormat.Range(comparison.StartDate, comparison.EndDate)}) göre {word}");
    }

    private static string FormatPointChange(decimal v)
    {
        var sign = v switch { > 0 => "+", < 0 => "-", _ => "" };
        return $"{sign}{TrFormat.Percent1(Math.Abs(v))} puan";
    }

    private static string? IconFor(decimal? v) => v switch { > 0 => "arrow_upward", < 0 => "arrow_downward", 0 => "trending_flat", _ => null };
    private static string? PointChangeTitle(decimal v, PeriodMetricsDto comparison)
    {
        var word = v switch { > 0 => "artış", < 0 => "azalış", _ => "değişim yok" };
        return $"Karşılaştırma dönemine ({TrFormat.Range(comparison.StartDate, comparison.EndDate)}) göre {word} (yüzde puan)";
    }

    // ---------- S6: Dönem karşılaştırma kartı ----------
    private static PeriodComparisonCardModel BuildPeriodComparisonCard(SalesIntelligenceData data)
    {
        var card = new PeriodComparisonCardModel("si-period-comparison", "Dönem Karşılaştırması (S6)", "Ana dönem ile karşılaştırma döneminin temel metrikleri");
        var cmp = data.PeriodComparison;
        if (cmp is not { IsSuccess: true })
        {
            var (state, message) = DashboardViewModelFactory.Failure(cmp, data.Range);
            return card with { State = state, StateMessage = message };
        }

        var c = cmp.Value!;
        var cur = c.Current;
        var prev = c.Comparison;
        var canShow = c.ChangeStatus == PeriodChangeStatus.Available;
        string na = "—";

        var rows = new List<ComparisonMetricRowModel>
        {
            Row("Toplam Ciro", TrFormat.Currency(cur.Revenue), TrFormat.Currency(prev.Revenue), canShow ? c.Change.RevenuePct : null, c),
            Row("Toplam Sipariş", TrFormat.Count(cur.TotalOrders), TrFormat.Count(prev.TotalOrders), canShow ? c.Change.TotalOrdersPct : null, c),
            Row("Ortalama Sepet", cur.AverageBasket is { } a ? TrFormat.CurrencyPrecise(a) : na, prev.AverageBasket is { } b ? TrFormat.CurrencyPrecise(b) : na, canShow ? c.Change.AverageBasketPct : null, c),
            Row("Satın Alan Müşteri", TrFormat.Count(cur.PurchasingCustomers), TrFormat.Count(prev.PurchasingCustomers), canShow ? c.Change.PurchasingCustomersPct : null, c),
            Row("Müşteri Başına Ciro", cur.RevenuePerCustomer is { } rc ? TrFormat.CurrencyPrecise(rc) : na, prev.RevenuePerCustomer is { } rp ? TrFormat.CurrencyPrecise(rp) : na, canShow ? c.Change.RevenuePerCustomerPct : null, c),
            RowPoint("Tekrar Alışveriş Oranı", cur.RepeatRatePct is { } rr ? TrFormat.Percent(rr) : na, prev.RepeatRatePct is { } pr ? TrFormat.Percent(pr) : na, canShow ? c.Change.RepeatRatePointChange : null, c),
        };

        var notes = new List<string>();
        if (c.ChangeStatus == PeriodChangeStatus.PeriodOutsideDataCoverage)
            notes.Add("Dönemlerden en az biri veri kapsamının tamamen içinde değil; eksik veri 'düşüş' gibi görünebileceği için yüzde değişim gösterilmiyor.");
        if (!c.SameLength)
            notes.Add($"Dönem uzunlukları farklı ({cur.Days} gün / {prev.Days} gün). Toplam farkı kısmen dönem uzunluğundan kaynaklanır.");
        if (c.ChangeStatus == PeriodChangeStatus.Available && (c.Change.RevenuePct is null && c.Change.TotalOrdersPct is null && c.Change.AverageBasketPct is null))
            notes.Add("Karşılaştırma döneminde bazı değerler 0 veya tanımsız olduğu için ilgili oranlar hesaplanmadı.");

        return card with
        {
            State = ComponentState.Ready,
            CurrentLabel = $"{TrFormat.Range(cur.StartDate, cur.EndDate)} ({cur.Days} gün)",
            ComparisonLabel = $"{TrFormat.Range(prev.StartDate, prev.EndDate)} ({prev.Days} gün)",
            Rows = rows,
            Notes = notes,
        };
    }

    private static ComparisonMetricRowModel Row(string label, string current, string comparison, decimal? pct, PeriodComparisonDto dto)
    {
        var (text, icon, title) = ChangeFromPct(pct, dto.Comparison);
        var tone = pct switch { > 0 => "text-emerald-700", < 0 => "text-rose-700", 0 => "text-slate-500", _ => "text-slate-400" };
        return new ComparisonMetricRowModel(label, current, comparison, text, icon, title, tone);
    }

    private static ComparisonMetricRowModel RowPoint(string label, string current, string comparison, decimal? point, PeriodComparisonDto dto)
    {
        var text = point is { } p ? FormatPointChange(p) : null;
        var icon = IconFor(point);
        var title = point is { } p2 ? PointChangeTitle(p2, dto.Comparison) : null;
        var tone = point switch { > 0 => "text-emerald-700", < 0 => "text-rose-700", 0 => "text-slate-500", _ => "text-slate-400" };
        return new ComparisonMetricRowModel(label, current, comparison, text, icon, title, tone);
    }

    // ---------- S6 grafik: Ana vs Karşılaştırma ----------
    private static ChartContainerModel BuildCategoryComparisonChart(SalesIntelligenceData data)
    {
        var chart = new ChartContainerModel("si-period-bars", "Dönemsel Satış Karşılaştırması (S6)", "Ana dönem ve karşılaştırma dönemi metrik karşılaştırması")
        {
            Legend =
            [
                new("Ana Dönem", "w-3.5 h-3 rounded bg-[#3B82F6]"),
                new("Karşılaştırma Dönemi", "w-3.5 h-3 rounded bg-[#C4B5FD]"),
            ],
        };
        var cmp = data.PeriodComparison;
        if (cmp is not { IsSuccess: true })
        {
            var (state, message) = DashboardViewModelFactory.Failure(cmp, data.Range);
            return chart with { State = state, StateMessage = message };
        }
        var c = cmp.Value!;
        var cur = c.Current;
        var prev = c.Comparison;

        var config = new
        {
            type = "bar",
            data = new
            {
                labels = new[] { "Ciro (Milyon TL)", "Sipariş (Bin)", "Müşteri (Bin)", "Ort. Sepet (TL)" },
                datasets = new object[]
                {
                    new { label = "Ana Dönem", data = new[] { Round(cur.Revenue/1_000_000m,2), Round(cur.TotalOrders/1000m,2), Round(cur.PurchasingCustomers/1000m,2), Round(cur.AverageBasket ?? 0m,2) }, backgroundColor = "#3B82F6", borderRadius = 6, maxBarThickness = 42 },
                    new { label = "Karşılaştırma Dönemi", data = new[] { Round(prev.Revenue/1_000_000m,2), Round(prev.TotalOrders/1000m,2), Round(prev.PurchasingCustomers/1000m,2), Round(prev.AverageBasket ?? 0m,2) }, backgroundColor = "#C4B5FD", borderRadius = 6, maxBarThickness = 42 },
                }
            },
            options = new
            {
                responsive = true,
                interaction = new { mode = "index", intersect = false },
                scales = new { x = new { grid = new { display = false } }, y = new { beginAtZero = true } },
            }
        };
        return chart with { State = ComponentState.Ready, ConfigJson = JsonSerializer.Serialize(config, ChartJson) };
    }

    private static decimal Round(decimal value, int digits) => Math.Round(value, digits, MidpointRounding.AwayFromZero);

    // ---------- S3: Kategori aylık trendi ----------
    private static ChartContainerModel BuildCategoryTrend(SalesIntelligenceData data)
    {
        var chart = new ChartContainerModel("si-category-trend", "Kategorilerin Aylık Performansı (S3)", "Seçili dönemde ciroya göre ilk 5 kategorinin aylık cirosu");
        var result = data.CategoryTrend;
        if (result is not { IsSuccess: true })
        {
            var (state, message) = DashboardViewModelFactory.Failure(result, data.Range);
            return chart with { State = state, StateMessage = message };
        }
        var trend = result.Value!;
        if (trend.Months.Count == 0 || trend.Series.Count == 0)
        {
            return chart with { State = ComponentState.Empty, StateMessage = StateMessages.Empty("Seçilen aralıkta kategori satışı yok.") };
        }

        string[] palette = ["#3B82F6", "#8B5CF6", "#10B981", "#F59E0B", "#F43F5E"];
        string[] dotClasses = ["bg-[#3B82F6]", "bg-[#8B5CF6]", "bg-[#10B981]", "bg-[#F59E0B]", "bg-[#F43F5E]"];
        var labels = trend.Months.Select(m => TrFormat.MonthLabel(m.Year, m.Month) + (m.IsPartialMonth ? "*" : "")).ToArray();
        var datasets = trend.Series.Select((s, i) => (object)new
        {
            type = "line",
            label = s.CategoryName,
            data = s.Revenue.Select(v => Math.Round(v / 1_000_000m, 2)).ToArray(),
            borderColor = palette[i % palette.Length],
            backgroundColor = palette[i % palette.Length],
            borderWidth = 2.5,
            tension = 0.3,
            pointRadius = 3,
            pointBackgroundColor = "#ffffff",
            pointBorderWidth = 2,
        }).ToArray();

        var config = new
        {
            type = "line",
            data = new { labels, datasets },
            options = new
            {
                interaction = new { mode = "index", intersect = false },
                scales = new
                {
                    x = new { grid = new { display = false } },
                    y = new { beginAtZero = true, title = new { display = true, text = "Milyon TL" } }
                }
            }
        };

        var legend = trend.Series.Select((s, i) => new ChartLegendItem(s.CategoryName, $"w-3.5 h-1.5 rounded-full {dotClasses[i % dotClasses.Length]}")).ToList();
        var subtitle = "Seçili dönemde ciroya göre ilk 5 kategorinin aylık cirosu" + (trend.Months.Any(m => m.IsPartialMonth) ? " (* kısmi ay)" : "");
        return chart with { State = ComponentState.Ready, Subtitle = subtitle, ConfigJson = JsonSerializer.Serialize(config, ChartJson), Legend = legend };
    }

    // ---------- S1: Top müşteriler ----------
    private static TableContainerModel BuildTopCustomers(SalesIntelligenceData data)
    {
        var table = new TableContainerModel("Ciroya Göre İlk 20 Müşteri (S1)", "Ciro (iptal/iade hariç), sipariş sayısı ve ortalama sepet",
            [new("#", "text-center w-10"), new("Müşteri"), new("Segment"), new("İl"), new("Sipariş", "text-right"), new("Ciro", "text-right"), new("Ort. Sepet", "text-right"), new("Pay", "text-right"), new("Son Sipariş", "text-right")]);
        var result = data.Customers;
        if (result is not { IsSuccess: true })
        {
            var (state, message) = DashboardViewModelFactory.Failure(result, data.Range);
            return table with { State = state, StateMessage = message };
        }
        var rows = result.Value!;
        if (rows.Count == 0)
            return table with { State = ComponentState.Empty, StateMessage = StateMessages.Empty("Seçilen aralıkta satın alan müşteri yok.") };

        var items = rows.Select((c, i) => new TopCustomerRowModel(
            i + 1, c.CustomerNo, c.CustomerName,
            c.Segment == ZoeNurAnalytics.Entity.Orders.CustomerSegment.Corporate ? "Kurumsal" : "Bireysel",
            c.CityName,
            TrFormat.Count(c.OrderCount), TrFormat.Currency(c.Revenue), TrFormat.CurrencyPrecise(c.AverageBasket),
            TrFormat.Percent(c.RevenueSharePct), TrFormat.Date(c.LastOrderDate))).ToList();
        return table with { State = ComponentState.Ready, RowsPartial = "_TopCustomerRows", RowsModel = items };
    }

    // ---------- S2: En çok satış yapılan şehirler ----------
    private static RankingListModel BuildTopCities(SalesIntelligenceData data)
    {
        var list = new RankingListModel("si-top-cities", "En Çok Satış Yapılan Şehirler (S2)", "Teslimat iline göre ciro ve toplam ciro içindeki pay");
        var result = data.Cities;
        if (result is not { IsSuccess: true })
        {
            var (state, message) = DashboardViewModelFactory.Failure(result, data.Range);
            return list with { State = state, StateMessage = message };
        }
        var rows = result.Value!;
        if (rows.Count == 0)
            return list with { State = ComponentState.Empty, StateMessage = StateMessages.Empty("Seçilen aralıkta satış yok.") };

        var max = rows.Max(c => c.Revenue);
        var items = rows.Select((c, i) => new RankingItemModel(
            i + 1, c.CityName, TrFormat.Currency(c.Revenue),
            TrFormat.Percent(c.RevenueSharePct),
            DashboardViewModelFactory.BarPercent(c.Revenue, max),
            $"{TrFormat.Count(c.OrderCount)} sipariş")).ToList();
        return list with { State = ComponentState.Ready, Items = items, Badge = $"İlk {items.Count} şehir" };
    }

    // ---------- S4: En yüksek gelir sağlayan ürünler ----------
    private static TableContainerModel BuildTopProducts(SalesIntelligenceData data)
    {
        var table = new TableContainerModel("En Yüksek Gelir Sağlayan Ürünler (S4)", "Ciroya göre ilk 10 ürün — iptal/iade hariç",
            [new("#", "text-center w-10"), new("Ürün & SKU"), new("Kategori"), new("Satış Adedi", "text-right"), new("Toplam Ciro", "text-right"), new("Ciro Payı", "text-center")]);
        var result = data.Products;
        if (result is not { IsSuccess: true })
        {
            var (state, message) = DashboardViewModelFactory.Failure(result, data.Range);
            return table with { State = state, StateMessage = message };
        }
        var rows = result.Value!;
        if (rows.Count == 0)
            return table with { State = ComponentState.Empty, StateMessage = StateMessages.Empty("Seçilen aralıkta satış yok.") };

        var items = rows.Select((p, i) => new ProductRowModel(
            i + 1, p.ProductName, p.Sku, p.CategoryName, TrFormat.Count(p.UnitsSold) + " adet",
            TrFormat.Currency(p.Revenue), TrFormat.Percent(p.RevenueSharePct))).ToList();
        return table with { State = ComponentState.Ready, RowsPartial = "_TopProductRows", RowsModel = items };
    }

    // ---------- Ek: Top kategoriler (Sales Intelligence API) ----------
    private static TableContainerModel BuildTopCategories(SalesIntelligenceData data)
    {
        var table = new TableContainerModel("Ciroya Göre İlk 10 Kategori", "Seçili dönemde iptal ve iade hariç ciro",
            [new("#", "text-center w-10"), new("Kategori"), new("Satış Adedi", "text-right"), new("Sipariş", "text-right"), new("Ciro", "text-right")]);
        var result = data.Categories;
        if (result is not { IsSuccess: true })
        {
            var (state, message) = DashboardViewModelFactory.Failure(result, data.Range);
            return table with { State = state, StateMessage = message };
        }
        var rows = result.Value!;
        if (rows.Count == 0)
            return table with { State = ComponentState.Empty, StateMessage = StateMessages.Empty("Seçilen aralıkta satış yok.") };

        var items = rows.Select((c, i) => new TopCategoryRowModel(i + 1, c.CategoryName, TrFormat.Count(c.UnitsSold), TrFormat.Currency(c.Revenue), TrFormat.Count(c.OrderCount))).ToList();
        return table with { State = ComponentState.Ready, RowsPartial = "_TopCategoryRows", RowsModel = items };
    }

    // ---------- S4: Tekrar alışveriş ----------
    private static RepeatRateCardModel BuildRepeatRate(SalesIntelligenceData data)
    {
        var card = new RepeatRateCardModel("Tekrar Alışveriş Oranı (S4)");
        var result = data.RepeatRate;
        if (result is not { IsSuccess: true })
        {
            var (state, message) = DashboardViewModelFactory.Failure(result, data.Range);
            return card with { State = state, StateMessage = message };
        }
        var r = result.Value!;
        if (r.PurchasingCustomers == 0)
            return card with { State = ComponentState.Empty, StateMessage = StateMessages.Empty("Seçilen aralıkta satın alan müşteri yok.") };

        var single = r.PurchasingCustomers - r.RepeatCustomers;
        return card with
        {
            State = ComponentState.Ready,
            RateText = r.RepeatRatePct is { } pct ? TrFormat.Percent(pct) : "—",
            PurchasingCustomersText = TrFormat.Count(r.PurchasingCustomers),
            RepeatCustomersText = TrFormat.Count(r.RepeatCustomers),
            SingleOrderCustomersText = TrFormat.Count(single),
            Note = "Tekrar alışveriş: seçili dönemde en az 2 kez ciroya giren siparişi olan müşteri."
        };
    }
}


