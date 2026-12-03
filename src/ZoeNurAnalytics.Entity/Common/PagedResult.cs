namespace ZoeNurAnalytics.Entity.Common;

/// <summary>
/// Sunucu tarafında sayfalanmış sonuç. Toplam kayıt sayısı bilerek YOKTUR:
/// <c>usp_SearchOrders</c> yalnız istenen sayfayı döndürür; toplam sayım F8'de ölçülerek eklenecek (TD12).
/// </summary>
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int PageNumber, int PageSize);
