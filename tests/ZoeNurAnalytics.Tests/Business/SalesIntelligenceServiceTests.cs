using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using ZoeNurAnalytics.Business.Services;
using ZoeNurAnalytics.Business.Validation;
using ZoeNurAnalytics.Entity.Common;

namespace ZoeNurAnalytics.Tests.Business;

public class SalesIntelligenceServiceTests
{
    private static readonly DateRangeRequest Year2025 = new() { StartDate = new(2025, 1, 1), EndDate = new(2025, 12, 31) };

    private static SalesIntelligenceService CreateService(FakeSalesIntelligenceRepository repository, FakeDashboardRepository? dashboard = null) =>
        new(repository, dashboard ?? new FakeDashboardRepository(), NullLogger<SalesIntelligenceService>.Instance);

    [Fact]
    public async Task GetTopCategoriesAsync_PassesDatesAndCancellationToken_ToRepository()
    {
        var repository = new FakeSalesIntelligenceRepository();
        using var cts = new CancellationTokenSource();

        var result = await CreateService(repository).GetTopCategoriesAsync(Year2025, cts.Token);

        Assert.Equal((Year2025.StartDate!.Value, Year2025.EndDate!.Value), repository.LastRange);
        Assert.Equal(cts.Token, repository.LastToken);
        Assert.Equal(3, result.Count);
    }

    [Fact]
    public async Task GetRepeatCustomerRateAsync_PassesDatesAndCancellationToken_ToRepository()
    {
        var repository = new FakeSalesIntelligenceRepository();
        using var cts = new CancellationTokenSource();

        var result = await CreateService(repository).GetRepeatCustomerRateAsync(Year2025, cts.Token);

        Assert.Equal((Year2025.StartDate!.Value, Year2025.EndDate!.Value), repository.LastRange);
        Assert.Equal(cts.Token, repository.LastToken);
        Assert.Equal(40.00m, result.RepeatRatePct);
    }

    [Fact]
    public async Task BothMethods_RejectInvalidRange_WithoutCallingRepository()
    {
        var repository = new FakeSalesIntelligenceRepository();
        var service = CreateService(repository);
        var reversed = new DateRangeRequest { StartDate = new(2025, 12, 31), EndDate = new(2025, 1, 1) };

        var top = await Assert.ThrowsAsync<RequestValidationException>(() => service.GetTopCategoriesAsync(reversed, CancellationToken.None));
        var rate = await Assert.ThrowsAsync<RequestValidationException>(() => service.GetRepeatCustomerRateAsync(new DateRangeRequest(), CancellationToken.None));

        Assert.Equal(ValidationErrorCodes.DateOrder, Assert.Single(top.Failures).Code);
        Assert.All(rate.Failures, f => Assert.Equal(ValidationErrorCodes.DateRequired, f.Code));
        Assert.Equal(0, repository.Calls);
    }

    [Fact]
    public async Task GetTopCategoriesAsync_ThrowsInvalidData_WhenMoreThanTenRows()
    {
        var repository = new FakeSalesIntelligenceRepository { CategoriesToReturn = SalesIntelligenceService.TopCategoryLimit + 1 };

        await Assert.ThrowsAsync<InvalidDataException>(
            () => CreateService(repository).GetTopCategoriesAsync(Year2025, CancellationToken.None));
    }
}
