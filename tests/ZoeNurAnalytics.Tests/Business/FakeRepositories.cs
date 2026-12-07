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
    /// <summary>F9-A dönem karşılaştırması: başlangıç gününe göre farklı KPI (null → <see cref="Result"/>).</summary>
    public Func<DateOnly, DashboardKpiDto?>? KpisFor { get; init; }

    public Task<DashboardKpiDto> GetKpisAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken)
    {
        Calls++;
        LastRange = (startDate, endDate);
        LastToken = cancellationToken;
        return ThrowOnCall is null ? Task.FromResult(KpisFor?.Invoke(startDate) ?? Result) : Task.FromException<DashboardKpiDto>(ThrowOnCall);
    }

    // F7 — Genel Bakış uçları. Hepsi aynı sayaç/aralık/belirteç kaydını kullanır.
    public DataCoverageDto Coverage { get; init; } = new(new DateOnly(2023, 12, 1), new DateOnly(2026, 11, 30), 2_000_000);
    public IReadOnlyList<MonthlySalesDto> MonthlyRows { get; init; } = [];
    public IReadOnlyList<TopCityDto> CityRows { get; init; } = [];
    public IReadOnlyList<OrderStatusShareDto> StatusRows { get; init; } = [];
    public IReadOnlyList<TopProductDto> ProductRows { get; init; } = [];
    public IReadOnlyList<TopProductByUnitsDto> ProductByUnitsRows { get; init; } = [];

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

    public Task<IReadOnlyList<TopProductByUnitsDto>> GetTopProductsByUnitsAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken)
        => Record(startDate, endDate, cancellationToken, ProductByUnitsRows);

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

    // ---------- F8 Order Explorer ----------

    public OrderExploreCriteria? LastCriteria { get; private set; }
    public (int PageNumber, int PageSize)? LastPage { get; private set; }
    public int ExploreCalls { get; private set; }
    public int TotalsCalls { get; private set; }
    public int ExportMaxRows { get; private set; }
    public bool ExportDisposed { get; private set; }
    public Exception? ThrowOnExplore { get; init; }
    public Exception? ThrowOnTotals { get; init; }
    public Exception? ThrowOnExportStart { get; init; }
    public int ExploreRows { get; init; } = 3;
    public OrderExploreTotals Totals { get; init; } = new(3, 600.00m, 1, 1, 0);
    public OrderDetailDto? Detail { get; init; }
    public int ExportRows { get; init; } = 2;
    /// <summary>F8.2-B: <see cref="ExportRows"/> satır yazıldıktan SONRA atılır (akış başlamışken bağlantı/okuma hatası).</summary>
    public Exception? ThrowAfterExportRows { get; init; }

    public Task<IReadOnlyList<OrderExploreItemDto>> ExploreAsync(OrderExploreCriteria criteria, int pageNumber, int pageSize, CancellationToken cancellationToken)
    {
        ExploreCalls++;
        LastCriteria = criteria;
        LastPage = (pageNumber, pageSize);
        LastToken = cancellationToken;
        if (ThrowOnExplore is not null)
        {
            return Task.FromException<IReadOnlyList<OrderExploreItemDto>>(ThrowOnExplore);
        }
        IReadOnlyList<OrderExploreItemDto> rows = Enumerable.Range(1, ExploreRows)
            .Select(i => new OrderExploreItemDto(i, $"ZN-2025-{i:0000000}", 10 + i, $"CUST-{i:000000}", "Müşteri", "m@example.com",
                CustomerSegment.Individual, 34, "İstanbul", new DateTime(2025, 6, 1), 200m, PaymentMethod.CreditCard, OrderStatus.Delivered))
            .ToList();
        return Task.FromResult(rows);
    }

    public Task<OrderExploreTotals> GetExploreTotalsAsync(OrderExploreCriteria criteria, CancellationToken cancellationToken)
    {
        TotalsCalls++;
        return ThrowOnTotals is null ? Task.FromResult(Totals) : Task.FromException<OrderExploreTotals>(ThrowOnTotals);
    }

    public Task<OrderDetailDto?> GetDetailAsync(int orderId, CancellationToken cancellationToken)
    {
        Calls++;
        LastToken = cancellationToken;
        return ThrowOnCall is null ? Task.FromResult(Detail) : Task.FromException<OrderDetailDto?>(ThrowOnCall);
    }

    public async IAsyncEnumerable<OrderExportRowDto> ExportAsync(OrderExploreCriteria criteria, int maxRows,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
    {
        LastCriteria = criteria;
        ExportMaxRows = maxRows;
        try
        {
            await Task.Yield();
            if (ThrowOnExportStart is not null)
            {
                throw ThrowOnExportStart;
            }
            for (var i = 1; i <= ExportRows; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                yield return new OrderExportRowDto($"ZN-2025-{i:0000000}", new DateTime(2025, 6, 1, 10, 0, 0), $"CUST-{i:000000}", "=Müşteri; \"A\"",
                    CustomerSegment.Corporate, 34, "İstanbul", OrderStatus.Delivered, PaymentMethod.BankTransfer, PaymentStatus.Captured,
                    1234.5m, 0m, 49.99m, 1284.49m);
            }
            if (ThrowAfterExportRows is not null)
            {
                throw ThrowAfterExportRows;
            }
        }
        finally
        {
            ExportDisposed = true;
        }
    }
}

