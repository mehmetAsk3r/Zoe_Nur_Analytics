using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ZoeNurAnalytics.DataAccess.Connection;
using ZoeNurAnalytics.DataAccess.Options;
using ZoeNurAnalytics.DataAccess.Repositories;

namespace ZoeNurAnalytics.DataAccess.Extensions;

public static class ServiceRegistrations
{
    public const string ConnectionStringName = "ZoeNurAnalyticsDb";

    /// <summary>
    /// Veri erişim katmanının servislerini kaydeder.
    /// Bağlantı cümlesi yoksa uygulama açılışta durur (fail-fast); bağlantı burada AÇILMAZ.
    /// Yaşam döngüleri (D56): bağlantı fabrikası ve çalıştırıcı Singleton (durumsuz, yalnız ayar tutar);
    /// repository'ler Scoped (istek başına; açık bağlantı tutmazlar).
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

        services.AddOptions<DataAccessOptions>()
            .Bind(configuration.GetSection(DataAccessOptions.SectionName))
            .Validate(o => o.CommandTimeoutSeconds is >= 1 and <= 300, "DataAccess:CommandTimeoutSeconds 1–300 arasında olmalı.")
            .ValidateOnStart();

        services.AddSingleton<StoredProcedureRunner>();

        services.AddScoped<IDashboardRepository, DashboardRepository>();
        services.AddScoped<IOrderRepository, OrderRepository>();
        services.AddScoped<ISalesIntelligenceRepository, SalesIntelligenceRepository>();

        return services;
    }
}
