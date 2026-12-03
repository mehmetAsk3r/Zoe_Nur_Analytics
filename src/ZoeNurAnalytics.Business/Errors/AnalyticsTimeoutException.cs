namespace ZoeNurAnalytics.Business.Errors;

/// <summary>
/// Veritabanı sorgusu zaman aşımına uğradı (komut süresi doldu; çağıranın iptali DEĞİL).
/// API bunu 504 Gateway Timeout'a çevirir: API, arkasındaki veri kaynağından zamanında yanıt alamadı (D64).
/// </summary>
public sealed class AnalyticsTimeoutException : Exception
{
    public AnalyticsTimeoutException(Exception innerException)
        : base("Rapor zamanında hazırlanamadı. Tarih aralığını daraltıp tekrar deneyin.", innerException)
    {
    }
}
