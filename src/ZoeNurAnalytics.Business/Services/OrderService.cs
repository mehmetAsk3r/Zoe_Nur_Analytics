using Microsoft.Extensions.Logging;
using ZoeNurAnalytics.Business.Export;
using ZoeNurAnalytics.Business.Validation;
using ZoeNurAnalytics.DataAccess.Repositories;
using ZoeNurAnalytics.Entity.Common;
using ZoeNurAnalytics.Entity.Orders;

namespace ZoeNurAnalytics.Business.Services;

public sealed class OrderService : IOrderService
{
    private readonly IOrderRepository _repository;
    private readonly ILogger<OrderService> _logger;

    public OrderService(IOrderRepository repository, ILogger<OrderService> logger)
    {
        _repository = repository;
        _logger = logger;
    }

    public async Task<PagedResult<OrderListItemDto>> SearchAsync(OrderSearchRequest request, CancellationToken cancellationToken)
    {
        var search = AnalyticsRequestValidator.ValidateOrderSearch(request);

        var items = await StoredProcedureErrorTranslator.RunAsync(
            () => _repository.SearchAsync(
                search.StartDate, search.EndDate, search.CityId, search.Status,
                search.PageNumber, search.PageSize, cancellationToken),
            _logger, nameof(SearchAsync));

        // SQL sayfadan fazla satır döndürmemeli; döndürürse sözleşme bozulmuştur, kırpıp gizlemek yerine hata ver.
        if (items.Count > search.PageSize)
        {
            throw new InvalidDataException("Sayfa boyutundan fazla satır döndü.");
        }

        return new PagedResult<OrderListItemDto>(items, search.PageNumber, search.PageSize);
    }

    public async Task<OrderExplorePage> ExploreAsync(OrderExploreRequest request, CancellationToken cancellationToken)
    {
        var explore = OrderExploreValidator.ValidateExplore(request);

        // Sayfa ve toplamlar birbirinden bağımsız iki SP; ayrı bağlantılarda AYNI ANDA çalışır (bekleme = en yavaşı, toplamı değil).
        var pageTask = StoredProcedureErrorTranslator.RunAsync(
            () => _repository.ExploreAsync(explore.Criteria, explore.PageNumber, explore.PageSize, cancellationToken),
            _logger, nameof(ExploreAsync));
        var totalsTask = StoredProcedureErrorTranslator.RunAsync(
            () => _repository.GetExploreTotalsAsync(explore.Criteria, cancellationToken),
            _logger, nameof(ExploreAsync));

        // await WhenAll ikisi de bitene kadar bekler ve ilk hatayı OLDUĞU GİBİ (AggregateException değil, çevrilmiş tip) fırlatır.
        await Task.WhenAll(pageTask, totalsTask);

        var items = pageTask.Result;
        var totals = totalsTask.Result;

        if (items.Count > explore.PageSize)
        {
            throw new InvalidDataException("Sayfa boyutundan fazla satır döndü.");
        }

        return new OrderExplorePage(
            items,
            explore.PageNumber,
            explore.PageSize,
            totals.TotalCount,
            TotalPages(totals.TotalCount, explore.PageSize),
            Summarize(totals));
    }

    public async Task<OrderDetailDto?> GetDetailAsync(int orderId, CancellationToken cancellationToken)
    {
        OrderExploreValidator.ValidateOrderId(orderId);

        return await StoredProcedureErrorTranslator.RunAsync(
            () => _repository.GetDetailAsync(orderId, cancellationToken),
            _logger, nameof(GetDetailAsync));
    }

    public async Task<OrderCsvExport> PrepareExportAsync(OrderExploreFilter filter, CancellationToken cancellationToken)
    {
        var criteria = OrderExploreValidator.ValidateFilter(filter);

        var rows = _repository
            .ExportAsync(criteria, ValidationLimits.MaxExportRows, cancellationToken)
            .GetAsyncEnumerator(cancellationToken);
        try
        {
            // İlk satırı ŞİMDİ oku: SP reddi, bağlantı yokluğu ve zaman aşımı yanıt başlamadan görülsün.
            var hasFirst = await StoredProcedureErrorTranslator.RunAsync(
                () => rows.MoveNextAsync().AsTask(), _logger, nameof(PrepareExportAsync));
            return new OrderCsvExport(rows, hasFirst, OrderCsvFormat.FileName(criteria.StartDate, criteria.EndDate), _logger);
        }
        catch
        {
            await rows.DisposeAsync();
            throw;
        }
    }

    /// <summary>⌈count ÷ size⌉; boş kümede 0.</summary>
    internal static int TotalPages(int totalCount, int pageSize) =>
        totalCount == 0 ? 0 : (int)((totalCount + (long)pageSize - 1) / pageSize);

    /// <summary>
    /// Özet kartları. Ortalama = Σ Tutar ÷ adet (2 hane); R11 Başarılı Tamamlanma Oranı = Teslim ÷ (Teslim + İade + İptal),
    /// yüzde, 1 hane; Hazırlanıyor/Kargoda paydada yok. Payda 0 → null (arayüz "—"). Yuvarlama yarıyı yukarı (AwayFromZero).
    /// </summary>
    internal static OrderExploreSummaryDto Summarize(OrderExploreTotals totals)
    {
        decimal? average = totals.TotalCount == 0
            ? null
            : decimal.Round(totals.TotalAmount / totals.TotalCount, 2, MidpointRounding.AwayFromZero);

        var settled = totals.DeliveredCount + totals.ReturnedCount + totals.CancelledCount;
        decimal? completion = settled == 0
            ? null
            : decimal.Round(totals.DeliveredCount * 100m / settled, 1, MidpointRounding.AwayFromZero);

        return new OrderExploreSummaryDto(
            totals.TotalCount,
            totals.TotalAmount,
            average,
            totals.DeliveredCount,
            totals.CancelledCount,
            totals.ReturnedCount,
            completion);
    }
}
