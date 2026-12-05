using ZoeNurAnalytics.Business.Export;
using ZoeNurAnalytics.Business.Validation;
using ZoeNurAnalytics.Entity.Common;
using ZoeNurAnalytics.Entity.Orders;

namespace ZoeNurAnalytics.Business.Services;

public interface IOrderService
{
    /// <exception cref="RequestValidationException">Tarih, il, durum veya sayfalama geçersiz.</exception>
    Task<PagedResult<OrderListItemDto>> SearchAsync(OrderSearchRequest request, CancellationToken cancellationToken);

    /// <summary>F8 Order Explorer: sayfa + toplam kayıt/sayfa sayısı + filtrenin özeti (R11 dahil).</summary>
    /// <exception cref="RequestValidationException">Filtre, arama, tutar, sıralama veya sayfalama geçersiz.</exception>
    Task<OrderExplorePage> ExploreAsync(OrderExploreRequest request, CancellationToken cancellationToken);

    /// <summary>F8 sipariş ayrıntısı; sipariş yoksa <c>null</c>.</summary>
    /// <exception cref="RequestValidationException">Sipariş kimliği 1'den küçük.</exception>
    Task<OrderDetailDto?> GetDetailAsync(int orderId, CancellationToken cancellationToken);

    /// <summary>
    /// F8 CSV: doğrular, SQL'i çalıştırır ve ilk satırı okur (hatalar burada görülür); yazma çağırana kalır.
    /// Dönen nesne <c>await using</c> ile bırakılmalıdır.
    /// </summary>
    /// <exception cref="RequestValidationException">Filtre, arama, tutar veya sıralama geçersiz.</exception>
    Task<OrderCsvExport> PrepareExportAsync(OrderExploreFilter filter, CancellationToken cancellationToken);
}
