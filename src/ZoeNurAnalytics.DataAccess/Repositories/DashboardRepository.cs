using Dapper;
using ZoeNurAnalytics.Entity.Dashboard;
using ZoeNurAnalytics.Entity.Orders;

namespace ZoeNurAnalytics.DataAccess.Repositories;

public sealed class DashboardRepository : IDashboardRepository
{
    private const string GetKpisProcedure = "dbo.usp_GetDashboardKpis";
    private const string DataCoverageProcedure = "dbo.usp_GetDataCoverage";
    private const string MonthlySalesProcedure = "dbo.usp_GetMonthlySalesTrend";
    private const string TopCitiesProcedure = "dbo.usp_GetTopCities";
    private const string StatusDistributionProcedure = "dbo.usp_GetOrderStatusDistribution";
    private const string TopProductsProcedure = "dbo.usp_GetTopProducts";
    private const string TopProductsByUnitsProcedure = "dbo.usp_GetTopProductsByUnits";

    private readonly StoredProcedureRunner _runner;

    public DashboardRepository(StoredProcedureRunner runner) => _runner = runner;

    public async Task<DashboardKpiDto> GetKpisAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken)
    {
        var row = await _runner.QuerySingleAsync<KpiRow>(
            GetKpisProcedure, StoredProcedureRunner.DateRange(startDate, endDate), cancellationToken);

        // Boş aralıkta SQL toplamları NULL döner: sayı ve ciro için anlamı 0'dır; ortalama ise tanımsız kalır.
        return new DashboardKpiDto(
            row.TotalOrders ?? 0,
            row.Revenue ?? 0m,
            row.CustomerCount ?? 0,
            row.RevenueOrders ?? 0,
            row.AverageBasket);
    }

    public async Task<DataCoverageDto> GetDataCoverageAsync(CancellationToken cancellationToken)
    {
        var row = await _runner.QuerySingleAsync<CoverageRow>(DataCoverageProcedure, new DynamicParameters(), cancellationToken);

        // SQL date → DateTime (gece yarısı) → DateOnly. Boş tabloda MIN/MAX NULL: tarih yok, sayı 0.
        return new DataCoverageDto(
            row.FirstOrderDate is { } first ? DateOnly.FromDateTime(first) : null,
            row.LastOrderDate is { } last ? DateOnly.FromDateTime(last) : null,
            row.TotalOrders ?? 0);
    }

    public async Task<IReadOnlyList<MonthlySalesDto>> GetMonthlySalesAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken)
    {
        var rows = await _runner.QueryAsync<MonthRow>(
            MonthlySalesProcedure, StoredProcedureRunner.DateRange(startDate, endDate), cancellationToken);

        // Grup içi toplamlar boş olamaz (grup en az bir siparişten oluşur); NULL gelirse veri hatasıdır.
        return rows.Select(r => new MonthlySalesDto(
                RowValue.Required(r.Year, nameof(r.Year)),
                RowValue.Required(r.Month, nameof(r.Month)),
                RowValue.Required(r.OrderCount, nameof(r.OrderCount)),
                RowValue.Required(r.Revenue, nameof(r.Revenue)),
                RowValue.Required(r.RevenueOrders, nameof(r.RevenueOrders))))
            .ToList();
    }

    public async Task<IReadOnlyList<TopCityDto>> GetTopCitiesAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken)
    {
        var rows = await _runner.QueryAsync<CityRow>(
            TopCitiesProcedure, StoredProcedureRunner.DateRange(startDate, endDate), cancellationToken);

        return rows.Select(r => new TopCityDto(
                r.CityId,
                r.CityName,
                RowValue.Required(r.Revenue, nameof(r.Revenue)),
                RowValue.Required(r.OrderCount, nameof(r.OrderCount)),
                RowValue.Required(r.RevenueSharePct, nameof(r.RevenueSharePct))))
            .ToList();
    }

    public async Task<IReadOnlyList<OrderStatusShareDto>> GetOrderStatusDistributionAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken)
    {
        var rows = await _runner.QueryAsync<StatusRow>(
            StatusDistributionProcedure, StoredProcedureRunner.DateRange(startDate, endDate), cancellationToken);

        // Adet ISNULL ile 0'a çevrilir (gerçek sıfır); pay, aralıkta hiç sipariş yoksa NULL (tanımsız) kalır.
        return rows.Select(r => new OrderStatusShareDto(
                RowValue.ToEnum<OrderStatus>(r.Status, nameof(r.Status)),
                RowValue.Required(r.OrderCount, nameof(r.OrderCount)),
                r.SharePct))
            .ToList();
    }

    public async Task<IReadOnlyList<TopProductDto>> GetTopProductsAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken)
    {
        var rows = await _runner.QueryAsync<ProductRow>(
            TopProductsProcedure, StoredProcedureRunner.DateRange(startDate, endDate), cancellationToken);

        return rows.Select(ToTopProduct).ToList();
    }

    public async Task<IReadOnlyList<TopProductByUnitsDto>> GetTopProductsByUnitsAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken)
    {
        var rows = await _runner.QueryAsync<ProductRow>(
            TopProductsByUnitsProcedure, StoredProcedureRunner.DateRange(startDate, endDate), cancellationToken);

        return rows.Select(ToTopProductByUnits).ToList();
    }

    private static TopProductDto ToTopProduct(ProductRow r) => new(
                r.ProductId,
                r.Sku,
                r.ProductName,
                r.CategoryName,
                RowValue.Required(r.UnitsSold, nameof(r.UnitsSold)),
                RowValue.Required(r.Revenue, nameof(r.Revenue)),
                RowValue.Required(r.RevenueSharePct, nameof(r.RevenueSharePct)));

    private static TopProductByUnitsDto ToTopProductByUnits(ProductRow r) => new(
        r.ProductId,
        r.Sku,
        r.ProductName,
        r.CategoryName,
        RowValue.Required(r.UnitsSold, nameof(r.UnitsSold)),
        RowValue.Required(r.Revenue, nameof(r.Revenue)),
        RowValue.Required(r.RevenueSharePct, nameof(r.RevenueSharePct)));

    // Satır sınıfları: SQL'in bildirdiği tipler ve null olabilirlik (sys.dm_exec_describe_first_result_set).

    private sealed class KpiRow
    {
        public int? TotalOrders { get; set; }
        public decimal? Revenue { get; set; }
        public int? CustomerCount { get; set; }
        public int? RevenueOrders { get; set; }
        public decimal? AverageBasket { get; set; }
    }

    private sealed class CoverageRow
    {
        public DateTime? FirstOrderDate { get; set; }
        public DateTime? LastOrderDate { get; set; }
        public int? TotalOrders { get; set; }
    }

    private sealed class MonthRow
    {
        public int? Year { get; set; }
        public int? Month { get; set; }
        public int? OrderCount { get; set; }
        public decimal? Revenue { get; set; }
        public int? RevenueOrders { get; set; }
    }

    private sealed class CityRow
    {
        public byte CityId { get; set; }
        public string CityName { get; set; } = "";
        public decimal? Revenue { get; set; }
        public int? OrderCount { get; set; }
        public decimal? RevenueSharePct { get; set; }
    }

    private sealed class StatusRow
    {
        public byte Status { get; set; }
        public int? OrderCount { get; set; }
        public decimal? SharePct { get; set; }
    }

    private sealed class ProductRow
    {
        public int ProductId { get; set; }
        public string Sku { get; set; } = "";
        public string ProductName { get; set; } = "";
        public string CategoryName { get; set; } = "";
        public int? UnitsSold { get; set; }
        public decimal? Revenue { get; set; }
        public decimal? RevenueSharePct { get; set; }
    }
}
