using ZoeNurAnalytics.Entity.Orders;

namespace ZoeNurAnalytics.DataAccess.Repositories;

/// <summary>
/// Order Explorer'ın DOĞRULANMIŞ ve normalize edilmiş filtresi — SP parametreleriyle birebir (Business kurar).
/// Arama metni burada türüne ayrılmıştır: en fazla biri dolu (<see cref="OrderNoPrefix"/>, <see cref="CustomerNoPrefix"/>
/// ya da <see cref="CustomerName"/>). <c>null</c> = o filtre yok.
/// </summary>
public sealed record OrderExploreCriteria(
    DateOnly StartDate,
    DateOnly EndDate,
    byte? CityId,
    OrderStatus? Status,
    string? OrderNoPrefix,      // varchar(15), yalnız [A-Z0-9-]
    string? CustomerNoPrefix,   // varchar(11), yalnız [A-Z0-9-]
    string? CustomerName,       // nvarchar(100), ham metin (LIKE kaçışı SQL'de)
    decimal? MinAmount,
    decimal? MaxAmount,
    OrderSortField SortBy,
    SortDirection SortDir);

/// <summary>
/// <c>dbo.usp_ExploreOrdersSummary</c> satırı: filtrenin ham toplamları (oran/ortalama Business'ta hesaplanır).
/// </summary>
public sealed record OrderExploreTotals(
    int TotalCount,
    decimal TotalAmount,
    int DeliveredCount,
    int CancelledCount,
    int ReturnedCount);
