using System.Text;
using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using ZoeNurAnalytics.Business.Export;
using ZoeNurAnalytics.Business.Services;
using ZoeNurAnalytics.Entity.Orders;
using ZoeNurAnalytics.WebUI.Models.Orders;

namespace ZoeNurAnalytics.Tests.Integration;

/// <summary>
/// F8 Order Explorer gerçek veritabanında (servis → Dapper → üç SP), BAĞIMSIZ referans sorgularıyla:
/// referans <c>ufn_FilterOrders</c>'ı ve anahtar penceresini (D107) KULLANMAZ; düz JOIN + ROW_NUMBER ile yazılmıştır.
/// Tarih sıralamasının referansı <c>OrderDate, OrderId</c>'dir → SP'nin OrderId sıralamasının (D108) eşdeğerliği de sınanır.
/// Yalnız OKUMA.
/// </summary>
[Collection(DatabaseCollection.Name)]
[Trait("Category", "Integration")]
public class OrderExplorerIntegrationTests
{
    private readonly DatabaseFixture _fixture;

    public OrderExplorerIntegrationTests(DatabaseFixture fixture) => _fixture = fixture;

    private async Task<T> Orders<T>(Func<IOrderService, Task<T>> call)
    {
        await using var scope = _fixture.Services.CreateAsyncScope();
        return await call(scope.ServiceProvider.GetRequiredService<IOrderService>());
    }

    private static OrderExploreRequest Request(OrderSortField sort, SortDirection dir, int page = 1, int size = 25,
        byte? city = null, OrderStatus? status = null, string? search = null, decimal? min = null, decimal? max = null,
        DateOnly? start = null, DateOnly? end = null) => new()
    {
        StartDate = start ?? new DateOnly(2025, 3, 1),
        EndDate = end ?? new DateOnly(2025, 3, 31),
        CityId = city,
        Status = status,
        Search = search,
        MinAmount = min,
        MaxAmount = max,
        SortBy = sort,
        SortDir = dir,
        PageNumber = page,
        PageSize = size,
    };

    /// <summary>Bağımsız referans: düz JOIN, açık sıralama ifadesi, ROW_NUMBER ile sayfa.</summary>
    private async Task<IReadOnlyList<string>> ReferencePage(OrderExploreRequest r, string customerFilter = "")
    {
        var orderBy = (r.SortBy, r.SortDir) switch
        {
            (OrderSortField.Date, SortDirection.Desc) => "o.OrderDate DESC, o.OrderId DESC",
            (OrderSortField.Date, _) => "o.OrderDate ASC, o.OrderId ASC",
            (OrderSortField.Amount, SortDirection.Desc) => "o.TotalAmount DESC, o.OrderId DESC",
            (OrderSortField.Amount, _) => "o.TotalAmount ASC, o.OrderId ASC",
            (OrderSortField.OrderNo, SortDirection.Desc) => "o.OrderNo DESC, o.OrderId DESC",
            (OrderSortField.OrderNo, _) => "o.OrderNo ASC, o.OrderId ASC",
            (OrderSortField.Customer, SortDirection.Desc) => "c.Name DESC, o.OrderId DESC",
            _ => "c.Name ASC, o.OrderId ASC",
        };
        var sql = $"""
            SELECT x.OrderNo FROM (
                SELECT o.OrderNo, ROW_NUMBER() OVER (ORDER BY {orderBy}) AS RowNo
                FROM dbo.Orders o
                JOIN dbo.Customers c ON c.CustomerId = o.CustomerId
                WHERE o.OrderDate >= @Start AND o.OrderDate < DATEADD(day, 1, @End)
                  AND (@City IS NULL OR o.ShipCityId = @City)
                  AND (@Status IS NULL OR o.Status = @Status)
                  AND (@Min IS NULL OR o.TotalAmount >= @Min)
                  AND (@Max IS NULL OR o.TotalAmount <= @Max)
                  {customerFilter}
            ) x
            WHERE x.RowNo > (@Page - 1) * @Size AND x.RowNo <= @Page * @Size
            ORDER BY x.RowNo;
            """;
        await using var connection = new SqlConnection(_fixture.ConnectionString);
        return (await connection.QueryAsync<string>(sql, new
        {
            Start = r.StartDate!.Value.ToDateTime(TimeOnly.MinValue),
            End = r.EndDate!.Value.ToDateTime(TimeOnly.MinValue),
            City = (byte?)r.CityId,
            Status = (byte?)r.Status,
            Min = r.MinAmount,
            Max = r.MaxAmount,
            Page = r.PageNumber,
            Size = r.PageSize,
        }, commandTimeout: 120)).ToList();
    }

    // ---------- Sıralama: dört kolon × iki yön × ilk/orta sayfa ----------

    public static TheoryData<OrderSortField, SortDirection, int> SortMatrix()
    {
        var data = new TheoryData<OrderSortField, SortDirection, int>();
        foreach (var field in Enum.GetValues<OrderSortField>())
        {
            foreach (var dir in Enum.GetValues<SortDirection>())
            {
                data.Add(field, dir, 1);
                data.Add(field, dir, 37);
            }
        }
        return data;
    }

