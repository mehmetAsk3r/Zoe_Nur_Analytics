using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using ZoeNurAnalytics.Business.Services;
using ZoeNurAnalytics.Business.Validation;
using ZoeNurAnalytics.DataAccess.Errors;
using ZoeNurAnalytics.Entity.Orders;

namespace ZoeNurAnalytics.Tests.Business;

public class OrderServiceTests
{
    private static readonly DateOnly Jan1 = new(2025, 1, 1);
    private static readonly DateOnly Dec31 = new(2025, 12, 31);

    private static OrderService CreateService(FakeOrderRepository repository) =>
        new(repository, NullLogger<OrderService>.Instance);

    private static OrderSearchRequest ValidRequest(
        byte? cityId = 34, OrderStatus? status = OrderStatus.Delivered, int pageNumber = 1, int pageSize = 50) =>
        new()
        {
            StartDate = Jan1,
            EndDate = Dec31,
            CityId = cityId,
            Status = status,
            PageNumber = pageNumber,
            PageSize = pageSize,
        };

    private static async Task<ValidationFailure> AssertSingleFailure(OrderSearchRequest request, string field, string code)
    {
        var repository = new FakeOrderRepository();

        var ex = await Assert.ThrowsAsync<RequestValidationException>(
            () => CreateService(repository).SearchAsync(request, CancellationToken.None));

        var failure = Assert.Single(ex.Failures);
        Assert.Equal(field, failure.Field);
        Assert.Equal(code, failure.Code);
        Assert.Equal(0, repository.Calls); // geçersiz parametre veritabanına ulaşmaz
        return failure;
    }

    [Fact]
    public async Task SearchAsync_PassesAllValuesAndCancellationToken_ToRepository()
    {
        var repository = new FakeOrderRepository();
        using var cts = new CancellationTokenSource();

        var result = await CreateService(repository).SearchAsync(ValidRequest(pageNumber: 1000, pageSize: 100), cts.Token);

        Assert.Equal((Jan1, Dec31, (byte)34, OrderStatus.Delivered, 1000, 100), repository.LastArgs);
        Assert.Equal(cts.Token, repository.LastToken);
        Assert.Equal(1000, result.PageNumber);
        Assert.Equal(100, result.PageSize);
        Assert.Equal(2, result.Items.Count);
    }

    [Fact]
    public async Task SearchAsync_UsesDefaultPaging_WhenNotGiven()
    {
        var repository = new FakeOrderRepository();
        var request = new OrderSearchRequest { StartDate = Jan1, EndDate = Dec31, CityId = 34, Status = OrderStatus.Delivered };

        await CreateService(repository).SearchAsync(request, CancellationToken.None);

        Assert.Equal(1, repository.LastArgs!.Value.PageNumber);
        Assert.Equal(50, repository.LastArgs!.Value.PageSize);
    }

    [Theory]
    [InlineData((byte)0)]
    [InlineData((byte)6)]
    [InlineData((byte)255)]
    public Task SearchAsync_ThrowsInvalidStatus_WhenStatusUndefined(byte status) =>
        AssertSingleFailure(ValidRequest(status: (OrderStatus)status), "Status", ValidationErrorCodes.InvalidStatus);

    [Fact]
    public Task SearchAsync_ThrowsFilterRequired_WhenStatusMissing() =>
        AssertSingleFailure(ValidRequest(status: null), "Status", ValidationErrorCodes.FilterRequired);

    [Theory]
    [InlineData((byte)0)]
    [InlineData((byte)82)]
    [InlineData((byte)255)]
    public Task SearchAsync_ThrowsInvalidCity_WhenCityOutOfRange(byte cityId) =>
        AssertSingleFailure(ValidRequest(cityId: cityId), "CityId", ValidationErrorCodes.InvalidCity);

    [Fact]
    public Task SearchAsync_ThrowsFilterRequired_WhenCityMissing() =>
        AssertSingleFailure(ValidRequest(cityId: null), "CityId", ValidationErrorCodes.FilterRequired);

    [Theory]
    [InlineData((byte)1)]
    [InlineData((byte)81)]
    public async Task SearchAsync_Accepts_CityBoundaries(byte cityId)
    {
        var repository = new FakeOrderRepository();

        await CreateService(repository).SearchAsync(ValidRequest(cityId: cityId), CancellationToken.None);

        Assert.Equal(cityId, repository.LastArgs!.Value.CityId);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(100_001)]
    [InlineData(int.MaxValue)]
    public Task SearchAsync_ThrowsInvalidPageNumber_WhenOutOfRange(int pageNumber) =>
        AssertSingleFailure(ValidRequest(pageNumber: pageNumber), "PageNumber", ValidationErrorCodes.InvalidPageNumber);

