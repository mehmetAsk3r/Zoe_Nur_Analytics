using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System.Data;
using Xunit;
using ZoeNurAnalytics.DataAccess.Connection;
using ZoeNurAnalytics.DataAccess.Extensions;

namespace ZoeNurAnalytics.Tests.DataAccess;

public class DataAccessServiceRegistrationTests
{
    // Sahte bağlantı cümlesi: hiçbir testte bağlantı AÇILMAZ, şifre yoktur.
    private const string FakeConnectionString = "Server=(local);Database=TestDb;Integrated Security=True;TrustServerCertificate=True";

    private static IConfiguration BuildConfiguration(string? connectionString) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [$"ConnectionStrings:{ServiceRegistrations.ConnectionStringName}"] = connectionString
            })
            .Build();

    [Fact]
    public void AddDataAccessServices_RegistersConnectionFactory_AsSingleton()
    {
        var services = new ServiceCollection();

        services.AddDataAccessServices(BuildConfiguration(FakeConnectionString));

        var descriptor = Assert.Single(services, d => d.ServiceType == typeof(ISqlConnectionFactory));
        Assert.Equal(ServiceLifetime.Singleton, descriptor.Lifetime);
    }

    [Fact]
    public void CreateConnection_ReturnsNewClosedSqlConnection_OnEveryCall()
    {
        using var provider = new ServiceCollection()
            .AddDataAccessServices(BuildConfiguration(FakeConnectionString))
            .BuildServiceProvider();
        var factory = provider.GetRequiredService<ISqlConnectionFactory>();

        using var first = factory.CreateConnection();
        using var second = factory.CreateConnection();

        Assert.IsType<SqlConnection>(first);
        Assert.NotSame(first, second);
        Assert.Equal(ConnectionState.Closed, first.State);
        Assert.Equal(ConnectionState.Closed, second.State);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void AddDataAccessServices_Throws_WhenConnectionStringMissing(string? connectionString)
    {
        var services = new ServiceCollection();

        var ex = Assert.Throws<InvalidOperationException>(
            () => services.AddDataAccessServices(BuildConfiguration(connectionString)));

        Assert.Contains(ServiceRegistrations.ConnectionStringName, ex.Message);
    }
}
