using System.Data.Common;
using Microsoft.Data.SqlClient;

namespace ZoeNurAnalytics.DataAccess.Connection;

/// <summary>
/// Singleton olarak kaydedilir; yalnızca bağlantı cümlesini tutar.
/// Açık bir bağlantıyı asla saklamaz — her çağrı yeni bir SqlConnection döndürür.
/// </summary>
public sealed class SqlConnectionFactory : ISqlConnectionFactory
{
    private readonly string _connectionString;

    public SqlConnectionFactory(string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        _connectionString = connectionString;
    }

    public DbConnection CreateConnection() => new SqlConnection(_connectionString);
}
