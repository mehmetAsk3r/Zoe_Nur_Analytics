using ZoeNurAnalytics.Entity.Orders;
using ZoeNurAnalytics.Entity.SalesIntelligence;

namespace ZoeNurAnalytics.DataAccess.Repositories;

public sealed class SalesIntelligenceRepository : ISalesIntelligenceRepository
{
    private const string TopCategoriesProcedure = "dbo.usp_GetTopCategories";
    private const string RepeatCustomerRateProcedure = "dbo.usp_GetRepeatCustomerRate";
    private const string TopCustomersProcedure = "dbo.usp_GetTopCustomers";
    private const string CategoryMonthlySalesProcedure = "dbo.usp_GetCategoryMonthlySales";

    private readonly StoredProcedureRunner _runner;

    public SalesIntelligenceRepository(StoredProcedureRunner runner) => _runner = runner;

    public async Task<IReadOnlyList<TopCategoryDto>> GetTopCategoriesAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken)
    {
        var rows = await _runner.QueryAsync<CategoryRow>(
            TopCategoriesProcedure, StoredProcedureRunner.DateRange(startDate, endDate), cancellationToken);

        // Grup içi toplamlar boş olamaz (grup en az bir satırdan oluşur); metadata nullable dese de NULL veri hatasıdır.
        var items = new List<TopCategoryDto>(rows.Count);
        foreach (var row in rows)
        {
            items.Add(new TopCategoryDto(
                row.CategoryId,
                row.CategoryName,
                RowValue.Required(row.Revenue, nameof(row.Revenue)),
                RowValue.Required(row.UnitsSold, nameof(row.UnitsSold)),
                RowValue.Required(row.OrderCount, nameof(row.OrderCount))));
        }

        return items;
    }

    public async Task<RepeatCustomerRateDto> GetRepeatCustomerRateAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken)
    {
        var row = await _runner.QuerySingleAsync<RepeatRow>(
            RepeatCustomerRateProcedure, StoredProcedureRunner.DateRange(startDate, endDate), cancellationToken);

        // Satın alan müşteri yoksa: sayılar 0, oran tanımsız (null).
        return new RepeatCustomerRateDto(
            row.PurchasingCustomers ?? 0,
            row.RepeatCustomers ?? 0,
            row.RepeatRatePct);
    }

    public async Task<IReadOnlyList<TopCustomerDto>> GetTopCustomersAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken)
    {
        var rows = await _runner.QueryAsync<CustomerRow>(
            TopCustomersProcedure, StoredProcedureRunner.DateRange(startDate, endDate), cancellationToken);

        // Toplamlar grup içinden (boş olamaz); pay penceresi payda > 0 iken hesaplanır (satır varsa ciro vardır).
        var items = new List<TopCustomerDto>(rows.Count);
        foreach (var row in rows)
        {
            items.Add(new TopCustomerDto(
                row.CustomerId,
                row.CustomerNo,
                row.CustomerName,
                RowValue.ToEnum<CustomerSegment>(row.Segment, nameof(row.Segment)),
                row.CityId,
                row.CityName,
                RowValue.Required(row.Revenue, nameof(row.Revenue)),
                RowValue.Required(row.OrderCount, nameof(row.OrderCount)),
                RowValue.Required(row.AverageBasket, nameof(row.AverageBasket)),
                RowValue.Required(row.RevenueSharePct, nameof(row.RevenueSharePct)),
                DateOnly.FromDateTime(RowValue.Required(row.LastOrderDate, nameof(row.LastOrderDate)))));
        }

        return items;
    }

    public async Task<IReadOnlyList<CategoryMonthlySalesDto>> GetCategoryMonthlySalesAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken)
    {
        var rows = await _runner.QueryAsync<CategoryMonthRow>(
            CategoryMonthlySalesProcedure, StoredProcedureRunner.DateRange(startDate, endDate), cancellationToken);

        var items = new List<CategoryMonthlySalesDto>(rows.Count);
        foreach (var row in rows)
        {
            items.Add(new CategoryMonthlySalesDto(
                RowValue.Required(row.Year, nameof(row.Year)),
                RowValue.Required(row.Month, nameof(row.Month)),
                row.CategoryId,
                row.CategoryName,
                RowValue.Required(row.Revenue, nameof(row.Revenue)),
                RowValue.Required(row.UnitsSold, nameof(row.UnitsSold)),
                RowValue.Required(row.CategoryRank, nameof(row.CategoryRank)),
                RowValue.Required(row.CategoryRevenue, nameof(row.CategoryRevenue)),
                RowValue.Required(row.CategoryRevenueSharePct, nameof(row.CategoryRevenueSharePct))));
        }

        return items;
    }

    private sealed class CustomerRow
    {
        public int CustomerId { get; set; }
        public string CustomerNo { get; set; } = "";
        public string CustomerName { get; set; } = "";
        public byte Segment { get; set; }
        public byte CityId { get; set; }
        public string CityName { get; set; } = "";
        public decimal? Revenue { get; set; }
        public int? OrderCount { get; set; }
        public decimal? AverageBasket { get; set; }
        public decimal? RevenueSharePct { get; set; }
        public DateTime? LastOrderDate { get; set; }
    }

    private sealed class CategoryMonthRow
    {
        public int? Year { get; set; }
        public int? Month { get; set; }
        public short CategoryId { get; set; }
        public string CategoryName { get; set; } = "";
        public decimal? Revenue { get; set; }
        public int? UnitsSold { get; set; }
        public int? CategoryRank { get; set; }
        public decimal? CategoryRevenue { get; set; }
        public decimal? CategoryRevenueSharePct { get; set; }
    }

    private sealed class CategoryRow
    {
        public short CategoryId { get; set; }
        public string CategoryName { get; set; } = "";
        public decimal? Revenue { get; set; }
        public int? UnitsSold { get; set; }
        public int? OrderCount { get; set; }
    }

    private sealed class RepeatRow
    {
        public int? PurchasingCustomers { get; set; }
        public int? RepeatCustomers { get; set; }
        public decimal? RepeatRatePct { get; set; }
    }
}
