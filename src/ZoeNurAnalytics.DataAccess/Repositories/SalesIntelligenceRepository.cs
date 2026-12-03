using ZoeNurAnalytics.Entity.SalesIntelligence;

namespace ZoeNurAnalytics.DataAccess.Repositories;

public sealed class SalesIntelligenceRepository : ISalesIntelligenceRepository
{
    private const string TopCategoriesProcedure = "dbo.usp_GetTopCategories";
    private const string RepeatCustomerRateProcedure = "dbo.usp_GetRepeatCustomerRate";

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
