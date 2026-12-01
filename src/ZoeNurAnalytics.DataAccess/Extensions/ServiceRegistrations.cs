using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ZoeNurAnalytics.DataAccess.Connection;

namespace ZoeNurAnalytics.DataAccess.Extensions;

public static class ServiceRegistrations
{
    public const string ConnectionStringName = "ZoeNurAnalyticsDb";

    /// <summary>
    /// Veri erişim katmanının servislerini kaydeder.
    /// Bağlantı cümlesi yoksa uygulama açılışta durur (fail-fast); bağlantı burada AÇILMAZ.
    /// </summary>
    public static IServiceCollection AddDataAccessServices(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(ConnectionStringName);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"'ConnectionStrings:{ConnectionStringName}' tanımlı değil. Geliştirmede 'dotnet user-secrets' ile ekleyin.");
        }

        services.AddSingleton<ISqlConnectionFactory>(new SqlConnectionFactory(connectionString));

        return services;
    }
}