    [Theory]
    [MemberData(nameof(SortMatrix))]
    public async Task ExplorePage_EqualsIndependentReference(OrderSortField sort, SortDirection dir, int page)
    {
        var request = Request(sort, dir, page, size: 25, city: 34);

        var actual = await Orders(s => s.ExploreAsync(request, CancellationToken.None));
        var expected = await ReferencePage(request);

        Assert.Equal(25, expected.Count);
        Assert.Equal(expected, actual.Items.Select(i => i.OrderNo));
    }

    [Fact]
    public async Task ExplorePage_WithFiltersAndDecimalBounds_EqualsReference()
    {
        // D112 gerilemesi: decimal sınırlar RPC parametresi olarak (SQL 2022 RTM'de 8114 veriyordu).
        var request = Request(OrderSortField.Amount, SortDirection.Asc, page: 2, size: 50, status: OrderStatus.Delivered,
            min: 1234.56m, max: 5000.5m, start: new DateOnly(2025, 1, 1), end: new DateOnly(2025, 6, 30));

        var actual = await Orders(s => s.ExploreAsync(request, CancellationToken.None));

        Assert.Equal(await ReferencePage(request), actual.Items.Select(i => i.OrderNo));
        Assert.All(actual.Items, i => Assert.InRange(i.TotalAmount, 1234.56m, 5000.5m));
        Assert.All(actual.Items, i => Assert.Equal(OrderStatus.Delivered, i.Status));
    }

    [Fact]
    public async Task ExploreCustomerSearch_EqualsReference_AndEscapesLikeWildcards()
    {
        var request = Request(OrderSortField.Customer, SortDirection.Asc, size: 25, search: "yılmaz",
            start: new DateOnly(2025, 1, 1), end: new DateOnly(2025, 12, 31));

        var actual = await Orders(s => s.ExploreAsync(request, CancellationToken.None));
        var expected = await ReferencePage(request, "AND c.Name LIKE N'%yılmaz%'");

        Assert.NotEmpty(expected);
        Assert.Equal(expected, actual.Items.Select(i => i.OrderNo));

        // % ve _ harf olarak aranır: hiçbir müşteri adında "%_" yok → boş (joker olsaydı her şey eşleşirdi).
        var wildcard = await Orders(s => s.ExploreAsync(Request(OrderSortField.Date, SortDirection.Desc, search: "%_"), CancellationToken.None));
        Assert.Equal(0, wildcard.TotalCount);
    }

    // ---------- Özet: toplamlar referansla ve sayfalarla tutarlı ----------

    [Fact]
    public async Task ExploreSummary_EqualsReferenceAggregates()
    {
        var request = Request(OrderSortField.Date, SortDirection.Desc, city: 6, start: new DateOnly(2025, 1, 1), end: new DateOnly(2025, 12, 31));

        var actual = await Orders(s => s.ExploreAsync(request, CancellationToken.None));

        await using var connection = new SqlConnection(_fixture.ConnectionString);
        var reference = await connection.QuerySingleAsync<(int Count, decimal Amount, int Delivered, int Cancelled, int Returned)>("""
            SELECT COUNT(*), ISNULL(SUM(TotalAmount), 0),
                   SUM(CASE WHEN Status = 3 THEN 1 ELSE 0 END),
                   SUM(CASE WHEN Status = 4 THEN 1 ELSE 0 END),
                   SUM(CASE WHEN Status = 5 THEN 1 ELSE 0 END)
            FROM dbo.Orders
            WHERE ShipCityId = 6 AND OrderDate >= '2025-01-01' AND OrderDate < '2026-01-01';
            """, commandTimeout: 120);

        var s = actual.Summary;
        Assert.Equal(reference, (s.TotalCount, s.TotalAmount, s.DeliveredCount, s.CancelledCount, s.ReturnedCount));
        Assert.Equal(actual.TotalCount, s.TotalCount);
        Assert.Equal((s.TotalCount + 24) / 25, actual.TotalPages);
        Assert.Equal(Math.Round(s.TotalAmount / s.TotalCount, 2, MidpointRounding.AwayFromZero), s.AverageAmount);
        Assert.Equal(Math.Round(100m * s.DeliveredCount / (s.DeliveredCount + s.CancelledCount + s.ReturnedCount), 1, MidpointRounding.AwayFromZero),
            s.CompletionRate);
    }

