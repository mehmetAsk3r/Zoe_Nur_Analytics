using System.Data.Common;

namespace ZoeNurAnalytics.DataAccess.Connection;

/// <summary>
/// Her çağrıda yeni ve kapalı bir veritabanı bağlantısı üretir.
/// Bağlantıyı açmak ve kapatmak (using) çağıranın sorumluluğundadır;
/// havuzlamayı ADO.NET kendisi yapar.
/// </summary>
public interface ISqlConnectionFactory
{
    DbConnection CreateConnection();
}
