namespace ZoeNurAnalytics.Entity.Dashboard;

/// <summary>
/// Dashboard KPI'ları — <c>dbo.usp_GetDashboardKpis</c> sonuç kolonlarıyla aynı ad ve sırada.
/// Aralıkta sipariş yoksa sayılar ve ciro 0'dır (SQL'in boş toplam NULL'u veri katmanında 0'a çevrilir);
/// <see cref="AverageBasket"/> ise TANIMSIZ olduğu için null kalır (0 ₺ yanıltıcı olurdu).
/// </summary>
public sealed record DashboardKpiDto(
    int TotalOrders,         // int — tüm durumlar dahil sipariş sayısı
    decimal Revenue,         // decimal(38,2) — Ciro (R1): Σ LineTotal, durum 4/5 hariç
    int CustomerCount,       // int — aralıkta siparişi olan müşteri
    int RevenueOrders,       // int — ciroya giren sipariş sayısı
    decimal? AverageBasket); // decimal(18,2) — Revenue / RevenueOrders
