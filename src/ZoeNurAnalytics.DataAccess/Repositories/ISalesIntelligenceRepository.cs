using ZoeNurAnalytics.Entity.SalesIntelligence;

namespace ZoeNurAnalytics.DataAccess.Repositories;

public interface ISalesIntelligenceRepository
{
    /// <summary><c>dbo.usp_GetTopCategories</c>: en fazla 10 satır, SQL'de sıralı (Revenue DESC, CategoryId).</summary>
    Task<IReadOnlyList<TopCategoryDto>> GetTopCategoriesAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken);

    /// <summary><c>dbo.usp_GetRepeatCustomerRate</c>: tek satır.</summary>
    Task<RepeatCustomerRateDto> GetRepeatCustomerRateAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken);

    /// <summary><c>dbo.usp_GetTopCustomers</c>: en fazla 20 satır, SQL'de sıralı (Revenue DESC, CustomerId).</summary>
    Task<IReadOnlyList<TopCustomerDto>> GetTopCustomersAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken);

    /// <summary><c>dbo.usp_GetCategoryMonthlySales</c>: ilk 5 kategorinin ayları, SQL'de sıralı (CategoryRank, Year, Month).</summary>
    Task<IReadOnlyList<CategoryMonthlySalesDto>> GetCategoryMonthlySalesAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken);
}
