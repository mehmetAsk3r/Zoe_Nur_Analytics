using System.Data;
using System.Runtime.CompilerServices;
using Dapper;
using ZoeNurAnalytics.Entity.Orders;

namespace ZoeNurAnalytics.DataAccess.Repositories;

public sealed class OrderRepository : IOrderRepository
{
    private const string SearchProcedure = "dbo.usp_SearchOrders";
    private const string ExploreProcedure = "dbo.usp_ExploreOrders";
    private const string ExploreSummaryProcedure = "dbo.usp_ExploreOrdersSummary";
    private const string DetailProcedure = "dbo.usp_GetOrderDetail";
    private const string ExportProcedure = "dbo.usp_ExportOrders";

    private readonly StoredProcedureRunner _runner;

    public OrderRepository(StoredProcedureRunner runner) => _runner = runner;

    public async Task<IReadOnlyList<OrderListItemDto>> SearchAsync(
        DateOnly startDate,
        DateOnly endDate,
        byte cityId,
        OrderStatus status,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken)
    {
        // Tipler SP imzasıyla birebir: tinyint → Byte, int → Int32 (örtük dönüşüm yok).
        var parameters = StoredProcedureRunner.DateRange(startDate, endDate);
        parameters.Add("@CityId", cityId, DbType.Byte, ParameterDirection.Input);
        parameters.Add("@Status", (byte)status, DbType.Byte, ParameterDirection.Input);
        parameters.Add("@PageNumber", pageNumber, DbType.Int32, ParameterDirection.Input);
        parameters.Add("@PageSize", pageSize, DbType.Int32, ParameterDirection.Input);

        var rows = await _runner.QueryAsync<OrderRow>(SearchProcedure, parameters, cancellationToken);

        var items = new List<OrderListItemDto>(rows.Count);
        foreach (var row in rows)
        {
            items.Add(new OrderListItemDto(
                row.OrderId,
                row.OrderNo,
                row.CustomerName,
                row.CityName,
                row.OrderDate,
                RowValue.Required(row.TotalAmount, nameof(row.TotalAmount)),
                RowValue.ToEnum<PaymentMethod>(row.PaymentMethod, nameof(row.PaymentMethod)),
                RowValue.ToEnum<OrderStatus>(row.Status, nameof(row.Status))));
        }

        return items;
    }

    public async Task<IReadOnlyList<OrderExploreItemDto>> ExploreAsync(
        OrderExploreCriteria criteria,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var parameters = FilterParameters(criteria);
        AddSort(parameters, criteria);
        parameters.Add("@PageNumber", pageNumber, DbType.Int32, ParameterDirection.Input);
        parameters.Add("@PageSize", pageSize, DbType.Int32, ParameterDirection.Input);

        var rows = await _runner.QueryAsync<ExploreRow>(ExploreProcedure, parameters, cancellationToken);

        var items = new List<OrderExploreItemDto>(rows.Count);
        foreach (var row in rows)
        {
            items.Add(new OrderExploreItemDto(
                row.OrderId,
                row.OrderNo,
                row.CustomerId,
                row.CustomerNo,
                row.CustomerName,
                row.CustomerEmail,
                RowValue.ToEnum<CustomerSegment>(row.CustomerSegment, nameof(row.CustomerSegment)),
                row.CityId,
                row.CityName,
                row.OrderDate,
                RowValue.Required(row.TotalAmount, nameof(row.TotalAmount)),
                RowValue.ToEnum<PaymentMethod>(row.PaymentMethod, nameof(row.PaymentMethod)),
                RowValue.ToEnum<OrderStatus>(row.Status, nameof(row.Status))));
        }

        return items;
    }

    public async Task<OrderExploreTotals> GetExploreTotalsAsync(OrderExploreCriteria criteria, CancellationToken cancellationToken)
    {
        var row = await _runner.QuerySingleAsync<TotalsRow>(ExploreSummaryProcedure, FilterParameters(criteria), cancellationToken);

        // Boş kümede SUM(CASE…) NULL döner (COUNT 0); sayılar 0'a, tutar toplamı SQL'de ISNULL ile 0'a iner.
        return new OrderExploreTotals(
            row.TotalCount,
            RowValue.Required(row.TotalAmount, nameof(row.TotalAmount)),
            row.DeliveredCount ?? 0,
            row.CancelledCount ?? 0,
            row.ReturnedCount ?? 0);
    }

