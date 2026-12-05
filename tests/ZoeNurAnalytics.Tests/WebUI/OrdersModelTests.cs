using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Xunit;
using ZoeNurAnalytics.Business.Export;
using ZoeNurAnalytics.Business.Validation;
using ZoeNurAnalytics.Entity.Orders;
using ZoeNurAnalytics.WebUI.Models.Orders;

namespace ZoeNurAnalytics.Tests.WebUI;

/// <summary>
/// F8 WebUI modelleri — tarayıcı ve API gerektirmeyen sözleşmeler: URL ayrıştırma/üretme, API sorgusu, sayfalama penceresi,
/// il listesi, Türkçe metinler, Business ile etiket ve sınır eşliği, betik/görünüm kuralları (AGENTS.md motion kuralları).
/// </summary>
public class OrdersModelTests
{
    private static OrdersQuery Parse(string? range = null, string? start = null, string? end = null, string? city = null,
        string? status = null, string? q = null, string? min = null, string? max = null, string? sort = null, string? dir = null,
        string? page = null, string? size = null) =>
        OrdersQuery.Parse(range, start, end, city, status, q, min, max, sort, dir, page, size);

    // ---------- OrdersQuery ----------

    [Fact]
    public void Parse_ReturnsDefaults_WhenEverythingIsEmpty()
    {
        var q = Parse(city: " ", q: "   ");

        Assert.Empty(q.Errors);
        Assert.False(q.HasFilters);
        Assert.Equal((OrderSortField.Date, SortDirection.Desc, 1, 50), (q.Sort, q.Dir, q.Page, q.Size));
        Assert.Empty(q.ToRouteValues());
    }

    [Fact]
    public void Parse_ReadsEveryKey_AndTrimsSearch()
    {
        var q = Parse("custom", "2025-01-01", "2025-03-31", "34", "3", "  Ali Veli ", "100.5", "2000", "AMOUNT", "ASC", "3", "25");

        Assert.Empty(q.Errors);
        Assert.Equal((byte)34, q.City);
        Assert.Equal(OrderStatus.Delivered, q.Status);
        Assert.Equal("Ali Veli", q.Search);
        Assert.Equal(100.5m, q.MinAmount);
        Assert.Equal((OrderSortField.Amount, SortDirection.Asc, 3, 25), (q.Sort, q.Dir, q.Page, q.Size));
        Assert.True(q.HasFilters);
    }

    [Theory]
    [InlineData("city", "0")]
    [InlineData("city", "82")]
    [InlineData("city", "-1")]
    [InlineData("status", "0")]
    [InlineData("status", "6")]
    [InlineData("min", "1,5")]
    [InlineData("min", "1e3")]
    [InlineData("max", "-5")]
    [InlineData("start", "01.02.2025")]
    [InlineData("sort", "price")]
    [InlineData("dir", "up")]
    [InlineData("page", "1.5")]
    [InlineData("size", "33")]
    public void Parse_RecordsSyntaxError_InsteadOfIgnoringValue(string key, string value)
    {
        var q = key switch
        {
            "city" => Parse(city: value),
            "status" => Parse(status: value),
            "min" => Parse(min: value),
            "max" => Parse(max: value),
            "start" => Parse(start: value),
            "sort" => Parse(sort: value),
            "dir" => Parse(dir: value),
            "page" => Parse(page: value),
            _ => Parse(size: value),
        };

        Assert.Single(q.Errors);
    }

    [Fact]
    public void ToRouteValues_OmitsDefaults_AndPageOnlyWhenAsked()
    {
        var q = Parse(range: "30d", status: "4", sort: "date", dir: "desc", page: "7", size: "50");

        Assert.Equal(new Dictionary<string, string> { ["range"] = "30d", ["status"] = "4", ["page"] = "7" }, q.ToRouteValues());
        Assert.False(q.ToRouteValues(includePage: false).ContainsKey("page"));
    }

