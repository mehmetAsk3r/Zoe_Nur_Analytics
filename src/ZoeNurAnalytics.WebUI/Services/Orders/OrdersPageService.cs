using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using ZoeNurAnalytics.Entity.Orders;
using ZoeNurAnalytics.WebUI.Models.Dashboard;
using ZoeNurAnalytics.WebUI.Models.Orders;
using ZoeNurAnalytics.WebUI.Services.Api;
using ZoeNurAnalytics.WebUI.Services.Dashboard;

namespace ZoeNurAnalytics.WebUI.Services.Orders;

public interface IOrdersPageService
{
    Task<OrdersPageViewModel> BuildAsync(OrdersQuery query, string? exportAlert, CancellationToken cancellationToken);

    Task<OrderDetailResultModel> GetDetailAsync(int orderId, CancellationToken cancellationToken);

    /// <summary>CSV'yi açar. Başarısızlıkta kullanıcıya gösterilecek mesaj döner (indirme yerine sayfaya geri dönülür).</summary>
    Task<ApiResult<OrdersCsvDownload>> OpenExportAsync(OrdersQuery query, CancellationToken cancellationToken);
}

/// <summary>
/// Sipariş Yönetimi verisi: WebUI → (Typed HttpClient) → API → Business → DataAccess → Dapper → SQL Server.
/// <list type="number">
/// <item>Veri kapsamı (Genel Bakış ile aynı önbellek) → tarih filtresi çözülür (D81/D84).</item>
/// <item>URL sözdizimi bozuksa ya da tarih geçersizse API ÇAĞRILMAZ; hata açıklanır.</item>
/// <item>Tek API çağrısı: <c>/api/orders/explore</c> (sayfa + toplamlar; API içinde paralel). Aynı istek iki kez yapılmaz.</item>
/// </list>
/// İptal (tarayıcı isteği kapattı) API'ye ve oradan SQL'e iletilir.
/// </summary>
public sealed class OrdersPageService : IOrdersPageService
{
    private readonly IOrdersApiClient _orders;
    private readonly IDashboardApiClient _dashboard;
    private readonly IMemoryCache _cache;
    private readonly ApiOptions _options;

    public OrdersPageService(IOrdersApiClient orders, IDashboardApiClient dashboard, IMemoryCache cache, IOptions<ApiOptions> options)
    {
        _orders = orders;
        _dashboard = dashboard;
        _cache = cache;
        _options = options.Value;
    }

    /// <summary>Çekmecenin istemci zaman aşımı: API istemcisinin süresi + 5 sn pay (sunucu kendi zaman aşımını önce bildirsin).</summary>
    public int DrawerTimeoutMs => (_options.TimeoutSeconds + 5) * 1000;

    public async Task<OrdersPageViewModel> BuildAsync(OrdersQuery query, string? exportAlert, CancellationToken cancellationToken)
    {
        var coverage = await DashboardPageService.GetCoverageAsync(_dashboard, _cache, cancellationToken);
        var range = DashboardDateFilter.Resolve(query.Range, query.Start, query.End, coverage.IsSuccess ? coverage.Value : null);

        ApiResult<OrderExplorePage>? explore = null;
        if (range.IsValid && query.Errors.Count == 0)
        {
            explore = await _orders.ExploreAsync(query.ToApiQuery(range.Start!.Value, range.End!.Value, includePaging: true), cancellationToken);
        }

        return OrdersViewModelFactory.Build(new OrdersData(query, range, coverage, explore, exportAlert, DrawerTimeoutMs));
    }

    public async Task<OrderDetailResultModel> GetDetailAsync(int orderId, CancellationToken cancellationToken)
    {
        if (orderId < 1)
        {
            return OrdersViewModelFactory.BuildDetail(ApiResult<OrderDetailDto>.Fail(ApiResultStatus.NotFound, "Sipariş bulunamadı."));
        }
        return OrdersViewModelFactory.BuildDetail(await _orders.GetDetailAsync(orderId, cancellationToken));
    }

    public async Task<ApiResult<OrdersCsvDownload>> OpenExportAsync(OrdersQuery query, CancellationToken cancellationToken)
    {
        if (query.Errors.Count > 0)
        {
            return ApiResult<OrdersCsvDownload>.Fail(ApiResultStatus.BadRequest, query.Errors[0]);
        }
        var coverage = await DashboardPageService.GetCoverageAsync(_dashboard, _cache, cancellationToken);
        var range = DashboardDateFilter.Resolve(query.Range, query.Start, query.End, coverage.IsSuccess ? coverage.Value : null);
        if (!range.IsValid)
        {
            return ApiResult<OrdersCsvDownload>.Fail(
                coverage.IsSuccess ? ApiResultStatus.BadRequest : ApiResultStatus.Unavailable,
                range.Error ?? "Geçerli bir tarih aralığı seçin.");
        }
        return await _orders.OpenExportAsync(query.ToApiQuery(range.Start!.Value, range.End!.Value, includePaging: false), cancellationToken);
    }
}
