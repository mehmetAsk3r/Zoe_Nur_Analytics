namespace ZoeNurAnalytics.Entity.Diagnostics;

/// <summary>
/// GET /api/system/ping yanıtı. Yalnızca API sürecinin ayakta olduğunu söyler;
/// veritabanı durumu hakkında hiçbir iddiada bulunmaz.
/// </summary>
public sealed record SystemPingResponse(string Status, string Service, DateTimeOffset ServerTimeUtc)
{
    public const string OkStatus = "ok";
}
