using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using ZoeNurAnalytics.DataAccess.Errors;
using ZoeNurAnalytics.DataAccess.Repositories;
using ZoeNurAnalytics.Entity.Orders;
using ZoeNurAnalytics.Tests.Api;
using ZoeNurAnalytics.Tests.Business;

namespace ZoeNurAnalytics.Tests.WebUI;

/// <summary>
/// F8 Sipariş Yönetimi — UÇTAN UCA (veritabanı hariç): gerçek WebUI (Kestrel + Razor + Typed HttpClient) → gerçek API
/// (Kestrel + Business + doğrulama + hız sınırı) → repository test çifti. "API kapalı" senaryosu ulaşılamayan adresle.
/// </summary>
public class OrdersPageTests
{
    private sealed class Stack : IAsyncDisposable
    {
        public required TestApiHost Api { get; init; }
        public required TestWebUiHost Web { get; init; }
        public required FakeOrderRepository Orders { get; init; }

        public async ValueTask DisposeAsync()
        {
            await Web.DisposeAsync();
            await Api.DisposeAsync();
        }
    }

    private static async Task<Stack> Start(FakeOrderRepository? orders = null)
    {
        orders ??= new FakeOrderRepository();
        var api = await TestApiHost.StartAsync(TestApiHost.UnreachableConnectionString, "Production", services =>
        {
            services.AddSingleton<IOrderRepository>(orders);
            services.AddSingleton<IDashboardRepository>(new FakeDashboardRepository());
            services.AddSingleton<ISalesIntelligenceRepository>(new FakeSalesIntelligenceRepository());
        });
        // API'nin AllowedHosts kuralı "localhost": WebUI'nin Typed HttpClient'ı da bu adla bağlanmalı (127.0.0.1 → 400).
        var apiBase = $"http://localhost:{api.Client.BaseAddress!.Port}/";
        var web = await TestWebUiHost.StartAsync(apiClient: CountingSystemApiClient.Connected(), apiBaseUrl: apiBase);
        return new Stack { Api = api, Web = web, Orders = orders };
    }

    private static async Task<string> Html(Stack stack, string url, HttpStatusCode expected = HttpStatusCode.OK)
    {
        var response = await stack.Web.Client.GetAsync(url);
        Assert.Equal(expected, response.StatusCode);
        return await response.Content.ReadAsStringAsync();
    }

    private static int Count(string html, string text) => Regex.Matches(html, Regex.Escape(text)).Count;

    /// <summary>Stitch taslaklarındaki örnek içerik (WebUiPageTests'teki iskelet listesiyle aynı) — canlı ekrana asla gelmez.</summary>
    private static readonly string[] DesignPlaceholders = ["CANLI VERİ AKIŞI", "Hakan Yılmaz", "Big Data Engine", "Son güncelleme", "2.450.000"];

    // ---------- F8.2-B: sahte içerik ve yüzde (F8'de iskelet testinden çıkan /Orders kapsamı) ----------

    [Fact]
    public async Task Index_ApiDown_ShowsNoDesignPlaceholders_AndNoPercentages()
    {
        await using var web = await TestWebUiHost.StartAsync(apiClient: CountingSystemApiClient.Connected());

        var html = await (await web.Client.GetAsync("/Orders")).Content.ReadAsStringAsync();

        Assert.All(DesignPlaceholders, fake => Assert.DoesNotContain(fake, html));
        Assert.DoesNotMatch(@"%\s?\d", html);       // oran yok (R11 dahil) — veri yokken uydurma yüzde basılmaz
        Assert.DoesNotMatch(@"₺\s?\d", html);
        Assert.DoesNotContain("<tbody", html);       // satır yok
    }