internal sealed class FakeSalesIntelligenceRepository : ISalesIntelligenceRepository
{
    public int Calls { get; private set; }
    public (DateOnly Start, DateOnly End)? LastRange { get; private set; }
    public CancellationToken LastToken { get; private set; }
    public int CategoriesToReturn { get; init; } = 3;
    /// <summary>Her çağrının aralığı (paralel çağrılarda sıra garanti değil).</summary>
    public List<(DateOnly Start, DateOnly End)> Ranges { get; } = [];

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
        return Task.FromResult(RepeatFor?.Invoke(startDate) ?? new RepeatCustomerRateDto(100, 40, 40.00m));
    }

    // ---------- F9-A ----------

    /// <summary>Dönem karşılaştırması için: başlangıç gününe göre farklı oran (null → varsayılan 100 / 40 / %40).</summary>
    public Func<DateOnly, RepeatCustomerRateDto?>? RepeatFor { get; init; }
    public Exception? ThrowOnCall { get; init; }
    public int CustomersToReturn { get; init; } = 2;
    public IReadOnlyList<CategoryMonthlySalesDto> CategoryMonthRows { get; init; } = [];

    public Task<IReadOnlyList<TopCustomerDto>> GetTopCustomersAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken)
    {
        Record(startDate, endDate, cancellationToken);
        if (ThrowOnCall is not null)
        {
            return Task.FromException<IReadOnlyList<TopCustomerDto>>(ThrowOnCall);
        }
        IReadOnlyList<TopCustomerDto> rows = Enumerable.Range(1, CustomersToReturn)
            .Select(i => new TopCustomerDto(i, $"CUST-{i:000000}", $"Müşteri {i}", CustomerSegment.Corporate, 34, "İstanbul",
                1000m * (CustomersToReturn - i + 1), 2, 500m * (CustomersToReturn - i + 1), 1.50m, new DateOnly(2025, 12, 1)))
            .ToList();
        return Task.FromResult(rows);
    }

    public Task<IReadOnlyList<CategoryMonthlySalesDto>> GetCategoryMonthlySalesAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken)
    {
        Record(startDate, endDate, cancellationToken);
        return ThrowOnCall is null
            ? Task.FromResult(CategoryMonthRows)
            : Task.FromException<IReadOnlyList<CategoryMonthlySalesDto>>(ThrowOnCall);
    }

    private void Record(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken)
    {
        lock (Ranges)
        {
            Ranges.Add((startDate, endDate));
            Calls++;
        }
        LastRange = (startDate, endDate);
        LastToken = cancellationToken;
    }
}
