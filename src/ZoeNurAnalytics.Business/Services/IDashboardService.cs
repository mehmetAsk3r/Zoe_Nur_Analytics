using ZoeNurAnalytics.Business.Validation;
using ZoeNurAnalytics.Entity.Common;
using ZoeNurAnalytics.Entity.Dashboard;

namespace ZoeNurAnalytics.Business.Services;

public interface IDashboardService
{
    /// <exception cref="RequestValidationException">Tarih aralığı geçersiz.</exception>
    Task<DashboardKpiDto> GetKpisAsync(DateRangeRequest request, CancellationToken cancellationToken);
}
