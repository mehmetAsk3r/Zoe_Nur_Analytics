using System.Globalization;
using System.Text;
using ZoeNurAnalytics.Entity.Orders;
using ZoeNurAnalytics.WebUI.Models.Dashboard;

namespace ZoeNurAnalytics.WebUI.Models.Orders;

/// <summary>
/// Sipariş Yönetimi'nin URL sözleşmesi (F8). Ekranın bütün durumu sorgu dizesindedir: yenileme, geri/ileri, yer imi ve paylaşılan
/// bağlantı AYNI sonucu verir. Anahtarlar:
/// <c>range · start · end</c> (Genel Bakış ile aynı, <see cref="DashboardDateFilter"/>) ·
/// <c>city</c> (plaka 1–81) · <c>status</c> (1–5) · <c>q</c> (arama) · <c>min · max</c> (₺, nokta ondalık) ·
/// <c>sort</c> (date|amount|orderNo|customer) · <c>dir</c> (asc|desc) · <c>page</c> · <c>size</c> (25|50|100).
/// Varsayılan değerler URL'ye YAZILMAZ (kısa ve kararlı bağlantılar).
/// Doğrulamanın asıl yeri Business'tır (API 400 + Türkçe mesaj); burada yalnız SÖZDİZİMİ denetlenir
/// (ör. <c>city=abc</c>): bozuk değer sessizce yok sayılmaz, hata olarak gösterilir ve API çağrılmaz.
/// </summary>
public sealed record OrdersQuery
{
    public const int DefaultPageSize = 50;
    public static readonly IReadOnlyList<int> PageSizes = [25, 50, 100];

    public string? Range { get; init; }
    public DateOnly? Start { get; init; }
    public DateOnly? End { get; init; }
    public byte? City { get; init; }
    public OrderStatus? Status { get; init; }
    public string? Search { get; init; }
    public decimal? MinAmount { get; init; }
    public decimal? MaxAmount { get; init; }
    public OrderSortField Sort { get; init; } = OrderSortField.Date;
    public SortDirection Dir { get; init; } = SortDirection.Desc;
    public int Page { get; init; } = 1;
    public int Size { get; init; } = DefaultPageSize;

    /// <summary>Sözdizimi hataları (Türkçe, kullanıcıya gösterilir). Doluysa API çağrılmaz.</summary>
    public IReadOnlyList<string> Errors { get; init; } = [];

    public bool HasFilters => City is not null || Status is not null || Search is not null || MinAmount is not null || MaxAmount is not null;

    // ---------- Ayrıştırma ----------

