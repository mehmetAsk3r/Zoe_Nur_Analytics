namespace ZoeNurAnalytics.DataAccess.Errors;

/// <summary>
/// Bağlantı açıldı ama komut <c>DataAccess:CommandTimeoutSeconds</c> içinde bitmedi
/// (SqlClient hata numarası -2). Çağıranın iptali bu değildir; o <see cref="OperationCanceledException"/> olur.
/// </summary>
public sealed class DataSourceTimeoutException : Exception
{
    /// <summary>SqlClient'ın istemci tarafı zaman aşımı numarası.</summary>
    public const int SqlClientTimeoutNumber = -2;

    public DataSourceTimeoutException(int commandTimeoutSeconds, Exception innerException)
        : base($"Sorgu {commandTimeoutSeconds} sn içinde tamamlanmadı.", innerException)
    {
        CommandTimeoutSeconds = commandTimeoutSeconds;
    }

    public int CommandTimeoutSeconds { get; }
}
