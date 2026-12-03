using ZoeNurAnalytics.Entity.Dashboard;

namespace ZoeNurAnalytics.DataAccess.Repositories;

public sealed class DashboardRepository : IDashboardRepository
{
    private const string GetKpisProcedure = "dbo.usp_GetDashboardKpis";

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

    /// <summary>SQL'in bildirdiği tipler ve null olabilirlik (sys.dm_exec_describe_first_result_set).</summary>
    private sealed class KpiRow
    {
        public int? TotalOrders { get; set; }
        public decimal? Revenue { get; set; }
        public int? CustomerCount { get; set; }
        public int? RevenueOrders { get; set; }
        public decimal? AverageBasket { get; set; }
    }
}
