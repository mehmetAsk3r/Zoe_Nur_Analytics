using Microsoft.Extensions.Caching.Memory;
using ZoeNurAnalytics.Entity.Dashboard;
using ZoeNurAnalytics.WebUI.Models.Dashboard;
using ZoeNurAnalytics.WebUI.Models.SalesIntelligence;
using ZoeNurAnalytics.WebUI.Services.Api;
using ZoeNurAnalytics.WebUI.Services.Dashboard;

namespace ZoeNurAnalytics.WebUI.Services.SalesIntelligence;

public sealed record SalesIntelligenceQuery(
    string? Range, DateOnly? Start, DateOnly? End,
    string? Compare, DateOnly? CompareStart, DateOnly? CompareEnd);

public interface ISalesIntelligencePageService
{
    Task<SalesIntelligencePageViewModel> BuildAsync(SalesIntelligenceQuery query, CancellationToken cancellationToken);
}

public sealed class SalesIntelligencePageService : ISalesIntelligencePageService
{
    public const string ComparePrevious = "previous";
    public const string ComparePreviousYear = "prevyear";
    public const string CompareCustom = "custom";

    private readonly ISalesIntelligenceApiClient _api;
    private readonly IDashboardApiClient _dashboardApi;
    private readonly IMemoryCache _cache;

    public SalesIntelligencePageService(ISalesIntelligenceApiClient api, IDashboardApiClient dashboardApi, IMemoryCache cache)
    {
        _api = api;
        _dashboardApi = dashboardApi;
        _cache = cache;
    }

    public async Task<SalesIntelligencePageViewModel> BuildAsync(SalesIntelligenceQuery query, CancellationToken cancellationToken)
    {
        var coverage = await DashboardPageService.GetCoverageAsync(_dashboardApi, _cache, cancellationToken);
        var range = DashboardDateFilter.Resolve(query.Range, query.Start, query.End, coverage.IsSuccess ? coverage.Value : null);

        var compare = ResolveComparison(query, range, coverage.IsSuccess ? coverage.Value : null);

        if (!range.IsValid)
        {
            return SalesIntelligenceViewModelFactory.Build(new SalesIntelligenceData(range, coverage, compare));
        }

        var start = range.Start!.Value;
        var end = range.End!.Value;

        var categoriesTask = _api.GetTopCategoriesAsync(start, end, cancellationToken);
        var repeatTask = _api.GetRepeatCustomerRateAsync(start, end, cancellationToken);
        var customersTask = _api.GetTopCustomersAsync(start, end, cancellationToken);
        var trendTask = _api.GetCategoryTrendAsync(start, end, cancellationToken);
        var citiesTask = _dashboardApi.GetTopCitiesAsync(start, end, cancellationToken);       // S2
        var productsTask = _dashboardApi.GetTopProductsAsync(start, end, cancellationToken);   // S4

        Task<ApiResult<ZoeNurAnalytics.Entity.SalesIntelligence.PeriodComparisonDto>>? comparisonTask = null;
        if (compare.IsValid)
        {
            comparisonTask = _api.ComparePeriodsAsync(start, end, compare.Start!.Value, compare.End!.Value, cancellationToken);
        }

        var all = new List<Task> { categoriesTask, repeatTask, customersTask, trendTask, citiesTask, productsTask };
        if (comparisonTask is not null) all.Add(comparisonTask);
        await Task.WhenAll(all);

        return SalesIntelligenceViewModelFactory.Build(new SalesIntelligenceData(
            range, coverage, compare,
            await categoriesTask, await repeatTask, await customersTask, await trendTask,
            comparisonTask is null ? null : await comparisonTask,
            await citiesTask, await productsTask));
    }

    public static ResolvedComparison ResolveComparison(SalesIntelligenceQuery query, ResolvedDateRange range, DataCoverageDto? coverage)
    {
        var key = NormalizeCompareKey(query.Compare);
        if (!range.IsValid)
        {
            return new ResolvedComparison(key, null, null, "Ana dönem geçerli olduğunda karşılaştırma dönemi hesaplanır.", []);
        }

        if (key == CompareCustom)
        {
            return ResolveCustomComparison(query.CompareStart, query.CompareEnd);
        }

        if (key == ComparePreviousYear)
        {
            var cs = range.Start!.Value.AddYears(-1);
            var ce = range.End!.Value.AddYears(-1);
            return ValidateComparisonDates(key, cs, ce, coverage, "Önceki yılın aynı dönemi");
        }

        // previous (same length)
        var prev = DashboardDateFilter.PreviousPeriod(range, coverage);
        if (prev is { } p)
        {
            return new ResolvedComparison(key, p.Start, p.End, null, [$"Karşılaştırma dönemi: önceki eşit dönem ({DashboardDateFilter.Format(p.Start)} - {DashboardDateFilter.Format(p.End)})."]);
        }

        // fallback: previous year when previous period is outside coverage
        var fs = range.Start!.Value.AddYears(-1);
        var fe = range.End!.Value.AddYears(-1);
        return ValidateComparisonDates(key, fs, fe, coverage, "Önceki eşit dönem veri kapsamı dışında kaldığı için önceki yılın aynı dönemi");
    }

    private static ResolvedComparison ResolveCustomComparison(DateOnly? start, DateOnly? end)
    {
        if (start is null || end is null)
            return new ResolvedComparison(CompareCustom, start, end, "Karşılaştırma dönemi için başlangıç ve bitiş tarihi seçin.", []);
        if (start > end)
            return new ResolvedComparison(CompareCustom, start, end, "Karşılaştırma bitiş tarihi başlangıçtan önce olamaz.", []);
        if (end.Value.DayNumber - start.Value.DayNumber > DashboardDateFilter.MaxRangeDays)
            return new ResolvedComparison(CompareCustom, start, end, $"Karşılaştırma dönemi en fazla {DashboardDateFilter.MaxRangeDays:N0} gün olabilir.", []);
        return new ResolvedComparison(CompareCustom, start, end, null, []);
    }

    private static ResolvedComparison ValidateComparisonDates(string key, DateOnly start, DateOnly end, DataCoverageDto? coverage, string label)
    {
        if (end.DayNumber - start.DayNumber > DashboardDateFilter.MaxRangeDays)
            return new ResolvedComparison(key, null, null, "Karşılaştırma dönemi izin verilen gün sınırını aşıyor.", []);
        var notes = new List<string> { $"{label}: {DashboardDateFilter.Format(start)} - {DashboardDateFilter.Format(end)}." };
        if (coverage?.FirstOrderDate is { } first && coverage.LastOrderDate is { } last && (start < first || end > last))
            notes.Add("Karşılaştırma döneminin bir kısmı veri kapsamının dışında; fark oranı bu nedenle gösterilmeyebilir.");
        return new ResolvedComparison(key, start, end, null, notes);
    }

    public static string NormalizeCompareKey(string? compare)
    {
        if (string.Equals(compare, ComparePreviousYear, StringComparison.OrdinalIgnoreCase)) return ComparePreviousYear;
        if (string.Equals(compare, CompareCustom, StringComparison.OrdinalIgnoreCase)) return CompareCustom;
        return ComparePrevious; // default
    }
}

public sealed record ResolvedComparison(string Key, DateOnly? Start, DateOnly? End, string? Error, IReadOnlyList<string> Notes)
{
    public bool IsValid => Error is null && Start is not null && End is not null;
}
