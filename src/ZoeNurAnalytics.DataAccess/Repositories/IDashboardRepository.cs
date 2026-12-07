using ZoeNurAnalytics.Entity.Dashboard;

namespace ZoeNurAnalytics.DataAccess.Repositories;

public interface IDashboardRepository
{
    /// <summary><c>dbo.usp_GetDashboardKpis</c>. Tarihler dahil (EndDate gününün tamamı).</summary>
    Task<DashboardKpiDto> GetKpisAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken);

    /// <summary><c>dbo.usp_GetDataCoverage</c>: ilk/son sipariş günü ve sipariş sayısı.</summary>
    Task<DataCoverageDto> GetDataCoverageAsync(CancellationToken cancellationToken);

    /// <summary><c>dbo.usp_GetMonthlySalesTrend</c>: verilen aralıktaki aylar (yalnız satışı olan aylar), yıl/ay sıralı.</summary>
    Task<IReadOnlyList<MonthlySalesDto>> GetMonthlySalesAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken);

    /// <summary><c>dbo.usp_GetTopCities</c>: ciroya göre en fazla 10 teslimat ili.</summary>
    Task<IReadOnlyList<TopCityDto>> GetTopCitiesAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken);

    /// <summary><c>dbo.usp_GetOrderStatusDistribution</c>: beş durumun adedi ve payı (her zaman 5 satır).</summary>
    Task<IReadOnlyList<OrderStatusShareDto>> GetOrderStatusDistributionAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken);

    /// <summary><c>dbo.usp_GetTopProducts</c>: ciroya göre en fazla 10 ürün.</summary>
    Task<IReadOnlyList<TopProductDto>> GetTopProductsAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken);

    /// <summary><c>dbo.usp_GetTopProductsByUnits</c>: satış adedine göre en fazla 10 ürün; ciro metrikleri R1 ile aynıdır.</summary>
    Task<IReadOnlyList<TopProductByUnitsDto>> GetTopProductsByUnitsAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken);
}
