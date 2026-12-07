using ZoeNurAnalytics.Entity.Orders;

namespace ZoeNurAnalytics.Entity.SalesIntelligence;

/// <summary>
/// İlk 20 müşteri satırı (Case §06 S1) — <c>dbo.usp_GetTopCustomers</c> sonuç kolonlarıyla aynı ad ve sırada.
/// Sıralama SQL'de: Revenue DESC, CustomerId. Ciro ve sipariş sayısı yalnız ciroya giren siparişlerden (R1, durum 4/5 hariç).
/// İl müşterinin güncel adresidir; e-posta bu raporda yoktur (D117).
/// </summary>
public sealed record TopCustomerDto(
    int CustomerId,           // int
    string CustomerNo,        // varchar(11)
    string CustomerName,      // nvarchar(150)
    CustomerSegment Segment,  // tinyint — 1 Bireysel · 2 Kurumsal
    byte CityId,              // tinyint — plaka kodu
    string CityName,          // nvarchar(50)
    decimal Revenue,          // decimal(38,2) — R1
    int OrderCount,           // int — ciroya giren sipariş
    decimal AverageBasket,    // decimal(18,2) — Revenue ÷ OrderCount (R1 ortalama sepet)
    decimal RevenueSharePct,  // decimal(5,2) — aralığın toplam cirosu içindeki pay
    DateOnly LastOrderDate);  // date — aralıktaki son ciroya giren sipariş günü