    [Fact]
    public async Task Index_WithData_ShowsOnlyApiValues_NoDesignPlaceholders_PercentOnlyFromApiData()
    {
        await using var stack = await Start(new FakeOrderRepository { Totals = new(130, 26_000.00m, 90, 6, 4) });

        var html = await Html(stack, "/Orders");
        var detail = await Html(stack, "/Orders/Detail/1", HttpStatusCode.NotFound);   // test çiftinde detay yok → 404 sayfası

        Assert.All(DesignPlaceholders, fake => Assert.DoesNotContain(fake, html));
        Assert.All(DesignPlaceholders, fake => Assert.DoesNotContain(fake, detail));
        // Görünür yüzdelerin ikisi de API verisinden türer, başka yüzde uydurulmaz:
        //   %0,01 = "Genel veri tabanındaki payı" 130 / 2.000.000 (özet ÷ kapsam) · %90,0 = R11: 90 / (90 + 6 + 4).
        var text = Regex.Replace(Regex.Replace(html, "<script.*?</script>", " ", RegexOptions.Singleline), "<[^>]+>", " ");
        Assert.Equal(["%0,01", "%90,0"], Regex.Matches(text, @"%\s?\d[\d.,]*").Select(m => m.Value).Distinct().Order(StringComparer.Ordinal).ToArray());
    }

    // ---------- Veri akışı ----------

    [Fact]
    public async Task Index_RendersRowsSummaryAndPagination_FromTheApi()
    {
        await using var stack = await Start(new FakeOrderRepository { Totals = new(130, 26_000.00m, 90, 6, 4) });

        var html = await Html(stack, "/Orders?city=34&size=25&page=2");

        Assert.Equal(3, Count(html, "data-zn-order-row="));
        Assert.Equal(4, Count(html, "data-kpi-state=\"Ready\""));
        Assert.Contains("130", html);                       // Filtrelenen Sonuç
        Assert.Contains("₺26.000", html);                   // Hacim
        Assert.Contains("₺200,00", html);                   // Ortalama
        Assert.Contains("%90,0", html);                     // R11: 90 / (90 + 4 + 6)
        Assert.Contains("Toplam <strong>130</strong> kayıttan", html);
        Assert.Contains("aria-current=\"page\"", html);
        // API'ye giden filtre: il, sayfa, boyut; tarih ytd = veri setinin son yılı (D84)
        var c = stack.Orders.LastCriteria!;
        Assert.Equal((byte)34, c.CityId);
        Assert.Equal(new DateOnly(2026, 1, 1), c.StartDate);
        Assert.Equal(new DateOnly(2026, 11, 30), c.EndDate);
        Assert.Equal((2, 25), stack.Orders.LastPage);
        Assert.Equal(1, stack.Orders.ExploreCalls); // tek istek
    }

    [Fact]
    public async Task Index_ApiDown_ShowsUnavailableStates_AndNoValues()
    {
        await using var web = await TestWebUiHost.StartAsync(apiClient: CountingSystemApiClient.Connected());

        var html = await (await web.Client.GetAsync("/Orders")).Content.ReadAsStringAsync();

        Assert.DoesNotContain("data-kpi-state=\"Ready\"", html);
        Assert.DoesNotContain("data-zn-order-row", html);
        Assert.Contains("data-state=\"Unavailable\"", html);
        Assert.DoesNotMatch(@"₺\s?\d", html);
        Assert.Contains("Raporu Dışa Aktar", html);
        Assert.DoesNotContain("data-zn-export ", html); // CSV bağlantısı yok, düğme pasif
    }

    [Theory]
    [InlineData("/Orders?city=abc", "İl seçimi geçersiz")]
    [InlineData("/Orders?status=9", "Sipariş durumu geçersiz")]
    [InlineData("/Orders?min=1.000,5", "En düşük tutar geçersiz")]
    [InlineData("/Orders?sort=price", "Sıralama alanı geçersiz")]
    [InlineData("/Orders?size=10", "Sayfa başına kayıt 25, 50 ya da 100")]
    [InlineData("/Orders?page=0", "Sayfa numarası geçersiz")]
    public async Task Index_InvalidUrlSyntax_IsExplained_AndApiIsNotCalled(string url, string message)
    {
        await using var stack = await Start();

        var html = await Html(stack, url);

        Assert.Contains(message, html);
        Assert.Contains("data-zn-filter-error", html);
        Assert.Equal(0, stack.Orders.ExploreCalls);
    }

    [Fact]
    public async Task Index_BusinessRejection_ShowsApiMessage()
    {
        await using var stack = await Start();

        var html = await Html(stack, "/Orders?q=a");

        Assert.Contains("Müşteri adı araması en az 2 karakter olmalıdır.", html);
        Assert.Contains("Filtre reddedildi", html);
        Assert.Equal(0, stack.Orders.ExploreCalls);
    }