    public static OrdersQuery Parse(
        string? range, string? start, string? end, string? city, string? status, string? q,
        string? min, string? max, string? sort, string? dir, string? page, string? size)
    {
        var errors = new List<string>();

        var query = new OrdersQuery
        {
            Range = Blank(range),
            Start = ParseDate(start, "Başlangıç tarihi", errors),
            End = ParseDate(end, "Bitiş tarihi", errors),
            City = ParseCity(city, errors),
            Status = ParseStatus(status, errors),
            Search = Blank(q),
            MinAmount = ParseAmount(min, "En düşük tutar", errors),
            MaxAmount = ParseAmount(max, "En yüksek tutar", errors),
            Sort = ParseSort(sort, errors),
            Dir = ParseDir(dir, errors),
            Page = ParsePage(page, errors),
            Size = ParseSize(size, errors),
        };
        return query with { Errors = errors };
    }

    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static DateOnly? ParseDate(string? value, string label, List<string> errors)
    {
        if (Blank(value) is not { } text) { return null; }
        if (DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)) { return date; }
        errors.Add($"{label} geçersiz (beklenen biçim: yyyy-AA-gg).");
        return null;
    }

    private static byte? ParseCity(string? value, List<string> errors)
    {
        if (Blank(value) is not { } text) { return null; }
        if (byte.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var id) && TurkishCities.Contains(id)) { return id; }
        errors.Add("İl seçimi geçersiz (plaka kodu 1–81 olmalı).");
        return null;
    }

    private static OrderStatus? ParseStatus(string? value, List<string> errors)
    {
        if (Blank(value) is not { } text) { return null; }
        if (byte.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var code) && Enum.IsDefined(typeof(OrderStatus), code))
        {
            return (OrderStatus)code;
        }
        errors.Add("Sipariş durumu geçersiz.");
        return null;
    }

    private static decimal? ParseAmount(string? value, string label, List<string> errors)
    {
        if (Blank(value) is not { } text) { return null; }
        // input type=number değeri her tarayıcıda nokta ondalıklıdır; binlik ayırıcı kabul edilmez (1.000 ≠ 1000 belirsizliği yok).
        if (decimal.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount)) { return amount; }
        errors.Add($"{label} geçersiz (yalnız rakam ve ondalık nokta).");
        return null;
    }

    private static OrderSortField ParseSort(string? value, List<string> errors)
    {
        if (Blank(value) is not { } text) { return OrderSortField.Date; }
        var match = SortKeys.FirstOrDefault(k => string.Equals(k.Key, text, StringComparison.OrdinalIgnoreCase));
        if (match.Key is not null) { return match.Field; }
        errors.Add("Sıralama alanı geçersiz.");
        return OrderSortField.Date;
    }

    private static SortDirection ParseDir(string? value, List<string> errors)
    {
        switch (Blank(value)?.ToLowerInvariant())
        {
            case null: return SortDirection.Desc;
            case "asc": return SortDirection.Asc;
            case "desc": return SortDirection.Desc;
            default:
                errors.Add("Sıralama yönü geçersiz (asc ya da desc).");
                return SortDirection.Desc;
        }
    }

    private static int ParsePage(string? value, List<string> errors)
    {
        if (Blank(value) is not { } text) { return 1; }
        if (int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var page) && page >= 1) { return page; }
        errors.Add("Sayfa numarası geçersiz (1 ya da daha büyük bir tam sayı).");
        return 1;
    }

    private static int ParseSize(string? value, List<string> errors)
    {
        if (Blank(value) is not { } text) { return DefaultPageSize; }
        if (int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var size) && PageSizes.Contains(size)) { return size; }
        errors.Add("Sayfa başına kayıt 25, 50 ya da 100 olabilir.");
        return DefaultPageSize;
    }

    // ---------- Sıralama anahtarları ----------

    public static readonly IReadOnlyList<(string Key, OrderSortField Field)> SortKeys =
    [
        ("date", OrderSortField.Date),
        ("amount", OrderSortField.Amount),
        ("orderNo", OrderSortField.OrderNo),
        ("customer", OrderSortField.Customer),
    ];

    public static string SortKey(OrderSortField field) => SortKeys.First(k => k.Field == field).Key;

    // ---------- URL üretimi ----------

    /// <summary>
    /// Sayfanın kendi bağlantıları için sorgu değerleri (varsayılanlar yazılmaz). <paramref name="includePage"/> false ise sayfa
    /// numarası düşer: filtre/sıralama/boyut değişince ilk sayfaya dönülür (F8 §8).
    /// </summary>
    public IReadOnlyDictionary<string, string> ToRouteValues(bool includePage = true)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        AddDate(values);
        if (City is { } c) { values["city"] = c.ToString(CultureInfo.InvariantCulture); }
        if (Status is { } s) { values["status"] = ((byte)s).ToString(CultureInfo.InvariantCulture); }
        if (Search is { } q) { values["q"] = q; }
        if (MinAmount is { } min) { values["min"] = min.ToString(CultureInfo.InvariantCulture); }
        if (MaxAmount is { } max) { values["max"] = max.ToString(CultureInfo.InvariantCulture); }
        if (Sort != OrderSortField.Date) { values["sort"] = SortKey(Sort); }
        if (Dir != SortDirection.Desc) { values["dir"] = "asc"; }
        if (Size != DefaultPageSize) { values["size"] = Size.ToString(CultureInfo.InvariantCulture); }
        if (includePage && Page > 1) { values["page"] = Page.ToString(CultureInfo.InvariantCulture); }
        return values;
    }

    private void AddDate(Dictionary<string, string> values)
    {
        if (Range is { } r) { values["range"] = r; }
        if (Start is { } s) { values["start"] = s.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); }
        if (End is { } e) { values["end"] = e.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); }
    }

    /// <summary><c>/Orders?…</c> — sorgu dizesi kodlanmış (Türkçe harf ve boşluk güvenli).</summary>
    public static string Url(string path, IReadOnlyDictionary<string, string> values)
    {
        if (values.Count == 0) { return path; }
        var sb = new StringBuilder(path).Append('?');
        var first = true;
        foreach (var (key, value) in values)
        {
            if (!first) { sb.Append('&'); }
            first = false;
            sb.Append(Uri.EscapeDataString(key)).Append('=').Append(Uri.EscapeDataString(value));
        }
        return sb.ToString();
    }

    // ---------- API sorgusu ----------

    /// <summary>
    /// API'nin <c>/api/orders/explore</c> ve <c>/api/orders/export</c> parametreleri (OrderExploreFilter/Request adlarıyla).
    /// Tarih çözülmüş aralıktan gelir (hazır aralıklar veri setinin son gününe göre, D81/D84).
    /// </summary>
    public string ToApiQuery(DateOnly startDate, DateOnly endDate, bool includePaging)
    {
        var values = new List<KeyValuePair<string, string>>
        {
            new("startDate", startDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
            new("endDate", endDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
        };
        if (City is { } c) { values.Add(new("cityId", c.ToString(CultureInfo.InvariantCulture))); }
        if (Status is { } s) { values.Add(new("status", ((byte)s).ToString(CultureInfo.InvariantCulture))); }
        if (Search is { } q) { values.Add(new("search", q)); }
        if (MinAmount is { } min) { values.Add(new("minAmount", min.ToString(CultureInfo.InvariantCulture))); }
        if (MaxAmount is { } max) { values.Add(new("maxAmount", max.ToString(CultureInfo.InvariantCulture))); }
        values.Add(new("sortBy", Sort.ToString()));
        values.Add(new("sortDir", Dir.ToString()));
        if (includePaging)
        {
            values.Add(new("pageNumber", Page.ToString(CultureInfo.InvariantCulture)));
            values.Add(new("pageSize", Size.ToString(CultureInfo.InvariantCulture)));
        }
        return string.Join("&", values.Select(v => Uri.EscapeDataString(v.Key) + "=" + Uri.EscapeDataString(v.Value)));
    }
}