    [Fact]
    public async Task ExploreLastPage_HasTheRemainder_AndEmptyWindowIsEmpty()
    {
        var first = await Orders(s => s.ExploreAsync(Request(OrderSortField.Date, SortDirection.Desc, city: 81), CancellationToken.None));
        var last = await Orders(s => s.ExploreAsync(Request(OrderSortField.Date, SortDirection.Desc, page: first.TotalPages, city: 81), CancellationToken.None));
        var beyond = await Orders(s => s.ExploreAsync(Request(OrderSortField.Date, SortDirection.Desc, page: first.TotalPages + 1, city: 81), CancellationToken.None));

        Assert.Equal(first.TotalCount - (first.TotalPages - 1) * 25, last.Items.Count);
        Assert.Empty(beyond.Items);

        // Veri kapsamı dışı (2023-12-01 öncesi): pencere boş, tablo taranmaz, sonuç boş ve tutarlı.
        var outside = await Orders(s => s.ExploreAsync(Request(OrderSortField.Date, SortDirection.Desc,
            start: new DateOnly(2020, 1, 1), end: new DateOnly(2020, 12, 31)), CancellationToken.None));
        Assert.Equal((0, 0, 0m, (decimal?)null), (outside.TotalCount, outside.Items.Count, outside.Summary.TotalAmount, outside.Summary.AverageAmount));
    }

    // ---------- D108: OrderId sırası = OrderDate sırası (değişmez) ----------

    [Fact]
    public async Task OrderIdOrder_NeverDecreasesOrderDate_D108Invariant()
    {
        await using var connection = new SqlConnection(_fixture.ConnectionString);
        var inversions = await connection.ExecuteScalarAsync<int>("""
            SELECT COUNT(*) FROM (
                SELECT OrderDate, LAG(OrderDate) OVER (ORDER BY OrderId) AS Previous FROM dbo.Orders
            ) x WHERE x.OrderDate < x.Previous;
            """, commandTimeout: 300);

        Assert.Equal(0, inversions);
    }

    // ---------- Detay ----------

    [Fact]
    public async Task Detail_LinesSumToSubtotal_AndTotalFollowsR1()
    {
        await using var connection = new SqlConnection(_fixture.ConnectionString);
        var ids = (await connection.QueryAsync<int>("""
            SELECT OrderId FROM (VALUES (1), (250000), (1000000), (1999999)) v(OrderId)
            UNION ALL SELECT MIN(OrderId) FROM dbo.Orders WHERE Status = 5;
            """)).ToList();

        foreach (var id in ids)
        {
            var d = await Orders(s => s.GetDetailAsync(id, CancellationToken.None));

            Assert.NotNull(d);
            Assert.NotEmpty(d!.Lines);
            Assert.Equal(d.Subtotal, d.Lines.Sum(l => l.LineTotal));
            Assert.All(d.Lines, l => Assert.Equal(l.UnitPrice * l.Quantity, l.LineTotal));
            Assert.Equal(d.Subtotal - d.DiscountAmount + d.ShippingFee, d.TotalAmount);
            Assert.Equal(Enumerable.Range(1, d.Lines.Count).Select(i => (byte)i), d.Lines.Select(l => l.LineNumber));
            Assert.NotNull(d.Payment);
            Assert.True(TurkishCities.Name(d.ShipCityId) == d.ShipCityName, $"İl adı uyuşmuyor: {d.ShipCityId}");
        }

        Assert.Null(await Orders(s => s.GetDetailAsync(int.MaxValue, CancellationToken.None)));
    }

    // ---------- CSV: sıra ekranla aynı, sınır 10.000 ----------

    [Fact]
    public async Task Export_FirstRowsEqualFirstPage_AndCapsAt10000()
    {
        var filter = Request(OrderSortField.Amount, SortDirection.Desc, size: 100, start: new DateOnly(2025, 1, 1), end: new DateOnly(2025, 12, 31));

        var page = await Orders(s => s.ExploreAsync(filter, CancellationToken.None));
        string csv;
        int written;
        await using (var scope = _fixture.Services.CreateAsyncScope())
        await using (var export = await scope.ServiceProvider.GetRequiredService<IOrderService>().PrepareExportAsync(filter, CancellationToken.None))
        {
            using var buffer = new MemoryStream();
            written = await export.WriteToAsync(buffer, CancellationToken.None);
            csv = Encoding.UTF8.GetString(buffer.ToArray());
        }

        Assert.True(page.TotalCount > 10_000);
        Assert.Equal(10_000, written);
        var lines = csv.TrimStart('﻿').Split(OrderCsvFormat.NewLine, StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(OrderCsvFormat.HeaderLine(), lines[0]);
        Assert.Equal(10_001, lines.Length);
        Assert.Equal(page.Items.Select(i => i.OrderNo), lines.Skip(1).Take(100).Select(l => l.Split(OrderCsvFormat.Separator)[0]));
    }

    // ---------- İl listesi: WebUI'deki statik liste = dbo.Cities (D110) ----------

    [Fact]
    public async Task TurkishCities_EqualDatabaseCities()
    {
        await using var connection = new SqlConnection(_fixture.ConnectionString);
        var cities = (await connection.QueryAsync<(byte Id, string Name)>("SELECT CityId, Name FROM dbo.Cities ORDER BY CityId;")).ToList();

        Assert.Equal(cities, TurkishCities.ByPlate.Select(c => (c.Id, c.Name)));
    }
}