    [Fact]
    public async Task Index_EmptyResult_ShowsEmptyState_AndPassiveExport()
    {
        await using var stack = await Start(new FakeOrderRepository { ExploreRows = 0, Totals = new(0, 0m, 0, 0, 0) });

        var html = await Html(stack, "/Orders?status=5&q=Yok%20Boyle");

        Assert.Contains("data-state=\"Empty\"", html);
        Assert.Contains("Seçilen filtrelere uyan sipariş bulunamadı", html);
        Assert.Contains("Dışa aktarılacak kayıt yok", html);
        Assert.Contains("Sipariş olmadığı için ortalama hesaplanmaz.", html); // tanımsız ortalama uydurulmaz
    }

    [Fact]
    public async Task Index_EncodesUserInput_NoScriptInjection()
    {
        await using var stack = await Start();

        var html = await Html(stack, "/Orders?q=%3Cscript%3Ealert(1)%3C%2Fscript%3E");

        Assert.DoesNotContain("<script>alert(1)</script>", html);
        Assert.Contains("&lt;script&gt;alert(1)&lt;/script&gt;", html);
    }

    // ---------- Filtre, çip, sıralama, sayfalama bağlantıları ----------

    [Fact]
    public async Task Index_FilterChipsAndReset_KeepDateSortAndSize()
    {
        await using var stack = await Start();

        var html = await Html(stack, "/Orders?range=30d&city=6&status=3&q=Ali&sort=amount&dir=asc&size=25");

        Assert.Contains("İl: Ankara", html);
        Assert.Contains("Durum: Teslim Edildi", html);
        Assert.Contains("Arama: Ali", html);
        // Çip yalnız kendi filtresini kaldırır; tarih, sıralama, boyut korunur
        Assert.Contains("href=\"/Orders?range=30d&amp;status=3&amp;q=Ali&amp;sort=amount&amp;dir=asc&amp;size=25\"", html);
        // Temizle: il/durum/arama düşer
        Assert.Contains("href=\"/Orders?range=30d&amp;sort=amount&amp;dir=asc&amp;size=25\" data-zn-filter-link data-zn-filter-reset", html);
        // Form gizli alanları: tarih + sıralama + boyut (sayfa yok)
        Assert.Contains("<input type=\"hidden\" name=\"range\" value=\"30d\" />", html);
        Assert.Contains("<input type=\"hidden\" name=\"sort\" value=\"amount\" />", html);
        Assert.DoesNotContain("name=\"page\"", html);
        // Başlıktaki tarih sekmeleri diğer filtreleri korur
        Assert.Contains("/Orders?city=6&amp;status=3&amp;q=Ali&amp;sort=amount&amp;dir=asc&amp;size=25&amp;range=7d", html);
    }

    [Fact]
    public async Task Index_SortHeaders_ExposeAriaSort_AndToggleDirection()
    {
        await using var stack = await Start();

        var html = await Html(stack, "/Orders?sort=amount");

        Assert.Contains("aria-sort=\"descending\"", html);
        Assert.Equal(3, Count(html, "aria-sort=\"none\" class=\"px-3")); // sıralanabilir ama etkin olmayan 3 kolon
        Assert.Contains("href=\"/Orders?sort=amount&amp;dir=asc\"", html);   // aynı kolon → yön döner
        Assert.Contains("href=\"/Orders?sort=orderNo&amp;dir=asc\"", html);  // yeni kolon → doğal yön
        Assert.Contains("href=\"/Orders\" data-zn-filter-link data-zn-sort", html); // tarih azalan = varsayılan → kısa URL
    }

    [Fact]
    public async Task Index_Pagination_LinksFirstPrevNumbersNextLast_AndSizes()
    {
        await using var stack = await Start(new FakeOrderRepository { Totals = new(1_000, 1m, 0, 0, 0) });

        var html = await Html(stack, "/Orders?page=10");

        foreach (var page in new[] { 1, 9, 11, 20 })
        {
            Assert.Contains($"href=\"/Orders?page={page}\"".Replace("?page=1\"", "\""), html);
        }
        Assert.Contains("aria-label=\"İlk sayfa\"", html);
        Assert.Contains("aria-label=\"Son sayfa\"", html);
        Assert.Contains("<span class=\"sr-only\">Sayfa </span>10", html);
        Assert.Equal(2, Count(html, ">…<"));
        Assert.Contains("href=\"/Orders?size=25\"", html);   // boyut değişince sayfa 1
        Assert.Contains("href=\"/Orders?size=100\"", html);
    }

