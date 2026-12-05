using ZoeNurAnalytics.Entity.Orders;

namespace ZoeNurAnalytics.Business.Export;

/// <summary>CSV'deki kod alanlarının Türkçe karşılıkları (docs/database-schema.md ile aynı adlar).</summary>
internal static class OrderLabels
{
    public static string Status(OrderStatus value) => value switch
    {
        OrderStatus.Preparing => "Hazırlanıyor",
        OrderStatus.Shipped => "Kargoda",
        OrderStatus.Delivered => "Teslim Edildi",
        OrderStatus.Cancelled => "İptal",
        OrderStatus.Returned => "İade",
        _ => throw new ArgumentOutOfRangeException(nameof(value), value, null),
    };

    public static string PaymentMethod(PaymentMethod value) => value switch
    {
        Entity.Orders.PaymentMethod.CreditCard => "Kredi Kartı",
        Entity.Orders.PaymentMethod.DebitCard => "Banka Kartı",
        Entity.Orders.PaymentMethod.BankTransfer => "Havale/EFT",
        Entity.Orders.PaymentMethod.CashOnDelivery => "Kapıda Ödeme",
        Entity.Orders.PaymentMethod.DigitalWallet => "Dijital Cüzdan",
        _ => throw new ArgumentOutOfRangeException(nameof(value), value, null),
    };

    public static string PaymentStatus(PaymentStatus value) => value switch
    {
        Entity.Orders.PaymentStatus.Pending => "Beklemede",
        Entity.Orders.PaymentStatus.Captured => "Tahsil Edildi",
        Entity.Orders.PaymentStatus.Refunded => "İade Edildi",
        Entity.Orders.PaymentStatus.Cancelled => "İptal",
        _ => throw new ArgumentOutOfRangeException(nameof(value), value, null),
    };

    public static string Segment(CustomerSegment value) => value switch
    {
        CustomerSegment.Individual => "Bireysel",
        CustomerSegment.Corporate => "Kurumsal",
        _ => throw new ArgumentOutOfRangeException(nameof(value), value, null),
    };
}
