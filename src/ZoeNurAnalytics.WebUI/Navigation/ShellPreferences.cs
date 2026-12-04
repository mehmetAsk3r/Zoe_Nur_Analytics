namespace ZoeNurAnalytics.WebUI.Navigation;

/// <summary>
/// Kabuk tercihleri (F7.1): kompakt kenar çubuğu ve "hareketi azalt". Kullanıcı seçer, tarayıcı çerezde saklar
/// (motion-engine.js / motion-navigation.js yazar), sunucu okur — sınıf İLK çizimde doğru gelir, sayfa titremez.
/// Çerezler yalnız görünüm tercihidir: kimlik, kişisel veri ya da iş kuralı taşımaz.
/// </summary>
public sealed record ShellPreferences(bool CompactSidebar, bool ReduceMotion)
{
    public const string SidebarCookie = "zn-sidebar";
    public const string MotionCookie = "zn-motion";
    public const string CompactValue = "compact";
    public const string ReduceValue = "reduce";

    public static ShellPreferences From(IRequestCookieCollection cookies) => new(
        string.Equals(cookies[SidebarCookie], CompactValue, StringComparison.Ordinal),
        string.Equals(cookies[MotionCookie], ReduceValue, StringComparison.Ordinal));

    /// <summary>
    /// &lt;html&gt; sınıfları; tercih yoksa null (Razor özniteliği hiç yazmaz → &lt;html lang="tr"&gt; aynı kalır).
    /// Tailwind taraması için sınıf adları TAM metin.
    /// </summary>
    public string? HtmlClass
    {
        get
        {
            var classes = new[]
            {
                CompactSidebar ? "zn-sidebar-compact" : null,
                ReduceMotion ? "zn-reduce-motion" : null,
            }.Where(c => c is not null).ToArray();
            return classes.Length == 0 ? null : string.Join(' ', classes);
        }
    }
}
