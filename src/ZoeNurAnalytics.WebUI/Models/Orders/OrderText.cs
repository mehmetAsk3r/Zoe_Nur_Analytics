using System.Globalization;
using ZoeNurAnalytics.Entity.Orders;
using ZoeNurAnalytics.WebUI.Models.Components;
using ZoeNurAnalytics.WebUI.Models.Dashboard;

namespace ZoeNurAnalytics.WebUI.Models.Orders;

/// <summary>
/// Sipariş ekranının Türkçe etiketleri ve biçimleri. Etiketler docs/database-schema.md ve CSV (Business OrderLabels) ile AYNIDIR —
/// WebUI Business'a başvuramadığı için burada ayrı tutulur; eşitliği bir test korur (aynı enum değeri → aynı metin).
/// </summary>
public static class OrderText
{
    private static readonly string[] MonthsShort = ["Oca", "Şub", "Mar", "Nis", "May", "Haz", "Tem", "Ağu", "Eyl", "Eki", "Kas", "Ara"];

    public static string Status(OrderStatus value) => ComponentStyles.ForOrderStatus(value).Text;

    public static string PaymentMethod(PaymentMethod value) => value switch
    {
        Entity.Orders.PaymentMethod.CreditCard => "Kredi Kartı",
        Entity.Orders.PaymentMethod.DebitCard => "Banka Kartı",
        Entity.Orders.PaymentMethod.BankTransfer => "Havale/EFT",
        Entity.Orders.PaymentMethod.CashOnDelivery => "Kapıda Ödeme",
        Entity.Orders.PaymentMethod.DigitalWallet => "Dijital Cüzdan",
        _ => throw new ArgumentOutOfRangeException(nameof(value), value, null),
    };

    /// <summary>Ödeme yöntemi ikonu (Material Symbols, yerel font).</summary>
    public static string PaymentIcon(PaymentMethod value) => value switch
    {
        Entity.Orders.PaymentMethod.CreditCard => "credit_card",
        Entity.Orders.PaymentMethod.DebitCard => "credit_card",
        Entity.Orders.PaymentMethod.BankTransfer => "account_balance",
        Entity.Orders.PaymentMethod.CashOnDelivery => "local_shipping",
        Entity.Orders.PaymentMethod.DigitalWallet => "account_balance_wallet",
        _ => throw new ArgumentOutOfRangeException(nameof(value), value, null),
    };

    public static BadgeModel PaymentStatus(PaymentStatus value) => value switch
    {
        Entity.Orders.PaymentStatus.Pending => new("Beklemede", BadgeTone.Amber),
        Entity.Orders.PaymentStatus.Captured => new("Tahsil Edildi", BadgeTone.Emerald),
        Entity.Orders.PaymentStatus.Refunded => new("İade Edildi", BadgeTone.Indigo),
        Entity.Orders.PaymentStatus.Cancelled => new("İptal", BadgeTone.Rose),
        _ => throw new ArgumentOutOfRangeException(nameof(value), value, null),
    };

    public static BadgeModel Segment(CustomerSegment value) => value switch
    {
        CustomerSegment.Individual => new("Bireysel", BadgeTone.Slate),
        CustomerSegment.Corporate => new("Kurumsal", BadgeTone.Indigo),
        _ => throw new ArgumentOutOfRangeException(nameof(value), value, null),
    };

    /// <summary>"Selin Kaya" → "SK"; tek kelime → ilk iki harf. Türkçe büyük harf (i → İ).</summary>
    public static string Initials(string name)
    {
        var parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var letters = parts.Length switch
        {
            0 => "?",
            1 => parts[0].Length >= 2 ? parts[0][..2] : parts[0],
            _ => string.Concat(parts[0][0], parts[^1][0]),
        };
        return letters.ToUpper(TrFormat.Culture);
    }

    /// <summary>13 Kas 2024</summary>
    public static string ShortDate(DateTime value) =>
        string.Create(CultureInfo.InvariantCulture, $"{value.Day} {MonthsShort[value.Month - 1]} {value.Year}");

    /// <summary>17:12:05</summary>
    public static string Time(DateTime value) => value.ToString("HH:mm:ss", CultureInfo.InvariantCulture);

    /// <summary>14 Kasım 2024, 14:32</summary>
    public static string LongDateTime(DateTime value) => value.ToString("d MMMM yyyy, HH:mm", TrFormat.Culture);

    /// <summary>Plaka kodu iki haneli: 6 → "06".</summary>
    public static string Plate(byte cityId) => cityId.ToString("00", CultureInfo.InvariantCulture);
}
