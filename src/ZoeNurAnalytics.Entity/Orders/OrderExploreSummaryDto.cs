namespace ZoeNurAnalytics.Entity.Orders;

/// <summary>
/// Filtrenin tamamının toplamları (yalnız görünen sayfanın değil) — <c>dbo.usp_ExploreOrdersSummary</c>.
/// Oran ve ortalama payda 0 ise <c>null</c>'dır (sıfıra bölme yok; arayüz "—" gösterir).
/// </summary>
public sealed record OrderExploreSummaryDto(
    int TotalCount,            // filtreyle eşleşen sipariş sayısı
    decimal TotalAmount,       // Σ TotalAmount (R1) — boş kümede 0
    decimal? AverageAmount,    // TotalAmount / TotalCount, 2 hane (yarıyı yukarı) — boş kümede null
    int DeliveredCount,        // Status 3
    int CancelledCount,        // Status 4
    int ReturnedCount,         // Status 5
    decimal? CompletionRate);  // R11: Teslim ÷ (Teslim + İade + İptal), 0–100, 1 hane — sonuçlanmış sipariş yoksa null
