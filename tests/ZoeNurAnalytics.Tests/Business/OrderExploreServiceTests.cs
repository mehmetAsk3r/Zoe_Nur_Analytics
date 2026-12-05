using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using ZoeNurAnalytics.Business.Errors;
using ZoeNurAnalytics.Business.Export;
using ZoeNurAnalytics.Business.Services;
using ZoeNurAnalytics.Business.Validation;
using ZoeNurAnalytics.DataAccess.Errors;
using ZoeNurAnalytics.DataAccess.Repositories;
using ZoeNurAnalytics.Entity.Orders;

namespace ZoeNurAnalytics.Tests.Business;

/// <summary>F8 Order Explorer — Business: doğrulama, arama sınıflandırması, toplamlar (R11), hata eşleme ve CSV (repository test çifti).</summary>
public class OrderExploreServiceTests
{
    private static readonly DateOnly Jan1 = new(2025, 1, 1);
    private static readonly DateOnly Dec31 = new(2025, 12, 31);

    private static OrderService Service(FakeOrderRepository repository) => new(repository, NullLogger<OrderService>.Instance);

    private static OrderExploreRequest Request(
        string? search = null, decimal? min = null, decimal? max = null, byte? city = null, OrderStatus? status = null,
        OrderSortField sort = OrderSortField.Date, SortDirection dir = SortDirection.Desc, int page = 1, int size = 50) =>
        new()
        {
            StartDate = Jan1, EndDate = Dec31, Search = search, MinAmount = min, MaxAmount = max, CityId = city, Status = status,
            SortBy = sort, SortDir = dir, PageNumber = page, PageSize = size,
        };

    private static async Task<ValidationFailure> Rejects(OrderExploreRequest request, string field, string code)
    {
        var repository = new FakeOrderRepository();
        var ex = await Assert.ThrowsAsync<RequestValidationException>(() => Service(repository).ExploreAsync(request, CancellationToken.None));
        var failure = Assert.Single(ex.Failures);
        Assert.Equal(field, failure.Field);
        Assert.Equal(code, failure.Code);
        Assert.Equal(0, repository.ExploreCalls); // geçersiz istek veritabanına ulaşmaz
        Assert.Equal(0, repository.TotalsCalls);
        return failure;
    }

    // ---------- Arama sınıflandırması ----------

    [Theory]
    [InlineData("zn-2025-07", "ZN-2025-07", null, null)]
    [InlineData("  ZN-2025-0745241 ", "ZN-2025-0745241", null, null)]
    [InlineData("cust-0646", null, "CUST-0646", null)]
    [InlineData("Selin Kaya", null, null, "Selin Kaya")]
    [InlineData("ış", null, null, "ış")]
    [InlineData("%_[", null, null, "%_[")] // LIKE özel karakterleri ad olarak gider; kaçış SQL'de
    public async Task ExploreAsync_ClassifiesSearch_ByPrefix(string search, string? orderNo, string? customerNo, string? name)
    {
        var repository = new FakeOrderRepository();

        await Service(repository).ExploreAsync(Request(search), CancellationToken.None);

        Assert.Equal(orderNo, repository.LastCriteria!.OrderNoPrefix);
        Assert.Equal(customerNo, repository.LastCriteria.CustomerNoPrefix);
        Assert.Equal(name, repository.LastCriteria.CustomerName);
    }

    [Fact]
    public async Task ExploreAsync_RejectsOneLetterName() =>
        await Rejects(Request("a"), "Search", ValidationErrorCodes.InvalidSearch);

    [Fact]
    public async Task ExploreAsync_TreatsShortZnWithoutDash_AsName()
    {
        var repository = new FakeOrderRepository();
        await Service(repository).ExploreAsync(Request("ZN"), CancellationToken.None); // "ZN-" öneki yok → ad araması
        Assert.Equal("ZN", repository.LastCriteria!.CustomerName);
        Assert.Null(repository.LastCriteria.OrderNoPrefix);
    }

    [Theory]
    [InlineData("ZN-2025'; DROP")]      // izin verilmeyen karakter
    [InlineData("ZN-2025-07452411")]    // 16 karakter > 15
    [InlineData("CUST-0646661")]        // 12 karakter > 11
    [InlineData("CUST-06 46")]
    [InlineData("Ali\u0000Veli")]       // kontrol karakteri
    public async Task ExploreAsync_RejectsInvalidSearch(string search) =>
        await Rejects(Request(search), "Search", ValidationErrorCodes.InvalidSearch);

    [Fact]
    public async Task ExploreAsync_RejectsSearchLongerThan100() =>
        await Rejects(Request(new string('a', 101)), "Search", ValidationErrorCodes.InvalidSearch);

    // ---------- Tutar, il, sıralama, sayfa ----------

