using ZoeNurAnalytics.Business.Validation;
using ZoeNurAnalytics.Entity.Common;
using ZoeNurAnalytics.Entity.Dashboard;

namespace ZoeNurAnalytics.Business.Services;

public interface IDashboardService
{
    /// <exception cref="RequestValidationException">Tarih aralığı geçersiz.</exception>
    Task<DashboardKpiDto> GetKpisAsync(DateRangeRequest request, CancellationToken cancellationToken);

    /// <summary>Veri setinin ilk/son günü (hazır filtrelerin dayanağı, D81).</summary>
    Task<DataCoverageDto> GetDataCoverageAsync(CancellationToken cancellationToken);

    /// <summary>Bitiş tarihinin ayı dahil son 12 ayın satışları (<see cref="SalesTrendWindow"/>).</summary>
    /// <exception cref="RequestValidationException">Tarih aralığı geçersiz.</exception>
    Task<MonthlySalesTrendDto> GetSalesTrendAsync(DateRangeRequest request, CancellationToken cancellationToken);

    /// <exception cref="RequestValidationException">Tarih aralığı geçersiz.</exception>
    Task<IReadOnlyList<TopCityDto>> GetTopCitiesAsync(DateRangeRequest request, CancellationToken cancellationToken);

    /// <exception cref="RequestValidationException">Tarih aralığı geçersiz.</exception>
    Task<IReadOnlyList<OrderStatusShareDto>> GetOrderStatusDistributionAsync(DateRangeRequest request, CancellationToken cancellationToken);

    /// <exception cref="RequestValidationException">Tarih aralığı geçersiz.</exception>
    Task<IReadOnlyList<TopProductDto>> GetTopProductsAsync(DateRangeRequest request, CancellationToken cancellationToken);

    /// <summary>Case D11: satış adedine göre ilk 10 ürün; ciro metrikleri R1 tanımıyla.</summary>
    /// <exception cref="RequestValidationException">Tarih aralığı geçersiz.</exception>
    Task<IReadOnlyList<TopProductByUnitsDto>> GetTopProductsByUnitsAsync(DateRangeRequest request, CancellationToken cancellationToken);
}
