using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using ZoeNurAnalytics.Business.Services;
using ZoeNurAnalytics.Business.Validation;
using ZoeNurAnalytics.DataAccess.Errors;
using ZoeNurAnalytics.Entity.Common;

namespace ZoeNurAnalytics.Tests.Business;

public class DashboardServiceTests
{
    private static readonly DateOnly Jan1 = new(2025, 1, 1);
    private static readonly DateOnly Dec31 = new(2025, 12, 31);

    private static DashboardService CreateService(FakeDashboardRepository repository) =>
        new(repository, NullLogger<DashboardService>.Instance);

    [Fact]
    public async Task GetKpisAsync_PassesDatesAndCancellationToken_ToRepository()
    {
        var repository = new FakeDashboardRepository();
        using var cts = new CancellationTokenSource();

        var result = await CreateService(repository).GetKpisAsync(new DateRangeRequest { StartDate = Jan1, EndDate = Dec31 }, cts.Token);

        Assert.Equal(1, repository.Calls);
        Assert.Equal((Jan1, Dec31), repository.LastRange);
        Assert.Equal(cts.Token, repository.LastToken);
        Assert.Same(repository.Result, result);
    }

    [Theory]
    [InlineData(0)]     // aynı gün: iki uç dahil, geçerli
    [InlineData(1100)]  // SQL sınırı: DATEDIFF = 1100 geçerli
    public async Task GetKpisAsync_Accepts_RangeWithinLimit(int days)
    {
        var repository = new FakeDashboardRepository();

        await CreateService(repository).GetKpisAsync(
            new DateRangeRequest { StartDate = Jan1, EndDate = Jan1.AddDays(days) }, CancellationToken.None);

        Assert.Equal(1, repository.Calls);
    }

    [Theory]
    [InlineData(true, false, "StartDate")]
    [InlineData(false, true, "EndDate")]
    public async Task GetKpisAsync_ThrowsDateRequired_WhenDateMissing(bool startMissing, bool endMissing, string field)
    {
        var repository = new FakeDashboardRepository();
        var request = new DateRangeRequest { StartDate = startMissing ? null : Jan1, EndDate = endMissing ? null : Dec31 };

        var ex = await Assert.ThrowsAsync<RequestValidationException>(
            () => CreateService(repository).GetKpisAsync(request, CancellationToken.None));

        var failure = Assert.Single(ex.Failures);
        Assert.Equal(field, failure.Field);
        Assert.Equal(ValidationErrorCodes.DateRequired, failure.Code);
        Assert.Equal(0, repository.Calls);
    }

    [Fact]
    public async Task GetKpisAsync_ReportsBothDates_WhenBothMissing()
    {
        var repository = new FakeDashboardRepository();

        var ex = await Assert.ThrowsAsync<RequestValidationException>(
            () => CreateService(repository).GetKpisAsync(new DateRangeRequest(), CancellationToken.None));

        Assert.Equal(["StartDate", "EndDate"], ex.Failures.Select(f => f.Field));
        Assert.All(ex.Failures, f => Assert.Equal(ValidationErrorCodes.DateRequired, f.Code));
        Assert.Equal(0, repository.Calls);
    }

    [Fact]
    public async Task GetKpisAsync_ThrowsDateOrder_WhenStartAfterEnd()
    {
        var repository = new FakeDashboardRepository();

        var ex = await Assert.ThrowsAsync<RequestValidationException>(() => CreateService(repository)
            .GetKpisAsync(new DateRangeRequest { StartDate = Dec31, EndDate = Jan1 }, CancellationToken.None));

        Assert.Equal(ValidationErrorCodes.DateOrder, Assert.Single(ex.Failures).Code);
        Assert.Equal(0, repository.Calls);
    }

    [Fact]
    public async Task GetKpisAsync_ThrowsDateRangeTooLong_WhenRangeExceeds1100Days()
    {
        var repository = new FakeDashboardRepository();

        var ex = await Assert.ThrowsAsync<RequestValidationException>(() => CreateService(repository)
            .GetKpisAsync(new DateRangeRequest { StartDate = Jan1, EndDate = Jan1.AddDays(1101) }, CancellationToken.None));

        Assert.Equal(ValidationErrorCodes.DateRangeTooLong, Assert.Single(ex.Failures).Code);
        Assert.Equal(0, repository.Calls);
    }

    [Fact]
    public async Task GetKpisAsync_TranslatesStoredProcedureRejection_ToRequestValidationException()
    {
        var repository = new FakeDashboardRepository
        {
            ThrowOnCall = new StoredProcedureValidationException(StoredProcedureValidationException.DateRangeTooLong, new Exception("sql"))
        };

        var ex = await Assert.ThrowsAsync<RequestValidationException>(() => CreateService(repository)
            .GetKpisAsync(new DateRangeRequest { StartDate = Jan1, EndDate = Dec31 }, CancellationToken.None));

        Assert.Equal(ValidationErrorCodes.DateRangeTooLong, Assert.Single(ex.Failures).Code);
    }

    [Fact]
    public async Task GetKpisAsync_DoesNotSwallow_UnexpectedRepositoryErrors()
    {
        var repository = new FakeDashboardRepository { ThrowOnCall = new InvalidDataException("NULL") };

        await Assert.ThrowsAsync<InvalidDataException>(() => CreateService(repository)
            .GetKpisAsync(new DateRangeRequest { StartDate = Jan1, EndDate = Dec31 }, CancellationToken.None));
    }

    [Fact]
    public async Task GetKpisAsync_ThrowsArgumentNull_WhenRequestNull()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(
            () => CreateService(new FakeDashboardRepository()).GetKpisAsync(null!, CancellationToken.None));
    }
}
