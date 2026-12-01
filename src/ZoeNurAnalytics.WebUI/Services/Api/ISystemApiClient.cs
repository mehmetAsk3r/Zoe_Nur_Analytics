namespace ZoeNurAnalytics.WebUI.Services.Api;

public interface ISystemApiClient
{
    /// <summary>
    /// API'nin ayakta olup olmadığını sorar. Bağlantı, zaman aşımı ve beklenmeyen yanıt
    /// durumlarında istisna yerine <see cref="ApiPingResult"/> döner.
    /// Çağıranın iptali (<paramref name="cancellationToken"/>) ise yukarı iletilir.
    /// </summary>
    Task<ApiPingResult> PingAsync(CancellationToken cancellationToken = default);
}
