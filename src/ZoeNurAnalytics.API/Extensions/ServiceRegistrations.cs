using ZoeNurAnalytics.Business.Extensions;
using ZoeNurAnalytics.DataAccess.Extensions;

namespace ZoeNurAnalytics.API.Extensions;

public static class ServiceRegistrations
{
    /// <summary>
    /// API'nin bütün kayıtları tek yerde: Program.cs yalnız bu metodu çağırır.
    /// </summary>
    public static IServiceCollection AddApiServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddControllers();
        services.AddProblemDetails();
        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen();

        services.AddSingleton(TimeProvider.System);

        services.AddDataAccessServices(configuration);
        services.AddBusinessServices();

        return services;
    }
}
