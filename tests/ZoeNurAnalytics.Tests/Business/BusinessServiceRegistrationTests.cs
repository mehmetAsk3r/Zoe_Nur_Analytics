using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;
using ZoeNurAnalytics.Business.Extensions;
using ZoeNurAnalytics.Business.Services;
using ZoeNurAnalytics.DataAccess.Options;
using ZoeNurAnalytics.DataAccess.Repositories;
using DataAccessRegistrations = ZoeNurAnalytics.DataAccess.Extensions.ServiceRegistrations;

namespace ZoeNurAnalytics.Tests.Business;

/// <summary>Repository ve servis kayıtları. Bağlantı AÇILMAZ (sahte bağlantı cümlesi, şifresiz).</summary>
public class BusinessServiceRegistrationTests
{
    private const string FakeConnectionString = "Server=(local);Database=TestDb;Integrated Security=True;TrustServerCertificate=True";

    private static IServiceCollection BuildServices(string? timeout = null)
    {
        var settings = new Dictionary<string, string?>
        {
            [$"ConnectionStrings:{DataAccessRegistrations.ConnectionStringName}"] = FakeConnectionString,
        };
        if (timeout is not null)
        {
            settings["DataAccess:CommandTimeoutSeconds"] = timeout;
        }

        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var services = new ServiceCollection().AddLogging();
        DataAccessRegistrations.AddDataAccessServices(services, configuration);
        services.AddBusinessServices();
        return services;
    }

    public static TheoryData<Type, ServiceLifetime> ExpectedLifetimes => new()
    {
        { typeof(StoredProcedureRunner), ServiceLifetime.Singleton },
        { typeof(IDashboardRepository), ServiceLifetime.Scoped },
        { typeof(IOrderRepository), ServiceLifetime.Scoped },
        { typeof(ISalesIntelligenceRepository), ServiceLifetime.Scoped },
        { typeof(IDashboardService), ServiceLifetime.Scoped },
        { typeof(IOrderService), ServiceLifetime.Scoped },
        { typeof(ISalesIntelligenceService), ServiceLifetime.Scoped },
    };

    [Theory]
    [MemberData(nameof(ExpectedLifetimes))]
    public void Registrations_UseExpectedLifetime(Type serviceType, ServiceLifetime lifetime)
    {
        var descriptor = Assert.Single(BuildServices(), d => d.ServiceType == serviceType);

        Assert.Equal(lifetime, descriptor.Lifetime);
    }

    [Fact]
    public void AllServices_Resolve_WithScopeAndBuildValidation()
    {
        using var provider = BuildServices().BuildServiceProvider(
            new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
        using var scope = provider.CreateScope();

        Assert.IsType<DashboardService>(scope.ServiceProvider.GetRequiredService<IDashboardService>());
        Assert.IsType<OrderService>(scope.ServiceProvider.GetRequiredService<IOrderService>());
        Assert.IsType<SalesIntelligenceService>(scope.ServiceProvider.GetRequiredService<ISalesIntelligenceService>());
    }

    [Fact]
    public void CommandTimeout_DefaultsTo30Seconds_WhenNotConfigured()
    {
        using var provider = BuildServices().BuildServiceProvider();

        Assert.Equal(30, provider.GetRequiredService<IOptions<DataAccessOptions>>().Value.CommandTimeoutSeconds);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("301")]
    public void CommandTimeout_FailsValidation_WhenOutOfRange(string timeout)
    {
        using var provider = BuildServices(timeout).BuildServiceProvider();

        Assert.Throws<OptionsValidationException>(
            () => provider.GetRequiredService<IOptions<DataAccessOptions>>().Value);
    }
}
