using Microsoft.Extensions.DependencyInjection;
using ZoeNurAnalytics.Business.Services;

namespace ZoeNurAnalytics.Business.Extensions;

public static class ServiceRegistrations
{
    /// <summary>
    /// İş katmanının servislerini kaydeder. Servisler Scoped'dur (D56): Scoped repository'lere bağlıdırlar
    /// ve durum tutmazlar. Repository kayıtları DataAccess'tedir (<c>AddDataAccessServices</c>).
    /// </summary>
    public static IServiceCollection AddBusinessServices(this IServiceCollection services)
    {
        services.AddScoped<IDashboardService, DashboardService>();
        services.AddScoped<IOrderService, OrderService>();
        services.AddScoped<ISalesIntelligenceService, SalesIntelligenceService>();

        return services;
    }
}
