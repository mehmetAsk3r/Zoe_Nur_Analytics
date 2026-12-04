using ZoeNurAnalytics.DataAccess.Repositories;
using ZoeNurAnalytics.Entity.Dashboard;
using ZoeNurAnalytics.Entity.Orders;
using ZoeNurAnalytics.Entity.SalesIntelligence;

namespace ZoeNurAnalytics.Tests.Business;

/// <summary>
/// Elle yazılmış test çiftleri (mock kütüphanesi eklenmedi). Her çağrının argümanlarını ve
/// CancellationToken'ını kaydeder; istenirse hata fırlatır.
/// </summary>
internal sealed class FakeDashboardRepository : IDashboardRepository
{
    public int Calls { get; private set; }
    public (DateOnly Start, DateOnly End)? LastRange { get; private set; }
    public CancellationToken LastToken { get; private set; }
    public Exception? ThrowOnCall { get; init; }
    public DashboardKpiDto Result { get; init; } = new(10, 1000m, 5, 8, 125m);

    public Task<DashboardKpiDto> GetKpisAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken)
    {
        Calls++;
        LastRange = (startDate, endDate);
        LastToken = cancellationToken;
        return ThrowOnCall is null ? Task.FromResult(Result) : Task.FromException<DashboardKpiDto>(ThrowOnCall);
    }

    // F7 — Genel Bakış uçları. Hepsi aynı sayaç/aralık/belirteç kaydını kullanır.
    public DataCoverageDto Coverage { get; init; } = new(new DateOnly(2023, 12, 1), new DateOnly(2026, 11, 30), 2_000_000);
    public IReadOnlyList<MonthlySalesDto> MonthlyRows { get; init; } = [];
    public IReadOnlyList<TopCityDto> CityRows { get; init; } = [];
    public IReadOnlyList<OrderStatusShareDto> StatusRows { get; init; } = [];
    public IReadOnlyList<TopProductDto> ProductRows { get; init; } = [];

    public Task<DataCoverageDto> GetDataCoverageAsync(CancellationToken cancellationToken)
    {
        Calls++;
        LastToken = cancellationToken;
        return ThrowOnCall is null ? Task.FromResult(Coverage) : Task.FromException<DataCoverageDto>(ThrowOnCall);
    }

    public Task<IReadOnlyList<MonthlySalesDto>> GetMonthlySalesAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken)
        => Record(startDate, endDate, cancellationToken, MonthlyRows);

    public Task<IReadOnlyList<TopCityDto>> GetTopCitiesAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken)
        => Record(startDate, endDate, cancellationToken, CityRows);

    public Task<IReadOnlyList<OrderStatusShareDto>> GetOrderStatusDistributionAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken)
        => Record(startDate, endDate, cancellationToken, StatusRows);

    public Task<IReadOnlyList<TopProductDto>> GetTopProductsAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken)
        => Record(startDate, endDate, cancellationToken, ProductRows);

    private Task<IReadOnlyList<T>> Record<T>(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken, IReadOnlyList<T> rows)
    {
        Calls++;
        LastRange = (startDate, endDate);
        LastToken = cancellationToken;
        return ThrowOnCall is null ? Task.FromResult(rows) : Task.FromException<IReadOnlyList<T>>(ThrowOnCall);
    }
}

internal sealed class FakeOrderRepository : IOrderRepository
{
    public int Calls { get; private set; }
    public (DateOnly Start, DateOnly End, byte CityId, OrderStatus Status, int PageNumber, int PageSize)? LastArgs { get; private set; }
    public CancellationToken LastToken { get; private set; }
    public Exception? ThrowOnCall { get; init; }
    public int RowsToReturn { get; init; } = 2;

    public Task<IReadOnlyList<OrderListItemDto>> SearchAsync(
        DateOnly startDate, DateOnly endDate, byte cityId, OrderStatus status, int pageNumber, int pageSize,
        CancellationToken cancellationToken)
    {
        Calls++;
        LastArgs = (startDate, endDate, cityId, status, pageNumber, pageSize);
        LastToken = cancellationToken;
        if (ThrowOnCall is not null)
        {
            return Task.FromException<IReadOnlyList<OrderListItemDto>>(ThrowOnCall);
        }

        IReadOnlyList<OrderListItemDto> rows = Enumerable.Range(1, RowsToReturn)
            .Select(i => new OrderListItemDto(i, $"ZN-2025-{i:0000000}", "Müşteri", "İstanbul",
                new DateTime(2025, 6, 1), 100m, PaymentMethod.CreditCard, status))
            .ToList();
        return Task.FromResult(rows);
    }
}

internal sealed class FakeSalesIntelligenceRepository : ISalesIntelligenceRepository
{
    public int Calls { get; private set; }
    public (DateOnly Start, DateOnly End)? LastRange { get; private set; }
    public CancellationToken LastToken { get; private set; }
    public int CategoriesToReturn { get; init; } = 3;

    public Task<IReadOnlyList<TopCategoryDto>> GetTopCategoriesAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken)
    {
        Record(startDate, endDate, cancellationToken);
        IReadOnlyList<TopCategoryDto> rows = Enumerable.Range(1, CategoriesToReturn)
            .Select(i => new TopCategoryDto((short)i, $"Kategori {i}", 100m * i, i, i))
            .ToList();
        return Task.FromResult(rows);
    }

    public Task<RepeatCustomerRateDto> GetRepeatCustomerRateAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken)
    {
        Record(startDate, endDate, cancellationToken);
        return Task.FromResult(new RepeatCustomerRateDto(100, 40, 40.00m));
    }

    private void Record(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken)
    {
        Calls++;
        LastRange = (startDate, endDate);
        LastToken = cancellationToken;
    }
}
