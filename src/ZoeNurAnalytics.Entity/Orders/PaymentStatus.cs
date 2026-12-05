namespace ZoeNurAnalytics.Entity.Orders;

/// <summary>
/// <c>Payments.Status</c> (tinyint, CHECK 1–4). Değerler veritabanıyla birebir aynıdır.
/// </summary>
public enum PaymentStatus : byte
{
    Pending = 1,   // Beklemede (yalnız Kapıda Ödeme)
    Captured = 2,  // Tahsil Edildi
    Refunded = 3,  // İade Edildi (tam iade, D27)
    Cancelled = 4, // İptal (hiç tahsil edilmedi)
}
