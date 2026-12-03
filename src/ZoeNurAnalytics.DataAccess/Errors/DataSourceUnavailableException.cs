namespace ZoeNurAnalytics.DataAccess.Errors;

/// <summary>
/// Veritabanına bağlanılamadı (bağlantı açılırken hata: sunucu kapalı, ağ, oturum açma, havuz dolu).
/// Mesaj bilerek genel tutulur; ayrıntı yalnız iç istisnadadır (bağlantı cümlesi hiçbir yerde yok).
/// </summary>
public sealed class DataSourceUnavailableException : Exception
{
    public DataSourceUnavailableException(Exception innerException)
        : base("Veri kaynağına bağlanılamadı.", innerException)
    {
    }
}