    [Theory]
    [InlineData(-1.0, null, "MinAmount")]
    [InlineData(null, 1.005, "MaxAmount")]           // 2'den fazla ondalık: yuvarlanmaz, reddedilir
    [InlineData(null, 1_000_000_001.0, "MaxAmount")]
    [InlineData(500.0, 100.0, "MaxAmount")]            // min > max
    public async Task ExploreAsync_RejectsInvalidAmounts(double? min, double? max, string field) =>
        await Rejects(Request(min: (decimal?)min, max: (decimal?)max), field, ValidationErrorCodes.InvalidAmount);

    [Fact]
    public async Task ExploreAsync_AcceptsEqualMinMax_AndPassesThemUnchanged()
    {
        var repository = new FakeOrderRepository();

        await Service(repository).ExploreAsync(Request(min: 100.50m, max: 100.50m), CancellationToken.None);

        Assert.Equal(100.50m, repository.LastCriteria!.MinAmount);
        Assert.Equal(100.50m, repository.LastCriteria.MaxAmount);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(82)]
    public async Task ExploreAsync_RejectsCityOutsidePlates(byte city) =>
        await Rejects(Request(city: city), "CityId", ValidationErrorCodes.InvalidCity);

    [Fact]
    public async Task ExploreAsync_RejectsUndefinedSortAndDirection()
    {
        await Rejects(Request(sort: (OrderSortField)9), "SortBy", ValidationErrorCodes.InvalidSort);
        await Rejects(Request(dir: (SortDirection)7), "SortDir", ValidationErrorCodes.InvalidSort);
    }

    [Fact]
    public async Task ExploreAsync_RejectsUndefinedStatus() =>
        await Rejects(Request(status: (OrderStatus)6), "Status", ValidationErrorCodes.InvalidStatus);

    [Theory]
    [InlineData(0, 50, "PageNumber", ValidationErrorCodes.InvalidPageNumber)]
    [InlineData(100_001, 50, "PageNumber", ValidationErrorCodes.InvalidPageNumber)]
    [InlineData(1, 10, "PageSize", ValidationErrorCodes.InvalidPageSize)]
    [InlineData(1, 200, "PageSize", ValidationErrorCodes.InvalidPageSize)]
    public async Task ExploreAsync_RejectsInvalidPaging(int page, int size, string field, string code) =>
        await Rejects(Request(page: page, size: size), field, code);

    [Theory]
    [InlineData(25)]
    [InlineData(50)]
    [InlineData(100)]
    public async Task ExploreAsync_AcceptsAllowedPageSizes(int size)
    {
        var repository = new FakeOrderRepository();
        var page = await Service(repository).ExploreAsync(Request(size: size, page: 3), CancellationToken.None);
        Assert.Equal((3, size), repository.LastPage);
        Assert.Equal(size, page.PageSize);
    }

    // ---------- Toplamlar ve R11 ----------

    [Fact]
    public async Task ExploreAsync_CallsPageAndTotalsOnce_AndComputesSummary()
    {
        var repository = new FakeOrderRepository { Totals = new(101, 1000.00m, 7, 2, 1) };
        using var cts = new CancellationTokenSource();

        var page = await Service(repository).ExploreAsync(Request(size: 25), cts.Token);

        Assert.Equal(1, repository.ExploreCalls);
        Assert.Equal(1, repository.TotalsCalls);
        Assert.Equal(cts.Token, repository.LastToken);
        Assert.Equal(101, page.TotalCount);
        Assert.Equal(5, page.TotalPages);                       // ⌈101 / 25⌉
        Assert.Equal(9.90m, page.Summary.AverageAmount);        // 1000 / 101 = 9,900990… → 9,90
        Assert.Equal(70.0m, page.Summary.CompletionRate);       // 7 / (7 + 1 + 2)
        Assert.Equal((7, 2, 1), (page.Summary.DeliveredCount, page.Summary.CancelledCount, page.Summary.ReturnedCount));
    }

    [Fact]
    public async Task ExploreAsync_EmptyResult_HasZeroPages_AndUndefinedRatios()
    {
        var repository = new FakeOrderRepository { ExploreRows = 0, Totals = new(0, 0m, 0, 0, 0) };

        var page = await Service(repository).ExploreAsync(Request(), CancellationToken.None);

        Assert.Empty(page.Items);
        Assert.Equal(0, page.TotalPages);
        Assert.Null(page.Summary.AverageAmount);   // 0'a bölme yok, uydurma 0 yok
        Assert.Null(page.Summary.CompletionRate);
        Assert.Equal(0m, page.Summary.TotalAmount);
    }

    [Fact]
    public async Task ExploreAsync_CompletionRate_IsNull_WhenNoSettledOrders()
    {
        var repository = new FakeOrderRepository { Totals = new(5, 50m, 0, 0, 0) };
        var page = await Service(repository).ExploreAsync(Request(), CancellationToken.None);
        Assert.Null(page.Summary.CompletionRate);
        Assert.Equal(10.00m, page.Summary.AverageAmount);
    }

