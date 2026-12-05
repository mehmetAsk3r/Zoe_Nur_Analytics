using ZoeNurAnalytics.WebUI.Security;

namespace ZoeNurAnalytics.WebUI.Extensions;

public static class PipelineExtensions
{
    /// <summary>WebUI istek hattı. Program.cs ve HTTP testleri aynı hattı kullanır.</summary>
    public static WebApplication UseWebUiPipeline(this WebApplication app)
    {
        // F8.2-B: CSP (nonce) + clickjacking koruması — her yanıtta, hata sayfası dahil (Security/SecurityHeaders.cs).
        app.UseSecurityHeaders(app.Environment.IsDevelopment());

        if (!app.Environment.IsDevelopment())
        {
            app.UseExceptionHandler("/Home/Error");
            app.UseHsts();
        }

        app.UseHttpsRedirection();
        app.UseStaticFiles(); // yalnız yerel dosyalar (wwwroot/lib): CDN yok

        // Sayı ve tarih biçimi her makinede Türkçe (1.234,56) — sunucunun kültürüne bağlı kalmaz.
        var turkish = new System.Globalization.CultureInfo("tr-TR");
        app.UseRequestLocalization(new RequestLocalizationOptions
        {
            DefaultRequestCulture = new Microsoft.AspNetCore.Localization.RequestCulture(turkish),
            SupportedCultures = [turkish],
            SupportedUICultures = [turkish],
        });

        app.UseRouting();

        app.UseAuthorization();

        // F6: varsayılan sayfa Genel Bakış (Dashboard). Sistem Durumu: /Home
        app.MapControllerRoute(
            name: "default",
            pattern: "{controller=Dashboard}/{action=Index}/{id?}");

        return app;
    }
}
