namespace ZoeNurAnalytics.Entity.SalesIntelligence;

/// <summary>
/// Tekrar alışveriş oranı — <c>dbo.usp_GetRepeatCustomerRate</c> sonuç kolonlarıyla aynı ad ve sırada.
/// Satın alma = durumu 4/5 olmayan sipariş. Aralıkta satın alan müşteri yoksa oran tanımsızdır (null).
/// </summary>
public sealed record RepeatCustomerRateDto(
    int PurchasingCustomers,  // int — en az 1 satın alması olan müşteri
    int RepeatCustomers,      // int — en az 2 satın alması olan müşteri
    decimal? RepeatRatePct);  // decimal(5,2) — yüzde, 0–100