    [Fact]
    public async Task ExploreAsync_CompletionRate_RoundsAwayFromZero_ToOneDecimal()
    {
        // 2 / 3 = 66,666… → 66,7 · 1 / 8 = 12,5 (tam) · 1 / 16 = 6,25 → 6,3 (yarı yukarı)
        var repository = new FakeOrderRepository { Totals = new(16, 16m, 1, 15, 0) };
        var page = await Service(repository).ExploreAsync(Request(), CancellationToken.None);
        Assert.Equal(6.3m, page.Summary.CompletionRate);
    }

    [Fact]
    public async Task ExploreAsync_Throws_WhenRepositoryReturnsMoreRowsThanPageSize()
    {
        var repository = new FakeOrderRepository { ExploreRows = 26 };
        await Assert.ThrowsAsync<InvalidDataException>(() => Service(repository).ExploreAsync(Request(size: 25), CancellationToken.None));
    }

    // ---------- Hata eşleme ----------

    [Theory]
    [InlineData(50720, ValidationErrorCodes.InvalidSort)]
    [InlineData(50721, ValidationErrorCodes.InvalidAmount)]
    [InlineData(50722, ValidationErrorCodes.InvalidSearch)]
    [InlineData(50723, ValidationErrorCodes.InvalidOrderId)]
    [InlineData(50724, ValidationErrorCodes.InvalidExportLimit)]
    [InlineData(50725, ValidationErrorCodes.InvalidCity)]
    [InlineData(50703, ValidationErrorCodes.DateRangeTooLong)]
    public async Task ExploreAsync_MapsNewStoredProcedureErrorCodes(int sqlErrorNumber, string expected)
    {
        var repository = new FakeOrderRepository { ThrowOnTotals = new StoredProcedureValidationException(sqlErrorNumber, new Exception("sql-detail")) };

        var ex = await Assert.ThrowsAsync<RequestValidationException>(() => Service(repository).ExploreAsync(Request(), CancellationToken.None));

        var failure = Assert.Single(ex.Failures);
        Assert.Equal(expected, failure.Code);
        Assert.DoesNotContain("sql-detail", failure.Message);
    }

    [Theory]
    [InlineData(50720, true)]
    [InlineData(50725, true)]
    [InlineData(50707, true)]
    [InlineData(50713, false)] // D108 değişmezi kurulum hatasıdır, kullanıcı doğrulaması değil
    [InlineData(50726, false)]
    [InlineData(50708, false)]
    public void IsValidationNumber_CoversBothRanges(int number, bool expected) =>
        Assert.Equal(expected, StoredProcedureValidationException.IsValidationNumber(number));

    [Fact]
    public async Task ExploreAsync_SurfacesUnavailable_FromEitherParallelCall()
    {
        var repository = new FakeOrderRepository { ThrowOnExplore = new DataSourceUnavailableException(new Exception("x")) };
        await Assert.ThrowsAsync<AnalyticsUnavailableException>(() => Service(repository).ExploreAsync(Request(), CancellationToken.None));
    }

    [Fact]
    public async Task ExploreAsync_SurfacesTimeout()
    {
        var repository = new FakeOrderRepository { ThrowOnTotals = new DataSourceTimeoutException(30, new Exception("x")) };
        await Assert.ThrowsAsync<AnalyticsTimeoutException>(() => Service(repository).ExploreAsync(Request(), CancellationToken.None));
    }

    // ---------- Detay ----------

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public async Task GetDetailAsync_RejectsNonPositiveId_WithoutDatabase(int id)
    {
        var repository = new FakeOrderRepository();
        var ex = await Assert.ThrowsAsync<RequestValidationException>(() => Service(repository).GetDetailAsync(id, CancellationToken.None));
        Assert.Equal(ValidationErrorCodes.InvalidOrderId, Assert.Single(ex.Failures).Code);
        Assert.Equal(0, repository.Calls);
    }

    [Fact]
    public async Task GetDetailAsync_ReturnsNull_WhenOrderMissing()
    {
        var repository = new FakeOrderRepository { Detail = null };
        Assert.Null(await Service(repository).GetDetailAsync(42, CancellationToken.None));
        Assert.Equal(1, repository.Calls);
    }

    // ---------- CSV ----------

