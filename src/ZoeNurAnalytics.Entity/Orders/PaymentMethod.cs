namespace ZoeNurAnalytics.Entity.Orders;

/// <summary>
/// <c>Payments.Method</c> (tinyint, CHECK 1–5). Değerler veritabanıyla birebir aynıdır.
/// </summary>
public enum PaymentMethod : byte
{
    CreditCard = 1,     // Kredi Kartı
    DebitCard = 2,      // Banka Kartı
    BankTransfer = 3,   // Havale/EFT
    CashOnDelivery = 4, // Kapıda Ödeme
    DigitalWallet = 5,  // Dijital Cüzdan
}
