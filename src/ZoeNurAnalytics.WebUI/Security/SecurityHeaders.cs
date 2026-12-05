using System.Security.Cryptography;

namespace ZoeNurAnalytics.WebUI.Security;

/// <summary>
/// F8.2-B · Content-Security-Policy + clickjacking koruması (docs/security.md S6). Her yanıta, yanıt BAŞLAMADAN hemen önce
/// yazılır (OnStarting) → hata sayfası ve dosya indirme dahil. Politika mevcut ön yüzü değiştirmeden çalışır:
/// <list type="bullet">
/// <item>script-src 'self' + istek başına nonce: tek satır içi betik (_Layout'taki hareket başlatıcısı, ilk çizimden önce
/// çalışmak zorunda) nonce taşır; başka satır içi betik ve olay özniteliği çalışmaz. eval/new Function yok.</item>
/// <item>style-src 'self' (style-src-elem buna düşer → &lt;style&gt; blokları yasak) · style-src-attr 'unsafe-inline': yalnız
/// sunucunun yazdığı style ÖZNİTELİKLERİ (sıralama çubuğu genişliği). Öznitelik betik çalıştıramaz; JS'in CSSOM ile yazdığı
/// stiller (hareket, Chart.js) CSP'ye tabi değildir.</item>
/// <item>img-src 'self' data: (Tailwind form okları satır içi SVG) · font-src 'self' (yerel fontlar) · connect-src 'self'
/// (yalnız aynı kaynaktan detay parçası; tarayıcı API'ye gitmez, D90).</item>
/// <item>frame-ancestors 'none' + X-Frame-Options: DENY (eski tarayıcılar) → sayfa hiçbir çerçeveye gömülemez.</item>
/// </list>
/// Yalnız Development: Visual Studio/dotnet watch tarayıcı yenilemesinin yerel WebSocket'i (ws/wss localhost) connect-src'ye eklenir.
/// </summary>
public static class SecurityHeaders
{
    public const string ContentSecurityPolicy = "Content-Security-Policy";
    public const string FrameOptions = "X-Frame-Options";
    private const string NonceKey = "zn.csp.nonce";

    /// <summary>Bu isteğin CSP nonce'u (satır içi &lt;script nonce="…"&gt; için). Pipeline dışında çağrılırsa boş döner.</summary>
    public static string CspNonce(this HttpContext context) =>
        context.Items.TryGetValue(NonceKey, out var value) && value is string nonce ? nonce : string.Empty;

    public static string Policy(string nonce, bool isDevelopment) =>
        "default-src 'self'; " +
        $"script-src 'self' 'nonce-{nonce}'; " +
        "style-src 'self'; " +
        "style-src-attr 'unsafe-inline'; " +
        "img-src 'self' data:; " +
        "font-src 'self'; " +
        (isDevelopment ? "connect-src 'self' ws://localhost:* wss://localhost:*; " : "connect-src 'self'; ") +
        "object-src 'none'; " +
        "base-uri 'self'; " +
        "form-action 'self'; " +
        "frame-ancestors 'none'";

    public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app, bool isDevelopment) =>
        app.Use(async (context, next) =>
        {
            var nonce = Convert.ToBase64String(RandomNumberGenerator.GetBytes(16));
            context.Items[NonceKey] = nonce;
            context.Response.OnStarting(() =>
            {
                context.Response.Headers[ContentSecurityPolicy] = Policy(nonce, isDevelopment);
                context.Response.Headers[FrameOptions] = "DENY";
                return Task.CompletedTask;
            });
            await next();
        });
}