    // ---------- Detay ----------

    private static OrderDetailDto Detail(OrderStatus status = OrderStatus.Cancelled) => new(
        7, "ZN-2025-0000007", new DateTime(2025, 6, 1, 14, 32, 0), status, null, null,
        100m, 10m, 0m, 90m, "Bağdat Cad. No:1", 34, "İstanbul", "Marmara", 1, "CUST-000001", "şule öztürk", "s@example.com",
        CustomerSegment.Corporate,
        new OrderPaymentDto(PaymentMethod.CashOnDelivery, PaymentStatus.Cancelled, 90m, null, null),
        [new OrderLineDto(1, 5, "SKU-1", "Ürün <b>", "Kategori", 2, 50m, 100m)]);

    [Fact]
    public async Task Detail_Fragment_HasNoLayout_AndRealFieldsOnly()
    {
        await using var stack = await Start(new FakeOrderRepository { Detail = Detail() });
        using var request = new HttpRequestMessage(HttpMethod.Get, "/Orders/Detail/7");
        request.Headers.Add("X-ZN-Fragment", "1");

        var response = await stack.Web.Client.SendAsync(request);
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.DoesNotContain("<html", html);
        Assert.Contains("data-zn-detail-title=\"ZN-2025-0000007\"", html);
        Assert.Contains("ŞÖ", html);                                   // Türkçe baş harfler
        Assert.Contains("Ürün &lt;b&gt;", html);                       // kodlanmış
        Assert.Contains("Ücretsiz", html);                              // kargo 0
        Assert.Contains("−₺10,00", html);                               // indirim
        Assert.Contains("Güncel durum: İptal", html);                   // iptal zamanı uydurulmaz
        Assert.Single(Regex.Matches(html, "<time "));                   // yalnız sipariş anı kayıtlı
        Assert.DoesNotContain("Kargoya verildi", html);
        Assert.DoesNotContain("PDF", html);
        Assert.Contains("no-store", response.Headers.CacheControl?.ToString());
    }

    [Fact]
    public async Task Detail_FullPage_WithoutJavaScript()
    {
        await using var stack = await Start(new FakeOrderRepository { Detail = Detail(OrderStatus.Delivered) });

        var html = await Html(stack, "/Orders/Detail/7");

        Assert.Contains("<html", html);
        Assert.Contains("Sipariş listesi", html);
        Assert.Contains("ZN-2025-0000007", html);
    }

    [Fact]
    public async Task Detail_Missing_Returns404Fragment()
    {
        await using var stack = await Start(new FakeOrderRepository { Detail = null });
        using var request = new HttpRequestMessage(HttpMethod.Get, "/Orders/Detail/99");
        request.Headers.Add("X-ZN-Fragment", "1");

        var response = await stack.Web.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("Sipariş bulunamadı", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Detail_ApiDown_Returns503Fragment_WithRetry()
    {
        await using var web = await TestWebUiHost.StartAsync(apiClient: CountingSystemApiClient.Connected());
        using var request = new HttpRequestMessage(HttpMethod.Get, "/Orders/Detail/5");
        request.Headers.Add("X-ZN-Fragment", "1");

        var response = await web.Client.SendAsync(request);
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Contains("data-zn-detail-state=\"Unavailable\"", html);
        Assert.Contains("zn-retry", html);
    }

    // ---------- CSV vekili ----------

    [Fact]
    public async Task Export_ProxiesCsvStream_WithFiltersAndHeaders()
    {
        await using var stack = await Start(new FakeOrderRepository { ExportRows = 2 });

        var response = await stack.Web.Client.GetAsync("/Orders/Export?range=all&status=3&sort=amount&dir=asc");
        var bytes = await response.Content.ReadAsByteArrayAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/csv", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("attachment", response.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Equal("zonurix-siparisler_20231201-20261130.csv", response.Content.Headers.ContentDisposition?.FileName);
        Assert.Equal("10000", response.Headers.GetValues("X-Export-Row-Limit").Single());
        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, bytes[..3]);
        Assert.Equal(4, Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3).Split("\r\n").Length);
        var c = stack.Orders.LastCriteria!;
        Assert.Equal((OrderStatus.Delivered, OrderSortField.Amount, SortDirection.Asc), (c.Status!.Value, c.SortBy, c.SortDir));
        Assert.Equal(new DateOnly(2023, 12, 1), c.StartDate);
    }

