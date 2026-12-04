using ZoeNurAnalytics.Entity.Orders;

namespace ZoeNurAnalytics.Entity.Dashboard;

/// <summary>
/// Sipariş durumu dağılımının bir satırı — <c>dbo.usp_GetOrderStatusDistribution</c>. Beş durumun her biri döner;
/// aralıkta olmayan durumun adedi gerçek 0'dır. Aralıkta hiç sipariş yoksa <see cref="SharePct"/> tanımsızdır (null).
/// </summary>
public sealed record OrderStatusShareDto(
    OrderStatus Status,  // tinyint 1–5
    int OrderCount,      // int
    decimal? SharePct);  // decimal(5,2) — tüm siparişler içindeki pay
