using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using ZoeNurAnalytics.Business.Extensions;
using DataAccessRegistrations = ZoeNurAnalytics.DataAccess.Extensions.ServiceRegistrations;

namespace ZoeNurAnalytics.Tests.Integration;

/// <summary>
/// Gerçek veritabanı testlerinin ortak kurulumu. Bağlantı cümlesi API'nin User Secrets'ından
/// (ya da <c>ConnectionStrings__ZoeNurAnalyticsDb</c> ortam değişkeninden) okunur; repoda sır yoktur.
///
/// Bağlantı yoksa ya da yanlış veritabanını gösteriyorsa kurulum HATA verir:
/// testler atlanmış ya da başarılı GÖRÜNMEZ, hepsi kırmızı olur.
/// Yalnız okuma yapılır: dört stored procedure + iki salt okunur katalog sorgusu.
/// </summary>
public sealed class DatabaseFixture : IAsyncLifetime
{
    /// <summary>src/ZoeNurAnalytics.API/ZoeNurAnalytics.API.csproj → UserSecretsId.</summary>
    private const string ApiUserSecretsId = "2891a5b2-8dd0-45ca-976f-907b4e1786a7";

    /// <summary>F3/F4 referansları yalnız 2M siparişlik asıl veritabanında geçerlidir (test DB'si 90K pilot).</summary>
    public const string ExpectedDatabase = "ZoeNurAnalyticsDb";

    private ServiceProvider? _provider;

    public string ConnectionString { get; private set; } = "";

    public IServiceProvider Services => _provider ?? throw new InvalidOperationException("Fixture başlatılmadı.");

    public async Task InitializeAsync()
    {
        var (configuration, connectionString) = await ResolveAsync();
        ConnectionString = connectionString;

        var services = new ServiceCollection().AddLogging();
        DataAccessRegistrations.AddDataAccessServices(services, configuration);
        services.AddBusinessServices();
        _provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }

    /// <summary>
    /// Bağlantı cümlesini bulur ve yalnız <see cref="ExpectedDatabase"/>'i gösterdiğini doğrular; aksi hâlde HATA verir.
    /// HTTP entegrasyon sunucusu da aynı kuralı kullanır.
    /// </summary>
    public static async Task<(IConfiguration Configuration, string ConnectionString)> ResolveAsync()
    {
        var configuration = new ConfigurationBuilder()
            .AddUserSecrets(ApiUserSecretsId)
            .AddEnvironmentVariables()
            .Build();

        var connectionString = configuration.GetConnectionString(DataAccessRegistrations.ConnectionStringName);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"Entegrasyon testleri için 'ConnectionStrings:{DataAccessRegistrations.ConnectionStringName}' bulunamadı " +
                "(API User Secrets veya ortam değişkeni). Yalnız birim testleri için: dotnet test --filter \"Category!=Integration\"");
        }

        await using (var connection = new SqlConnection(connectionString))
        {
            var database = await connection.ExecuteScalarAsync<string>("SELECT DB_NAME();");
            if (database != ExpectedDatabase)
            {
                // Mesajda bağlantı cümlesi YOK; yalnız veritabanı adı.
                throw new InvalidOperationException(
                    $"Entegrasyon testleri '{ExpectedDatabase}' bekliyor, bağlantı '{database}' veritabanını gösteriyor.");
            }
        }

        return (configuration, connectionString);
    }

    public async Task DisposeAsync()
    {
        if (_provider is not null)
        {
            await _provider.DisposeAsync();
        }
    }
}

/// <summary>Veritabanı testleri tek koleksiyonda: sırayla çalışır (ölçümler birbirini etkilemez).</summary>
[CollectionDefinition(Name)]
public sealed class DatabaseCollection : ICollectionFixture<DatabaseFixture>
{
    public const string Name = "Database";
}
