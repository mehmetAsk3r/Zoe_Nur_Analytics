namespace ZoeNurAnalytics.WebUI.Navigation;

/// <summary>Menü öğesi. İkon adı Material Symbols Outlined (yerel font).</summary>
public sealed record NavigationItem(string Key, string Title, string Icon, string Controller, string Action = "Index");

/// <summary>Menü öğesinin ekrana hazır hâli: aktiflik burada hesaplanır, view'da karar verilmez.</summary>
public sealed record NavigationLink(NavigationItem Item, bool IsActive);

/// <summary>
/// Uygulamanın TEK menü tanımı (kenar çubuğu, mobil çekmece ve sayfa başlığı aynı listeyi kullanır).
/// Başlıklar ve ikonlar Stitch D-B kenar çubuğundan (Genel Bakış · Sipariş Yönetimi · Satış Analitiği).
/// </summary>
public static class AppNavigation
{
    public static readonly NavigationItem Dashboard = new("dashboard", "Genel Bakış", "dashboard", "Dashboard");
    public static readonly NavigationItem Orders = new("orders", "Sipariş Yönetimi", "receipt_long", "Orders");
    public static readonly NavigationItem SalesIntelligence = new("sales-intelligence", "Satış Analitiği", "insights", "SalesIntelligence");

    /// <summary>Menüde değil, kenar çubuğunun altındaki API durum rozetinden açılır.</summary>
    public static readonly NavigationItem SystemStatus = new("system-status", "Sistem Durumu", "monitor_heart", "Home");

    public static IReadOnlyList<NavigationItem> MainMenu { get; } = [Dashboard, Orders, SalesIntelligence];

    public static IReadOnlyList<NavigationLink> Build(string? currentController) =>
        MainMenu.Select(item => new NavigationLink(item, IsCurrent(item, currentController))).ToList();

    public static NavigationItem? Find(string? currentController) =>
        MainMenu.Append(SystemStatus).FirstOrDefault(item => IsCurrent(item, currentController));

    private static bool IsCurrent(NavigationItem item, string? currentController) =>
        string.Equals(item.Controller, currentController, StringComparison.OrdinalIgnoreCase);
}