    [Fact]
    public void Url_EscapesTurkishCharactersAndReservedSymbols()
    {
        var url = OrdersQuery.Url("/Orders", new Dictionary<string, string> { ["q"] = "Şule & Öz=1", ["city"] = "6" });

        Assert.Equal("/Orders?q=%C5%9Eule%20%26%20%C3%96z%3D1&city=6", url);
        Assert.Equal("/Orders", OrdersQuery.Url("/Orders", new Dictionary<string, string>()));
    }

    [Fact]
    public void ToApiQuery_UsesApiNames_InvariantDecimals_AndPagingOnlyForList()
    {
        var previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR"); // virgül ondalıklı kültürde bile nokta
        try
        {
            var q = Parse(city: "6", status: "2", q: "ZN-2025", min: "10.25", max: "99", sort: "customer", dir: "asc", page: "2", size: "100");

            var list = q.ToApiQuery(new DateOnly(2025, 1, 1), new DateOnly(2025, 12, 31), includePaging: true);
            var csv = q.ToApiQuery(new DateOnly(2025, 1, 1), new DateOnly(2025, 12, 31), includePaging: false);

            Assert.Equal("startDate=2025-01-01&endDate=2025-12-31&cityId=6&status=2&search=ZN-2025&minAmount=10.25&maxAmount=99"
                + "&sortBy=Customer&sortDir=Asc&pageNumber=2&pageSize=100", list);
            Assert.DoesNotContain("pageNumber", csv);
            Assert.DoesNotContain("pageSize", csv);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void SortKeys_CoverEveryApiSortField_ExactlyOnce()
    {
        Assert.Equal(Enum.GetValues<OrderSortField>().OrderBy(f => f), OrdersQuery.SortKeys.Select(k => k.Field).OrderBy(f => f));
        Assert.Equal(OrdersQuery.SortKeys.Count, OrdersQuery.SortKeys.Select(k => k.Key).Distinct().Count());
    }

    // ---------- Business ile eşlik (tek doğruluk kaynağı) ----------

    [Fact]
    public void PageSizesAndExportLimit_MatchBusinessValidation()
    {
        Assert.Equal(ValidationLimits.AllowedPageSizes, OrdersQuery.PageSizes);
        Assert.Contains(OrdersQuery.DefaultPageSize, ValidationLimits.AllowedPageSizes);
        Assert.Equal(ValidationLimits.MaxExportRows, OrdersViewModelFactory.ExportRowLimit);
    }

    public static TheoryData<OrderStatus, PaymentMethod, PaymentStatus, CustomerSegment> LabelCombos()
    {
        var data = new TheoryData<OrderStatus, PaymentMethod, PaymentStatus, CustomerSegment>();
        var methods = Enum.GetValues<PaymentMethod>();
        var payments = Enum.GetValues<PaymentStatus>();
        var segments = Enum.GetValues<CustomerSegment>();
        var i = 0;
        foreach (var status in Enum.GetValues<OrderStatus>())
        {
            data.Add(status, methods[i % methods.Length], payments[i % payments.Length], segments[i % segments.Length]);
            i++;
        }
        // Kalan yöntem/ödeme durumları da en az bir kez görülsün.
        for (; i < Math.Max(methods.Length, payments.Length); i++)
        {
            data.Add(OrderStatus.Delivered, methods[i % methods.Length], payments[i % payments.Length], segments[i % segments.Length]);
        }
        return data;
    }

    [Theory]
    [MemberData(nameof(LabelCombos))]
    public void ScreenLabels_EqualCsvLabels(OrderStatus status, PaymentMethod method, PaymentStatus payment, CustomerSegment segment)
    {
        var line = OrderCsvFormat.Line(new OrderExportRowDto("ZN-2025-0000001", new DateTime(2025, 1, 1), "CUST-000001", "Ali Veli",
            segment, 6, "Ankara", status, method, payment, 1m, 0m, 0m, 1m)).Split(OrderCsvFormat.Separator);

        // Ekranda görülen ile indirilen dosya aynı kelimeyi kullanır (docs/database-schema.md adları).
        Assert.Equal(OrderText.Segment(segment).Text, line[4]);
        Assert.Equal(OrderText.Status(status), line[7]);
        Assert.Equal(OrderText.PaymentMethod(method), line[8]);
        Assert.Equal(OrderText.PaymentStatus(payment).Text, line[9]);
    }

    // ---------- İller ----------

    [Fact]
    public void TurkishCities_Has81UniquePlates_AndUniqueNames()
    {
        Assert.Equal(81, TurkishCities.ByPlate.Count);
        Assert.Equal(Enumerable.Range(1, 81).Select(i => (byte)i), TurkishCities.ByPlate.Select(c => c.Id));
        Assert.Equal(81, TurkishCities.ByPlate.Select(c => c.Name).Distinct().Count());
        Assert.False(TurkishCities.Contains(0));
        Assert.False(TurkishCities.Contains(82));
        Assert.Equal("İstanbul", TurkishCities.Name(34));
    }

    [Fact]
    public void TurkishCities_Alphabetical_FollowsTurkishAlphabet()
    {
        var names = TurkishCities.Alphabetical.Select(c => c.Name).ToList();

        Assert.Equal("Adana", names[0]);
        Assert.Equal("Zonguldak", names[^1]);
        Assert.True(names.IndexOf("Çanakkale") > names.IndexOf("Bursa"));    // Ç, C'den sonra; D'den önce
        Assert.True(names.IndexOf("Çorum") < names.IndexOf("Denizli"));
        Assert.True(names.IndexOf("Iğdır") < names.IndexOf("Isparta"));
        Assert.True(names.IndexOf("Isparta") < names.IndexOf("İstanbul"));   // I, İ'den önce
        Assert.True(names.IndexOf("Şanlıurfa") > names.IndexOf("Sivas"));
    }

    // ---------- Türkçe metinler ----------

    [Theory]
    [InlineData("Selin Kaya", "SK")]
    [InlineData("şule öztürk", "ŞÖ")]
    [InlineData("ibrahim  ılgaz", "İI")]
    [InlineData("Ayşe Nur Demir", "AD")]
    [InlineData("Ece", "EC")]
    [InlineData("i", "İ")]
    [InlineData("   ", "?")]
    public void Initials_UseTurkishUppercase(string name, string expected) => Assert.Equal(expected, OrderText.Initials(name));

    [Fact]
    public void Dates_UseTurkishMonthNames_AndTwoDigitPlate()
    {
        var at = new DateTime(2024, 11, 13, 7, 5, 9);

        Assert.Equal("13 Kas 2024", OrderText.ShortDate(at));
        Assert.Equal("07:05:09", OrderText.Time(at));
        Assert.Equal("13 Kasım 2024, 07:05", OrderText.LongDateTime(at));
        Assert.Equal("06", OrderText.Plate(6));
        Assert.Equal("81", OrderText.Plate(81));
    }

    // ---------- Sayfalama penceresi ----------

    private static OrderExplorePage Page(int number, int size, int total) => new(
        [], number, size, total, total == 0 ? 0 : (total + size - 1) / size,
        new OrderExploreSummaryDto(total, 0m, null, 0, 0, 0, null));

    [Fact]
    public void Pagination_SinglePage_HasNoNavigationLinks()
    {
        var links = OrdersViewModelFactory.BuildPagination(Parse(), Page(1, 50, 12)).Links!;

        Assert.Null(links.FirstUrl);
        Assert.Null(links.PreviousUrl);
        Assert.Null(links.NextUrl);
        Assert.Null(links.LastUrl);
        Assert.Equal([1], links.Pages.Select(p => p.Number));
    }

    [Theory]
    [InlineData(1, "1 2 … 20")]
    [InlineData(2, "1 2 3 … 20")]
    [InlineData(4, "1 … 3 4 5 … 20")]
    [InlineData(19, "1 … 18 19 20")]
    [InlineData(20, "1 … 19 20")]
    public void Pagination_Window_ShowsNeighbours_FirstAndLast(int current, string expected)
    {
        var links = OrdersViewModelFactory.BuildPagination(Parse(page: current.ToString(CultureInfo.InvariantCulture)), Page(current, 50, 1000)).Links!;

        Assert.Equal(expected, string.Join(" ", links.Pages.Select(p => p.Number?.ToString(CultureInfo.InvariantCulture) ?? "…")));
        Assert.Single(links.Pages, p => p.IsCurrent);
        Assert.Equal(current > 1, links.PreviousUrl is not null);
        Assert.Equal(current < 20, links.NextUrl is not null);
    }

    [Fact]
    public void Pagination_SizeLinks_ResetToFirstPage_AndKeepFilters()
    {
        var links = OrdersViewModelFactory.BuildPagination(Parse(status: "3", page: "5", size: "25"), Page(5, 25, 1000)).Links!;

        Assert.Equal(["/Orders?status=3", "/Orders?status=3&size=100"],
            links.Sizes.Where(s => !s.IsCurrent).Select(s => s.Url));
        Assert.Equal("/Orders?status=3&size=25&page=40", links.LastUrl);
        Assert.Equal("/Orders?status=3&size=25", links.FirstUrl);
    }

    // ---------- Betik ve görünüm kuralları (AGENTS.md · F7.1 motion) ----------

    private static readonly string WebUi = TestWebUiHost.WebUiProjectDirectory;

    private static string Code(string js) => Regex.Replace(Regex.Replace(js, @"/\*.*?\*/", "", RegexOptions.Singleline), @"(?m)^\s*//.*$", "");

    [Fact]
    public void OrdersScript_BindsThroughMotionEngine_AndParsesFragmentsSafely()
    {
        var code = Code(File.ReadAllText(Path.Combine(WebUi, "wwwroot", "js", "orders", "orders-explorer.js"), Encoding.UTF8));

        Assert.Contains("M.register(", code);
        Assert.True(code.IndexOf("M.bind(", StringComparison.Ordinal) > code.IndexOf("M.register(", StringComparison.Ordinal));
        Assert.DoesNotContain("addEventListener(", code);
        Assert.DoesNotContain("innerHTML", code);
        Assert.DoesNotContain("insertAdjacentHTML", code);
        Assert.DoesNotContain("eval(", code);
        Assert.DoesNotContain("new Function(", code);
        Assert.DoesNotMatch(@"https?://", code);
        Assert.Contains("DOMParser", code);            // parça betik çalıştırmadan ayrıştırılır
        Assert.Contains("AbortController", code);      // zaman aşımı + yarış koruması
        Assert.Contains("X-ZN-Fragment", code);
    }

    public static TheoryData<string> OrderViews()
    {
        var data = new TheoryData<string>();
        foreach (var file in Directory.GetFiles(Path.Combine(WebUi, "Views", "Orders"), "*.cshtml"))
        {
            data.Add(Path.GetFileName(file));
        }
        return data;
    }

    [Theory]
    [MemberData(nameof(OrderViews))]
    public void OrderViews_HaveNoRawHtml_NoInlineStyleBlocks_NoKeyframes(string file)
    {
        var text = File.ReadAllText(Path.Combine(WebUi, "Views", "Orders", file), Encoding.UTF8);

        Assert.DoesNotContain("Html.Raw(", text);
        Assert.DoesNotContain("<style", text);
        Assert.DoesNotContain("@keyframes", text);
        Assert.DoesNotContain("style=\"", text);
        Assert.DoesNotMatch(@"<script(?![^>]*\bsrc=)", text); // satır içi betik yok (CSP)
    }

    [Fact]
    public void OrderViews_AreAllCovered()
    {
        Assert.Equal(
            ["Detail.cshtml", "Index.cshtml", "_OrderDetail.cshtml", "_OrderDetailSkeleton.cshtml", "_OrdersFilter.cshtml", "_OrdersTable.cshtml"],
            Directory.GetFiles(Path.Combine(WebUi, "Views", "Orders"), "*.cshtml").Select(Path.GetFileName).Order(StringComparer.Ordinal));
    }
}
