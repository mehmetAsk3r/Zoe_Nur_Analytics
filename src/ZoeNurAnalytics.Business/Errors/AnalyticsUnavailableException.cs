namespace ZoeNurAnalytics.Business.Errors;

/// <summary>
/// Analitik verisine şu an ulaşılamıyor (veritabanı bağlantısı kurulamadı). Geçicidir, tekrar denenebilir.
/// API bunu 503 Service Unavailable'a çevirir (D64). Mesaj kullanıcıya gösterilebilir; iç ayrıntı içermez.
/// </summary>
public sealed class AnalyticsUnavailableException : Exception
{
    public AnalyticsUnavailableException(Exception innerException)
        : base("Analitik verisine şu an ulaşılamıyor. Lütfen biraz sonra tekrar deneyin.", innerException)
    {
    }
}
