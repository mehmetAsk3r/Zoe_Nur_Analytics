using Microsoft.Extensions.DependencyInjection;

namespace ZoeNurAnalytics.Business.Extensions;

public static class ServiceRegistrations
{
    /// <summary>
    /// İş katmanının servislerini kaydeder.
    /// Servisler F5'te (DataAccess + Business fazı) buraya eklenecek.
    /// </summary>
    public static IServiceCollection AddBusinessServices(this IServiceCollection services)
    {
        return services;
    }
}
