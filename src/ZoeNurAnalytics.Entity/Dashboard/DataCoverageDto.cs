namespace ZoeNurAnalytics.Entity.Dashboard;

/// <summary>
/// Veri setinin kapsamı — <c>dbo.usp_GetDataCoverage</c>. Hazır tarih filtreleri (Bugün, Son 7/30/90/365 gün, YTD,
/// Tüm veri) takvimin bugününe değil <see cref="LastOrderDate"/>'e göre hesaplanır (D81). Tablo boşsa tarihler null.
/// </summary>
public sealed record DataCoverageDto(
    DateOnly? FirstOrderDate, // date — ilk siparişin günü
    DateOnly? LastOrderDate,  // date — son siparişin günü (sentetik veri: 2026-11-30)
    int TotalOrders);         // int — bütün siparişler