    [Theory]
    [InlineData(1)]
    [InlineData(100_000)]
    public async Task SearchAsync_Accepts_PageNumberBoundaries(int pageNumber)
    {
        var repository = new FakeOrderRepository();

        await CreateService(repository).SearchAsync(ValidRequest(pageNumber: pageNumber), CancellationToken.None);

        Assert.Equal(pageNumber, repository.LastArgs!.Value.PageNumber);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(10)]
    [InlineData(49)]
    [InlineData(51)]
    [InlineData(1000)]
    [InlineData(-50)]
    public Task SearchAsync_ThrowsInvalidPageSize_WhenNotWhitelisted(int pageSize) =>
        AssertSingleFailure(ValidRequest(pageSize: pageSize), "PageSize", ValidationErrorCodes.InvalidPageSize);

    [Theory]
    [InlineData(25)]
    [InlineData(50)]
    [InlineData(100)]
    public async Task SearchAsync_Accepts_WhitelistedPageSizes(int pageSize)
    {
        var repository = new FakeOrderRepository();

        await CreateService(repository).SearchAsync(ValidRequest(pageSize: pageSize), CancellationToken.None);

        Assert.Equal(pageSize, repository.LastArgs!.Value.PageSize);
    }

    [Fact]
    public async Task SearchAsync_ThrowsDateOrder_WhenStartAfterEnd()
    {
        var request = new OrderSearchRequest { StartDate = Dec31, EndDate = Jan1, CityId = 34, Status = OrderStatus.Delivered };

        await AssertSingleFailure(request, "EndDate", ValidationErrorCodes.DateOrder);
    }

    [Fact]
    public async Task SearchAsync_CollectsAllFailures_InOneException()
    {
        var repository = new FakeOrderRepository();
        var request = new OrderSearchRequest { CityId = 0, Status = (OrderStatus)9, PageNumber = 0, PageSize = 7 };

        var ex = await Assert.ThrowsAsync<RequestValidationException>(
            () => CreateService(repository).SearchAsync(request, CancellationToken.None));

        Assert.Equal(
            ["StartDate", "EndDate", "CityId", "Status", "PageNumber", "PageSize"],
            ex.Failures.Select(f => f.Field));
        Assert.Equal(0, repository.Calls);
    }

    [Fact]
    public async Task SearchAsync_ThrowsInvalidData_WhenRepositoryReturnsMoreThanPageSize()
    {
        var repository = new FakeOrderRepository { RowsToReturn = 26 };

        await Assert.ThrowsAsync<InvalidDataException>(
            () => CreateService(repository).SearchAsync(ValidRequest(pageSize: 25), CancellationToken.None));
    }

    [Theory]
    [InlineData(50701, ValidationErrorCodes.DateRequired)]
    [InlineData(50702, ValidationErrorCodes.DateOrder)]
    [InlineData(50703, ValidationErrorCodes.DateRangeTooLong)]
    [InlineData(50704, ValidationErrorCodes.FilterRequired)]
    [InlineData(50705, ValidationErrorCodes.InvalidStatus)]
    [InlineData(50706, ValidationErrorCodes.InvalidPageSize)]
    [InlineData(50707, ValidationErrorCodes.InvalidPageNumber)]
    public async Task SearchAsync_MapsEveryStoredProcedureErrorCode(int sqlErrorNumber, string expectedCode)
    {
        var repository = new FakeOrderRepository
        {
            ThrowOnCall = new StoredProcedureValidationException(sqlErrorNumber, new Exception("sql"))
        };

        var ex = await Assert.ThrowsAsync<RequestValidationException>(
            () => CreateService(repository).SearchAsync(ValidRequest(), CancellationToken.None));

        var failure = Assert.Single(ex.Failures);
        Assert.Equal(expectedCode, failure.Code);
        Assert.DoesNotContain("sql", failure.Message); // SQL ayrıntısı kullanıcı mesajına sızmaz
    }

    [Fact]
    public async Task SearchAsync_PropagatesCancellation_FromRepository()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var repository = new FakeOrderRepository { ThrowOnCall = new OperationCanceledException(cts.Token) };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => CreateService(repository).SearchAsync(ValidRequest(), cts.Token));
        Assert.Equal(cts.Token, repository.LastToken);
    }
}
