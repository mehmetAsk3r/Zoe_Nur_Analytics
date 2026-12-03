namespace ZoeNurAnalytics.DataAccess.Options;

/// <summary>
/// Veri erişim ayarları (<c>appsettings.json</c> → <c>DataAccess</c> bölümü). Sır İÇERMEZ;
/// bağlantı cümlesi ayrı tutulur (User Secrets, S5).
/// </summary>
public sealed class DataAccessOptions
{
    public const string SectionName = "DataAccess";

    /// <summary>Komut zaman aşımı (saniye). En yavaş nihai sorgu ~0,25 sn (F4); 30 sn güvenli üst sınır.</summary>
    public int CommandTimeoutSeconds { get; set; } = 30;
}