    public Task<OrderDetailDto?> GetDetailAsync(int orderId, CancellationToken cancellationToken)
    {
        var parameters = new DynamicParameters();
        parameters.Add("@OrderId", orderId, DbType.Int32, ParameterDirection.Input);

        return _runner.QueryMultipleAsync(DetailProcedure, parameters, async grid =>
        {
            var header = await grid.ReadSingleOrDefaultAsync<DetailHeaderRow>();
            var lines = (await grid.ReadAsync<DetailLineRow>()).AsList();
            return header is null ? null : ToDetail(header, lines);
        }, cancellationToken);
    }

    public async IAsyncEnumerable<OrderExportRowDto> ExportAsync(
        OrderExploreCriteria criteria,
        int maxRows,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var parameters = FilterParameters(criteria);
        AddSort(parameters, criteria);
        parameters.Add("@MaxRows", maxRows, DbType.Int32, ParameterDirection.Input);

        await foreach (var row in _runner.StreamAsync<ExportRow>(ExportProcedure, parameters, cancellationToken))
        {
            yield return new OrderExportRowDto(
                row.OrderNo,
                row.OrderDate,
                row.CustomerNo,
                row.CustomerName,
                RowValue.ToEnum<CustomerSegment>(row.CustomerSegment, nameof(row.CustomerSegment)),
                row.CityId,
                row.CityName,
                RowValue.ToEnum<OrderStatus>(row.Status, nameof(row.Status)),
                RowValue.ToEnum<PaymentMethod>(row.PaymentMethod, nameof(row.PaymentMethod)),
                RowValue.ToEnum<PaymentStatus>(row.PaymentStatus, nameof(row.PaymentStatus)),
                row.Subtotal,
                row.DiscountAmount,
                row.ShippingFee,
                RowValue.Required(row.TotalAmount, nameof(row.TotalAmount)));
        }
    }

    /// <summary>
    /// Ortak filtre parametreleri — tipler SP imzasıyla birebir: varchar → AnsiString (DbString IsAnsi),
    /// nvarchar → String, tinyint → Byte, decimal(18,2) → Decimal(18,2). Kullanıcı metni yalnız PARAMETRE olarak gider.
    /// </summary>
    private static DynamicParameters FilterParameters(OrderExploreCriteria criteria)
    {
        var parameters = StoredProcedureRunner.DateRange(criteria.StartDate, criteria.EndDate);
        parameters.Add("@CityId", criteria.CityId, DbType.Byte, ParameterDirection.Input);
        parameters.Add("@Status", criteria.Status is { } status ? (byte)status : null, DbType.Byte, ParameterDirection.Input);
        AddText(parameters, "@OrderNo", criteria.OrderNoPrefix, isAnsi: true, length: 15);
        AddText(parameters, "@CustomerNo", criteria.CustomerNoPrefix, isAnsi: true, length: 11);
        AddText(parameters, "@CustomerName", criteria.CustomerName, isAnsi: false, length: 100);
        parameters.Add("@MinAmount", criteria.MinAmount, DbType.Decimal, ParameterDirection.Input, precision: 18, scale: 2);
        parameters.Add("@MaxAmount", criteria.MaxAmount, DbType.Decimal, ParameterDirection.Input, precision: 18, scale: 2);
        return parameters;
    }

    private static void AddSort(DynamicParameters parameters, OrderExploreCriteria criteria)
    {
        // Beyaz liste: kolon adı değil sayı kodu (SP 1–4 dışını 50720 ile reddeder).
        parameters.Add("@SortBy", (byte)criteria.SortBy, DbType.Byte, ParameterDirection.Input);
        parameters.Add("@SortDesc", criteria.SortDir == SortDirection.Desc, DbType.Boolean, ParameterDirection.Input);
    }

    /// <summary>Metin parametresi: değer varsa DbString (varchar → IsAnsi), yoksa NULL yine AYNI tip ve uzunlukla.</summary>
    private static void AddText(DynamicParameters parameters, string name, string? value, bool isAnsi, int length)
    {
        if (value is null)
        {
            parameters.Add(name, null, isAnsi ? DbType.AnsiString : DbType.String, ParameterDirection.Input, length);
            return;
        }

        parameters.Add(name, new DbString { Value = value, IsAnsi = isAnsi, IsFixedLength = false, Length = length });
    }