    [Theory]
    [InlineData("=SUM(A1)", "'=SUM(A1)")]
    [InlineData("+90 532", "'+90 532")]
    [InlineData("-1", "'-1")]
    [InlineData("@cmd", "'@cmd")]
    [InlineData("\tx", "'\tx")]
    [InlineData("a;b", "\"a;b\"")]
    [InlineData("a\"b", "\"a\"\"b\"")]
    [InlineData("a\nb", "\"a\nb\"")]
    [InlineData("=a;b", "\"'=a;b\"")]
    [InlineData("Şükrü İğdır", "Şükrü İğdır")]
    [InlineData("", "")]
    [InlineData(null, "")]
    public void CsvCell_NeutralizesFormulas_AndQuotesSpecialCharacters(string? input, string expected) =>
        Assert.Equal(expected, OrderCsvFormat.Cell(input));

    [Theory]
    [InlineData(1234.5, "1234,50")]
    [InlineData(0, "0,00")]
    [InlineData(1000000.99, "1000000,99")] // binlik ayırıcı yok: Excel tr-TR tek sayı olarak okur
    public void CsvAmount_UsesDecimalComma_WithoutGrouping(double value, string expected) =>
        Assert.Equal(expected, OrderCsvFormat.FormatAmount((decimal)value));

    [Fact]
    public void CsvFileName_IsAsciiAndCarriesRange() =>
        Assert.Equal("zonurix-siparisler_20250101-20251231.csv", OrderCsvFormat.FileName(Jan1, Dec31));

    [Fact]
    public async Task PrepareExportAsync_WritesBomHeaderAndEscapedRows_WithCrLf()
    {
        var repository = new FakeOrderRepository { ExportRows = 2 };
        await using var export = await Service(repository).PrepareExportAsync(new OrderExploreFilter { StartDate = Jan1, EndDate = Dec31 }, CancellationToken.None);
        using var buffer = new MemoryStream();

        var written = await export.WriteToAsync(buffer, CancellationToken.None);

        var bytes = buffer.ToArray();
        Assert.Equal(2, written);
        Assert.Equal(ValidationLimits.MaxExportRows, repository.ExportMaxRows);
        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, bytes[..3]);
        var text = Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
        var lines = text.Split("\r\n");
        Assert.Equal(4, lines.Length); // başlık + 2 satır + son CRLF'den sonraki boş parça
        Assert.Equal("", lines[^1]);
        Assert.Equal(OrderCsvFormat.HeaderLine(), lines[0]);
        Assert.StartsWith("Sipariş No;Sipariş Tarihi;Müşteri No;Müşteri;Segment;İl Kodu;İl;Sipariş Durumu;", lines[0]);
        Assert.Equal("ZN-2025-0000001;2025-06-01 10:00:00;CUST-000001;\"'=Müşteri; \"\"A\"\"\";Kurumsal;34;İstanbul;Teslim Edildi;Havale/EFT;Tahsil Edildi;1234,50;0,00;49,99;1284,49", lines[1]);
        Assert.Equal("zonurix-siparisler_20250101-20251231.csv", export.FileName);
    }

    [Fact]
    public async Task PrepareExportAsync_EmptyResult_WritesHeaderOnly()
    {
        var repository = new FakeOrderRepository { ExportRows = 0 };
        await using var export = await Service(repository).PrepareExportAsync(new OrderExploreFilter { StartDate = Jan1, EndDate = Dec31 }, CancellationToken.None);
        using var buffer = new MemoryStream();

        Assert.Equal(0, await export.WriteToAsync(buffer, CancellationToken.None));
        Assert.Equal(OrderCsvFormat.HeaderLine() + "\r\n", Encoding.UTF8.GetString(buffer.ToArray(), 3, (int)buffer.Length - 3));
    }

    [Fact]
    public async Task PrepareExportAsync_MapsStartupError_AndDisposesReader()
    {
        var repository = new FakeOrderRepository { ThrowOnExportStart = new DataSourceUnavailableException(new Exception("x")) };

        await Assert.ThrowsAsync<AnalyticsUnavailableException>(() =>
            Service(repository).PrepareExportAsync(new OrderExploreFilter { StartDate = Jan1, EndDate = Dec31 }, CancellationToken.None));
        Assert.True(repository.ExportDisposed); // bağlantı sızmaz
    }

    [Fact]
    public async Task PrepareExportAsync_ValidatesFilter_BeforeOpeningReader()
    {
        var repository = new FakeOrderRepository();
        await Assert.ThrowsAsync<RequestValidationException>(() =>
            Service(repository).PrepareExportAsync(new OrderExploreFilter { StartDate = Jan1, EndDate = Dec31, Search = "x" }, CancellationToken.None));
        Assert.Null(repository.LastCriteria);
    }

    [Fact]
    public async Task CsvExport_StopsOnCancellation()
    {
        var repository = new FakeOrderRepository { ExportRows = 5 };
        await using var export = await Service(repository).PrepareExportAsync(new OrderExploreFilter { StartDate = Jan1, EndDate = Dec31 }, CancellationToken.None);
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => export.WriteToAsync(new MemoryStream(), cts.Token));
    }
}