    [Fact]
    public async Task Export_RateLimited_RedirectsBackWithMessage()
    {
        await using var stack = await Start(new FakeOrderRepository { ExportRows = 1 });

        HttpResponseMessage last = null!;
        for (var i = 0; i < 11; i++)
        {
            last = await stack.Web.Client.GetAsync("/Orders/Export?status=3");
        }

        Assert.Equal(HttpStatusCode.Redirect, last.StatusCode);
        Assert.Equal("/Orders?status=3&exportError=limit", last.Headers.Location!.OriginalString.Replace(stack.Web.Client.BaseAddress!.ToString().TrimEnd('/'), ""));
        var html = await Html(stack, "/Orders?status=3&exportError=limit");
        Assert.Contains("data-zn-export-alert", html);
        Assert.Contains("dakikada en fazla 10", html);
    }

    [Fact]
    public async Task Export_InvalidOrUnavailable_RedirectsWithCode()
    {
        await using (var stack = await Start())
        {
            var bad = await stack.Web.Client.GetAsync("/Orders/Export?q=x");
            Assert.Equal(HttpStatusCode.Redirect, bad.StatusCode);
            Assert.EndsWith("exportError=invalid", bad.Headers.Location!.OriginalString);
        }
        await using (var stack = await Start(new FakeOrderRepository { ThrowOnExportStart = new DataSourceUnavailableException(new Exception("x")) }))
        {
            var down = await stack.Web.Client.GetAsync("/Orders/Export");
            Assert.EndsWith("exportError=unavailable", down.Headers.Location!.OriginalString);
        }
    }

    [Fact]
    public async Task Index_UnknownExportErrorCode_IsIgnored()
    {
        await using var stack = await Start();
        var html = await Html(stack, "/Orders?exportError=%3Cb%3Ehack");
        Assert.DoesNotContain("data-zn-export-alert", html);
        Assert.DoesNotContain("<b>hack", html);
    }

    [Fact]
    public async Task Index_ExportLink_CarriesFilters_WithoutPaging_AndWarnsAboveLimit()
    {
        await using var stack = await Start(new FakeOrderRepository { Totals = new(25_000, 1m, 0, 0, 0) });

        var html = await Html(stack, "/Orders?status=3&page=4&size=100&sort=amount");

        Assert.Contains("href=\"/Orders/Export?status=3&amp;sort=amount\" data-zn-export", html);
        Assert.Contains("CSV en fazla 10.000 satır içerir", html);
    }

    [Fact]
    public async Task Index_LoadsOrdersScript_AndDrawerTemplates_NoChartJs()
    {
        await using var stack = await Start();
        var html = await Html(stack, "/Orders");

        Assert.Contains("/js/orders/orders-explorer.js", html);
        Assert.Contains("data-zn-detail-template=\"loading\"", html);
        Assert.Contains("data-zn-detail-template=\"unavailable\"", html);
        Assert.Contains("data-zn-detail-template=\"timeout\"", html);
        Assert.Contains("id=\"order-detail-drawer\"", html);
        Assert.DoesNotContain("chart.umd.min.js", html);
        Assert.Contains("data-zn-detail-timeout=\"10000\"", html); // TimeoutSeconds 5 (test) + 5 sn pay
    }

    [Fact]
    public async Task Dashboard_ExportButton_IsPassive_WithReason()
    {
        await using var stack = await Start();
        var html = await Html(stack, "/");
        Assert.Contains("Pasif", html);
        Assert.Contains("Sipariş listesi CSV olarak Sipariş Yönetimi ekranından indirilir.", html);
        Assert.DoesNotContain("data-zn-export ", html);
    }
}
