using ZoeNurAnalytics.Entity.Dashboard;
using ZoeNurAnalytics.Entity.Orders;
using ZoeNurAnalytics.Entity.SalesIntelligence;
using ZoeNurAnalytics.WebUI.Services.Api;

namespace ZoeNurAnalytics.Tests.WebUI;

/// <summary>
/// Genel Bakış testleri için API istemcisi çifti (veritabanı ve API gerekmez). Her uç ayrı ayarlanır;
/// çağrılar (yol + aralık) kaydedilir. Varsayılan veri: kapsam 01.12.2023–30.11.2026, küçük ve elle doğrulanabilir sayılar.
/// </summary>
internal sealed class FakeDashboardApiClient : IDashboardApiClient
{
    private readonly object _gate = new();
    public List<(string Endpoint, DateOnly? Start, DateOnly? End)> Calls { get; } = [];

    public ApiResult<DataCoverageDto> Coverage { get; set; } =
        ApiResult<DataCoverageDto>.Ok(new(new DateOnly(2023, 12, 1), new DateOnly(2026, 11, 30), 2_000_000));

    public Func<DateOnly, DateOnly, ApiResult<DashboardKpiDto>> Kpis { get; set; } =
        (_, _) => ApiResult<DashboardKpiDto>.Ok(new(1_000, 250_000.50m, 800, 900, 277.78m));

    public ApiResult<RepeatCustomerRateDto> RepeatRate { get; set; } = ApiResult<RepeatCustomerRateDto>.Ok(new(800, 200, 25.00m));

    public Func<DateOnly, DateOnly, ApiResult<MonthlySalesTrendDto>> Trend { get; set; } = DefaultTrend;

    public ApiResult<IReadOnlyList<TopCategoryDto>> Categories { get; set; } =
        ApiResult<IReadOnlyList<TopCategoryDto>>.Ok([new(1, "Elektronik", 150_000m, 300, 200), new(2, "Kitap", 100_000.50m, 500, 400)]);

    public ApiResult<IReadOnlyList<TopCityDto>> Cities { get; set; } =
        ApiResult<IReadOnlyList<TopCityDto>>.Ok([new(34, "İstanbul", 200_000m, 700, 80.00m), new(6, "Ankara", 50_000.50m, 200, 20.00m)]);

    public ApiResult<IReadOnlyList<OrderStatusShareDto>> Status { get; set; } =
        ApiResult<IReadOnlyList<OrderStatusShareDto>>.Ok(
        [
            new(OrderStatus.Preparing, 50, 5.00m), new(OrderStatus.Shipped, 100, 10.00m), new(OrderStatus.Delivered, 750, 75.00m),
            new(OrderStatus.Cancelled, 60, 6.00m), new(OrderStatus.Returned, 40, 4.00m),
        ]);

    public ApiResult<IReadOnlyList<TopProductDto>> Products { get; set; } =
        ApiResult<IReadOnlyList<TopProductDto>>.Ok([new(7, "ZN-ELK-0007", "Kulaklık", "Elektronik", 120, 60_000m, 24.00m)]);

    public ApiResult<IReadOnlyList<TopProductByUnitsDto>> ProductsByUnits { get; set; } =
        ApiResult<IReadOnlyList<TopProductByUnitsDto>>.Ok([new(8, "ZN-ELK-0008", "USB Kablo", "Elektronik", 500, 25_000m, 10.00m)]);

    /// <summary>Bütün uçlar aynı hatayla döner (API kapalı / zaman aşımı senaryoları).</summary>
    public static FakeDashboardApiClient AllFailing(ApiResultStatus status, string message, bool coverageToo = false)
    {
        var client = new FakeDashboardApiClient
        {
            Kpis = (_, _) => ApiResult<DashboardKpiDto>.Fail(status, message),
            RepeatRate = ApiResult<RepeatCustomerRateDto>.Fail(status, message),
            Trend = (_, _) => ApiResult<MonthlySalesTrendDto>.Fail(status, message),
            Categories = ApiResult<IReadOnlyList<TopCategoryDto>>.Fail(status, message),
            Cities = ApiResult<IReadOnlyList<TopCityDto>>.Fail(status, message),
            Status = ApiResult<IReadOnlyList<OrderStatusShareDto>>.Fail(status, message),
            Products = ApiResult<IReadOnlyList<TopProductDto>>.Fail(status, message),
            ProductsByUnits = ApiResult<IReadOnlyList<TopProductByUnitsDto>>.Fail(status, message),
        };
        if (coverageToo)
        {
            client.Coverage = ApiResult<DataCoverageDto>.Fail(status, message);
        }
        return client;
    }

    public static ApiResult<MonthlySalesTrendDto> DefaultTrend(DateOnly start, DateOnly end)
    {
        var windowStart = new DateOnly(end.Year, end.Month, 1).AddMonths(-11);
        var months = Enumerable.Range(0, 12).Select(i =>
        {
            var m = windowStart.AddMonths(i);
            var monthEnd = m.AddMonths(1).AddDays(-1);
            return new MonthlySalesPointDto(m.Year, m.Month, 100 + i, 10_000m + i, 90 + i,
                IsPartialMonth: monthEnd > end, IsInSelectedRange: monthEnd >= start && m <= end);
        }).ToList();
        return ApiResult<MonthlySalesTrendDto>.Ok(new(windowStart, end, start, end, months));
    }

    private void Record(string endpoint, DateOnly? start = null, DateOnly? end = null)
    {
        lock (_gate) { Calls.Add((endpoint, start, end)); }
    }

    public Task<ApiResult<DataCoverageDto>> GetDataCoverageAsync(CancellationToken cancellationToken)
    { Record("coverage"); return Task.FromResult(Coverage); }

    public Task<ApiResult<DashboardKpiDto>> GetKpisAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken)
    { Record("kpis", startDate, endDate); return Task.FromResult(Kpis(startDate, endDate)); }

    public Task<ApiResult<MonthlySalesTrendDto>> GetSalesTrendAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken)
    { Record("trend", startDate, endDate); return Task.FromResult(Trend(startDate, endDate)); }

    public Task<ApiResult<IReadOnlyList<TopCategoryDto>>> GetTopCategoriesAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken)
    { Record("categories", startDate, endDate); return Task.FromResult(Categories); }

    public Task<ApiResult<IReadOnlyList<TopCityDto>>> GetTopCitiesAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken)
    { Record("cities", startDate, endDate); return Task.FromResult(Cities); }

    public Task<ApiResult<IReadOnlyList<OrderStatusShareDto>>> GetOrderStatusDistributionAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken)
    { Record("status", startDate, endDate); return Task.FromResult(Status); }

    public Task<ApiResult<IReadOnlyList<TopProductDto>>> GetTopProductsAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken)
    { Record("products", startDate, endDate); return Task.FromResult(Products); }

    public Task<ApiResult<IReadOnlyList<TopProductByUnitsDto>>> GetTopProductsByUnitsAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken)
    { Record("products-by-units", startDate, endDate); return Task.FromResult(ProductsByUnits); }

    public Task<ApiResult<RepeatCustomerRateDto>> GetRepeatCustomerRateAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken)
    { Record("repeat", startDate, endDate); return Task.FromResult(RepeatRate); }
}