    private static OrderDetailDto ToDetail(DetailHeaderRow h, List<DetailLineRow> lines)
    {
        var detailLines = new List<OrderLineDto>(lines.Count);
        foreach (var line in lines)
        {
            detailLines.Add(new OrderLineDto(
                line.LineNumber,
                line.ProductId,
                line.Sku,
                line.ProductName,
                line.CategoryName,
                line.Quantity,
                line.UnitPrice,
                RowValue.Required(line.LineTotal, nameof(line.LineTotal))));
        }

        // LEFT JOIN Payments: ödeme kaydı yoksa üç ödeme kolonu birden NULL'dır.
        OrderPaymentDto? payment = h.PaymentMethod is { } method
            ? new OrderPaymentDto(
                RowValue.ToEnum<PaymentMethod>(method, nameof(h.PaymentMethod)),
                RowValue.ToEnum<PaymentStatus>(RowValue.Required(h.PaymentStatus, nameof(h.PaymentStatus)), nameof(h.PaymentStatus)),
                RowValue.Required(h.PaymentAmount, nameof(h.PaymentAmount)),
                h.PaidAt,
                h.RefundedAt)
            : null;

        return new OrderDetailDto(
            h.OrderId,
            h.OrderNo,
            h.OrderDate,
            RowValue.ToEnum<OrderStatus>(h.Status, nameof(h.Status)),
            h.ShippedAt,
            h.DeliveredAt,
            h.Subtotal,
            h.DiscountAmount,
            h.ShippingFee,
            RowValue.Required(h.TotalAmount, nameof(h.TotalAmount)),
            h.ShipAddressLine,
            h.ShipCityId,
            h.ShipCityName,
            h.ShipRegion,
            h.CustomerId,
            h.CustomerNo,
            h.CustomerName,
            h.CustomerEmail,
            RowValue.ToEnum<CustomerSegment>(h.CustomerSegment, nameof(h.CustomerSegment)),
            payment,
            detailLines);
    }

    private sealed class OrderRow
    {
        public int OrderId { get; set; }
        public string OrderNo { get; set; } = "";
        public string CustomerName { get; set; } = "";
        public string CityName { get; set; } = "";
        public DateTime OrderDate { get; set; }
        public decimal? TotalAmount { get; set; }   // hesaplanan kolon → metadata nullable
        public byte PaymentMethod { get; set; }
        public byte Status { get; set; }
    }

    private sealed class ExploreRow
    {
        public int OrderId { get; set; }
        public string OrderNo { get; set; } = "";
        public int CustomerId { get; set; }
        public string CustomerNo { get; set; } = "";
        public string CustomerName { get; set; } = "";
        public string CustomerEmail { get; set; } = "";
        public byte CustomerSegment { get; set; }
        public byte CityId { get; set; }
        public string CityName { get; set; } = "";
        public DateTime OrderDate { get; set; }
        public decimal? TotalAmount { get; set; }
        public byte PaymentMethod { get; set; }
        public byte Status { get; set; }
    }

    private sealed class TotalsRow
    {
        public int TotalCount { get; set; }
        public decimal? TotalAmount { get; set; }
        public int? DeliveredCount { get; set; }
        public int? CancelledCount { get; set; }
        public int? ReturnedCount { get; set; }
    }

    private sealed class DetailHeaderRow
    {
        public int OrderId { get; set; }
        public string OrderNo { get; set; } = "";
        public DateTime OrderDate { get; set; }
        public byte Status { get; set; }
        public DateTime? ShippedAt { get; set; }
        public DateTime? DeliveredAt { get; set; }
        public decimal Subtotal { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal ShippingFee { get; set; }
        public decimal? TotalAmount { get; set; }
        public string ShipAddressLine { get; set; } = "";
        public byte ShipCityId { get; set; }
        public string ShipCityName { get; set; } = "";
        public string ShipRegion { get; set; } = "";
        public int CustomerId { get; set; }
        public string CustomerNo { get; set; } = "";
        public string CustomerName { get; set; } = "";
        public string CustomerEmail { get; set; } = "";
        public byte CustomerSegment { get; set; }
        public byte? PaymentMethod { get; set; }
        public byte? PaymentStatus { get; set; }
        public decimal? PaymentAmount { get; set; }
        public DateTime? PaidAt { get; set; }
        public DateTime? RefundedAt { get; set; }
    }

    private sealed class DetailLineRow
    {
        public byte LineNumber { get; set; }
        public int ProductId { get; set; }
        public string Sku { get; set; } = "";
        public string ProductName { get; set; } = "";
        public string CategoryName { get; set; } = "";
        public short Quantity { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal? LineTotal { get; set; }
    }

    private sealed class ExportRow
    {
        public string OrderNo { get; set; } = "";
        public DateTime OrderDate { get; set; }
        public string CustomerNo { get; set; } = "";
        public string CustomerName { get; set; } = "";
        public byte CustomerSegment { get; set; }
        public byte CityId { get; set; }
        public string CityName { get; set; } = "";
        public byte Status { get; set; }
        public byte PaymentMethod { get; set; }
        public byte PaymentStatus { get; set; }
        public decimal Subtotal { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal ShippingFee { get; set; }
        public decimal? TotalAmount { get; set; }
    }
}
