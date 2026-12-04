namespace ZoeNurAnalytics.WebUI.Branding;

/// <summary>
/// Kullanıcıya görünen marka kimliği — TEK MERKEZ (F7, D83). Teknik adlar (çözüm, proje, namespace, veritabanı,
/// SQL nesneleri, API adresleri) <b>değişmez</b>: "ZoeNurAnalytics" teknik ad olarak kalır.
/// Marka işareti (kenar çubuğundaki çubuk grafik simgesi) F6'daki Stitch D-B işaretidir; nihai logo kullanıcı kararıdır.
/// </summary>
public static class ProductBrand
{
    /// <summary>Ana marka.</summary>
    public const string Name = "Zonurix";

    /// <summary>Ürün adı (tarayıcı başlığı, erişilebilir ad).</summary>
    public const string ProductName = "Zonurix Analytics";

    /// <summary>Kelime işaretinin ikinci kısmı (D-B'de mavi yazılan "Analytics").</summary>
    public const string ProductSuffix = "Analytics";

    public const string Description = "E-Commerce Analytics Platform";

    public const string Slogan = "Intelligence Through Data";

    /// <summary>Tarayıcı sekmesi: "Genel Bakış · Zonurix Analytics".</summary>
    public static string PageTitle(string? page) =>
        string.IsNullOrWhiteSpace(page) ? ProductName : $"{page} · {ProductName}";
}
