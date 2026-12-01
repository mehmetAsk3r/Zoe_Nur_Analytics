using ZoeNurAnalytics.Entity.Diagnostics;

namespace ZoeNurAnalytics.WebUI.Services.Api;

/// <summary>
/// Ping sonucunun ekrana taşınan hâli. Hata durumlarında istisna fırlatılmaz;
/// durum ve kullanıcıya gösterilecek kısa mesaj döner.
/// </summary>
public sealed record ApiPingResult(
    ApiConnectionStatus Status,
    string Message,
    long ElapsedMilliseconds,
    SystemPingResponse? Response = null)
{
    public bool IsConnected => Status == ApiConnectionStatus.Connected;
}
