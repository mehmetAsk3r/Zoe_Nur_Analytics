using System.Data;
using ZoeNurAnalytics.Entity.Orders;

namespace ZoeNurAnalytics.DataAccess.Repositories;

public sealed class OrderRepository : IOrderRepository
{
    private const string SearchProcedure = "dbo.usp_SearchOrders";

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
}
