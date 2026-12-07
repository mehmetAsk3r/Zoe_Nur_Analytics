using ZoeNurAnalytics.WebUI.Models.Components;
using ZoeNurAnalytics.WebUI.Models.Dashboard;

namespace ZoeNurAnalytics.WebUI.Models.SalesIntelligence;

public enum CompareMode { PreviousPeriod, PreviousYear, Custom }

public sealed record ComparePresetOption(string Key, string Label, bool IsActive);

/// <summary>Karşılaştırma dönemi seçimi (S6). Ana dönem Dashboard global filtresiyle seçilir.</summary>
public sealed record ComparisonFilterModel(
    IReadOnlyList<ComparePresetOption> Presets,
    bool CustomActive,
    string? CustomStart,
    string? CustomEnd,
    string RangeLabel,
    string? Error)
{
    public IDictionary<string, string> RouteFor(string compare, string? start = null, string? end = null)
    {
        var values = new Dictionary<string, string> { ["compare"] = compare };
        if (start is not null) values["compareStart"] = start;
        if (end is not null) values["compareEnd"] = end;
        return values;
    }
}

/// <summary>Dönem karşılaştırması kartı (S6).</summary>
public sealed record ComparisonMetricRowModel(
    string Label,
    string CurrentValue,
    string ComparisonValue,
    string? ChangeText,
    string? ChangeIcon,
    string? ChangeTitle,
    string ChangeToneClass);

public sealed record PeriodComparisonCardModel(string Id, string Title, string Subtitle)
{
    public ComponentState State { get; init; } = ComponentState.Loading;
    public StateMessageModel? StateMessage { get; init; }
    public string? CurrentLabel { get; init; }
    public string? ComparisonLabel { get; init; }
    public IReadOnlyList<ComparisonMetricRowModel> Rows { get; init; } = [];
    public IReadOnlyList<string> Notes { get; init; } = [];
}

/// <summary>İlk müşteriler tablosu satırı (S1).</summary>
public sealed record TopCustomerRowModel(
    int Rank, string CustomerNo, string CustomerName, string Segment, string City,
    string OrderCount, string Revenue, string AverageBasket, string Share, string LastOrderDate);

/// <summary>İlk kategoriler tablosu satırı (S2).</summary>
public sealed record TopCategoryRowModel(int Rank, string CategoryName, string UnitsSold, string Revenue, string OrderCount);

/// <summary>Tekrar alışveriş özeti (S4).</summary>
public sealed record RepeatRateCardModel(string Title)
{
    public ComponentState State { get; init; } = ComponentState.Loading;
    public StateMessageModel? StateMessage { get; init; }
    public string? RateText { get; init; }
    public string? PurchasingCustomersText { get; init; }
    public string? RepeatCustomersText { get; init; }
    public string? SingleOrderCustomersText { get; init; }
    public string? Note { get; init; }
}

public sealed record SalesIntelligencePageViewModel(
    PageHeaderModel Header,
    DataNoticeModel Notice,
    ComparisonFilterModel ComparisonFilter,
    IReadOnlyList<KpiCardModel> Kpis,
    PeriodComparisonCardModel PeriodComparison,
    ChartContainerModel CategoryComparisonChart,
    ChartContainerModel CategoryTrend,
    TableContainerModel TopCustomers,
    RankingListModel TopCities,
    TableContainerModel TopProducts,
    TableContainerModel TopCategories,
    RepeatRateCardModel RepeatRate);
