using System.Globalization;
using System.Text;
using ZoeNurAnalytics.Entity.Orders;

namespace ZoeNurAnalytics.Business.Export;

/// <summary>
/// Sipariş CSV biçimi (S5 · docs/security.md). Kurallar:
/// <list type="bullet">
/// <item>UTF-8 + BOM (Excel Türkçe karakterleri doğru açar) · ayırıcı <c>;</c> (Türkçe Excel'in liste ayırıcısı) · satır sonu CRLF (RFC 4180).</item>
/// <item>Ondalık virgül, binlik ayırıcı YOK, her zaman 2 hane (<c>12345,60</c>) — sayı olarak okunur, metin olarak değil.</item>
/// <item>Tarih ISO biçiminde (<c>2025-12-31 23:59:59</c>) — kültürden bağımsız, sıralanabilir.</item>
/// <item>Formül enjeksiyonu: <c>=</c> <c>+</c> <c>-</c> <c>@</c> TAB veya CR ile başlayan hücreye <c>'</c> öneki (OWASP CSV Injection).</item>
/// <item>Kaçış: <c>;</c> <c>"</c> CR veya LF içeren hücre çift tırnağa alınır, içindeki <c>"</c> ikilenir.</item>
/// </list>
/// </summary>
public static class OrderCsvFormat
{
    public const char Separator = ';';
    public const string NewLine = "\r\n";
    public const string ContentType = "text/csv; charset=utf-8";

    /// <summary>BOM'lu UTF-8 (yazıcının başına EF BB BF koyar).</summary>
    public static readonly Encoding Encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);

    private static readonly NumberFormatInfo Number = new()
    {
        NumberDecimalSeparator = ",",
        NumberGroupSeparator = "",
        NegativeSign = "-",
    };

    public static readonly IReadOnlyList<string> Header =
    [
        "Sipariş No", "Sipariş Tarihi", "Müşteri No", "Müşteri", "Segment", "İl Kodu", "İl",
        "Sipariş Durumu", "Ödeme Yöntemi", "Ödeme Durumu", "Ara Toplam", "İndirim", "Kargo", "Toplam Tutar",
    ];

    /// <summary>Dosya adı yalnız ASCII (Content-Disposition'da kodlama sorunu yok): <c>zonurix-siparisler_20250101-20251231.csv</c>.</summary>
    public static string FileName(DateOnly startDate, DateOnly endDate) =>
        string.Create(CultureInfo.InvariantCulture, $"zonurix-siparisler_{startDate:yyyyMMdd}-{endDate:yyyyMMdd}.csv");

    public static string FormatAmount(decimal value) => value.ToString("0.00", Number);

    public static string FormatDate(DateTime value) => value.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

    /// <summary>Tek hücrenin güvenli metni: önce formül öneki, sonra gerekiyorsa tırnaklama.</summary>
    public static string Cell(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return "";
        }

        if (value[0] is '=' or '+' or '-' or '@' or '\t' or '\r')
        {
            value = "'" + value;
        }

        return value.AsSpan().IndexOfAny(";\"\r\n") >= 0
            ? "\"" + value.Replace("\"", "\"\"", StringComparison.Ordinal) + "\""
            : value;
    }

    public static string HeaderLine() => string.Join(Separator, Header.Select(Cell));

    public static string Line(OrderExportRowDto row) => string.Join(Separator,
    [
        Cell(row.OrderNo),
        Cell(FormatDate(row.OrderDate)),
        Cell(row.CustomerNo),
        Cell(row.CustomerName),
        Cell(OrderLabels.Segment(row.CustomerSegment)),
        Cell(row.CityId.ToString(CultureInfo.InvariantCulture)),
        Cell(row.CityName),
        Cell(OrderLabels.Status(row.Status)),
        Cell(OrderLabels.PaymentMethod(row.PaymentMethod)),
        Cell(OrderLabels.PaymentStatus(row.PaymentStatus)),
        Cell(FormatAmount(row.Subtotal)),
        Cell(FormatAmount(row.DiscountAmount)),
        Cell(FormatAmount(row.ShippingFee)),
        Cell(FormatAmount(row.TotalAmount)),
    ]);
}
