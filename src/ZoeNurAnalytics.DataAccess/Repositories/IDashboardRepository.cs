using ZoeNurAnalytics.Entity.Dashboard;

namespace ZoeNurAnalytics.DataAccess.Repositories;

public interface IDashboardRepository
{
    /// <summary><c>dbo.usp_GetDashboardKpis</c>. Tarihler dahil (EndDate gününün tamamı).</summary>
    Task<DashboardKpiDto> GetKpisAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken);
}
