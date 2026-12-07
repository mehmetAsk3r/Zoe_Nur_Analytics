using Microsoft.Extensions.Caching.Memory;
using ZoeNurAnalytics.Entity.Dashboard;
using ZoeNurAnalytics.WebUI.Models.Dashboard;
using ZoeNurAnalytics.WebUI.Services.Api;

namespace ZoeNurAnalytics.WebUI.Services.Dashboard;

/// <summary>Genel Bakış'ın URL sözleşmesi: <c>?range=…&amp;start=…&amp;end=…</c> (bkz. <see cref="DashboardDateFilter"/>).</summary>
public sealed record DashboardQuery(string? Range, DateOnly? Start, DateOnly? End);

public interface IDashboardPageService
{
    Task<DashboardPageViewModel> BuildAsync(DashboardQuery query, CancellationToken cancellationToken);
}

/// <summary>
/// Genel Bakış verisini toplar: WebUI → (Typed HttpClient) → API → Business → DataAccess → Dapper → SQL Server.
/// <list type="number">
/// <item>Veri kapsamı (hazır filtrelerin dayanağı) — veri seti statik olduğu için başarılı yanıt 10 dk önbellekte (tekrarlı çağrı yok).</item>
/// <item>Filtre çözülür; geçersizse hiçbir rapor çağrısı yapılmaz.</item>
/// <item>Rapor uçları PARALEL çağrılır, her biri ayrı durum taşır (biri çökse diğerleri görünür). Aynı uç aynı parametreyle
///       iki kez çağrılmaz; önceki dönem KPI'sı farklı tarihlerle yapılan ayrı bir sorgudur ve yalnız karşılaştırılabilirse yapılır.</item>
/// </list>
/// İptal (tarayıcı isteği kapattı) bütün çağrılara iletilir.
/// </summary>
public sealed class DashboardPageService : IDashboardPageService
{
    public const string CoverageCacheKey = "zn:data-coverage";
    public static readonly TimeSpan CoverageCacheDuration = TimeSpan.FromMinutes(10);

    private readonly IDashboardApiClient _api;
    private readonly IMemoryCache _cache;

    public DashboardPageService(IDashboardApiClient api, IMemoryCache cache)
    {
        _api = api;
        _cache = cache;
    }

    public async Task<DashboardPageViewModel> BuildAsync(DashboardQuery query, CancellationToken cancellationToken)
    {
        var coverage = await GetCoverageAsync(cancellationToken);
        var range = DashboardDateFilter.Resolve(query.Range, query.Start, query.End, coverage.IsSuccess ? coverage.Value : null);

        if (!range.IsValid)
        {
            return DashboardViewModelFactory.Build(new DashboardData(range, coverage));
        }

        var start = range.Start!.Value;
        var end = range.End!.Value;
        var previous = DashboardDateFilter.PreviousPeriod(range, coverage.IsSuccess ? coverage.Value : null);

        var kpis = _api.GetKpisAsync(start, end, cancellationToken);
        Task<ApiResult<DashboardKpiDto>>? previousKpis = previous is { } p
            ? _api.GetKpisAsync(p.Start, p.End, cancellationToken)
            : null;
        var repeat = _api.GetRepeatCustomerRateAsync(start, end, cancellationToken);
        var trend = _api.GetSalesTrendAsync(start, end, cancellationToken);
        var categories = _api.GetTopCategoriesAsync(start, end, cancellationToken);
        var cities = _api.GetTopCitiesAsync(start, end, cancellationToken);
        var status = _api.GetOrderStatusDistributionAsync(start, end, cancellationToken);
        var products = _api.GetTopProductsAsync(start, end, cancellationToken);
        var productsByUnits = _api.GetTopProductsByUnitsAsync(start, end, cancellationToken);

        var all = new List<Task> { kpis, repeat, trend, categories, cities, status, products, productsByUnits };
        if (previousKpis is not null)
        {
            all.Add(previousKpis);
        }
        await Task.WhenAll(all);

        return DashboardViewModelFactory.Build(new DashboardData(
            range, coverage, previous,
            await kpis, previousKpis is null ? null : await previousKpis, await repeat, await trend,
            await categories, await cities, await status, await products, await productsByUnits));
    }

    private Task<ApiResult<DataCoverageDto>> GetCoverageAsync(CancellationToken cancellationToken) =>
        GetCoverageAsync(_api, _cache, cancellationToken);

    /// <summary>
    /// Veri kapsamı — önbellekli. Genel Bakış ve Sipariş Yönetimi (F8) AYNI önbellek anahtarını kullanır: hazır aralıklar iki
    /// sayfada aynı son güne göre hesaplanır (D84) ve sayfa geçişinde kapsam tekrar istenmez.
    /// </summary>
    public static async Task<ApiResult<DataCoverageDto>> GetCoverageAsync(IDashboardApiClient api, IMemoryCache cache, CancellationToken cancellationToken)
    {
        if (cache.TryGetValue(CoverageCacheKey, out DataCoverageDto? cached) && cached is not null)
        {
            return ApiResult<DataCoverageDto>.Ok(cached);
        }

        var result = await api.GetDataCoverageAsync(cancellationToken);
        if (result.IsSuccess)
        {
            // Yalnız başarı önbelleğe girer: API kapalıyken alınan hata bir sonraki istekte yeniden denenir.
            cache.Set(CoverageCacheKey, result.Value!, CoverageCacheDuration);
        }
        return result;
    }
}
