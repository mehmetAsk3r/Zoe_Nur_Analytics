using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;
using ZoeNurAnalytics.DataAccess.Errors;
using ZoeNurAnalytics.DataAccess.Repositories;
using ZoeNurAnalytics.Tests.Api;
using ZoeNurAnalytics.Tests.Business;

namespace ZoeNurAnalytics.Tests.WebUI;

/// <summary>
/// F8.2-B · CSV akışı BAŞLADIKTAN sonra oluşan bağlantı/okuma hatası (gerçek Kestrel, DB gerekmez). Beklenen:
/// 200 başlıkları gitmiş olsa bile istemci dosyayı TAMAMLANMIŞ almaz (bağlantı kesilir, chunked sonu gelmez); API ve WebUI
/// hatayı yalnız tür adıyla günlüğe yazar — hata mesajındaki bağlantı dizesi/şifre ve satır verisi günlüğe sızmaz.
/// Hatadan önce 1.000 satır yazılır: CSV 500 satırda bir boşaltıldığı için yanıt kesin olarak başlamıştır.
/// </summary>
public class CsvStreamFailureTests
{
    private const string Secret = "Password=SizintiTesti-7713";
    private const int RowsBeforeFailure = 1000;

    private static FakeOrderRepository FailingMidStream() => new()
    {
        ExportRows = RowsBeforeFailure,
        ThrowAfterExportRows = new DataSourceUnavailableException(new InvalidOperationException($"Server=gizli;{Secret}")),
    };

    private static Task<TestApiHost> StartApi(FakeOrderRepository orders, CapturingLoggerProvider logs) =>
        TestApiHost.StartAsync(TestApiHost.UnreachableConnectionString, "Production", services =>
        {
            services.AddSingleton<IOrderRepository>(orders);
            services.AddSingleton<IDashboardRepository>(new FakeDashboardRepository());
            services.AddSingleton<ISalesIntelligenceRepository>(new FakeSalesIntelligenceRepository());
            services.AddSingleton<ILoggerProvider>(logs);
        });

    /// <summary>İndirmeyi sonuna kadar okumayı dener: başlıklar geldi mi, gövde tamamlandı mı, kaç bayt alındı.</summary>
    private static async Task<(HttpStatusCode? Status, bool Completed, long Bytes)> Download(HttpClient client, string url)
    {
        HttpStatusCode? status = null;
        var counter = new CountingStream();
        try
        {
            using var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
            status = response.StatusCode;
            await response.Content.CopyToAsync(counter);
            return (status, true, counter.Length);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException)
        {
            return (status, false, counter.Length);
        }
    }

    [Fact]
    public async Task Api_FailureAfterStreamingStarted_AbortsConnection_AndLogsOnlyTheType()
    {
        var logs = new CapturingLoggerProvider();
        await using var api = await StartApi(FailingMidStream(), logs);

        var (status, completed, bytes) = await Download(api.Client, "/api/orders/export?startDate=2025-01-01&endDate=2025-12-31");

        Assert.Equal(HttpStatusCode.OK, status);          // akış başlamıştı (başlıklar gitti)
        Assert.True(bytes > 0, "Hata öncesi satırlar istemciye ulaşmalıydı (akış gerçekten başlamış olmalı).");
        Assert.False(completed, "Yarıda kalan CSV istemcide TAMAMLANMIŞ görünmemeli.");
        // Business, akış ortasındaki DataSourceUnavailableException'ı da AnalyticsUnavailableException'a çevirir (OrderCsvExport).
        Assert.Contains(logs.Entries, e => e.Contains("CSV yazımı yarıda kaldı (AnalyticsUnavailableException)", StringComparison.Ordinal));
        Assert.DoesNotContain(Secret, logs.AllText);
        Assert.DoesNotContain("Server=gizli", logs.AllText);
        Assert.DoesNotContain("CUST-", logs.AllText);     // satır verisi (müşteri no) günlüğe yazılmaz
    }

    [Fact]
    public async Task WebUi_UpstreamAbortMidStream_AbortsTheBrowserDownload_WithoutLeaking()
    {
        var apiLogs = new CapturingLoggerProvider();
        var webLogs = new CapturingLoggerProvider();
        await using var api = await StartApi(FailingMidStream(), apiLogs);
        await using var web = await TestWebUiHost.StartAsync(
            apiClient: CountingSystemApiClient.Connected(),
            apiBaseUrl: $"http://localhost:{api.Client.BaseAddress!.Port}/",
            configureBuilder: b => b.Services.AddSingleton<ILoggerProvider>(webLogs));

        var (status, completed, bytes) = await Download(web.Client, "/Orders/Export?range=all");

        Assert.Equal(HttpStatusCode.OK, status);          // WebUI başlıkları iletmişti
        Assert.True(bytes > 0);
        Assert.False(completed, "WebUI yarıda kalan akışı tarayıcıya tamamlanmış gibi iletmemeli.");
        Assert.Contains(webLogs.Entries, e => e.Contains("CSV akışı yarıda kesildi", StringComparison.Ordinal));
        foreach (var text in new[] { apiLogs.AllText, webLogs.AllText })
        {
            Assert.DoesNotContain(Secret, text);
            Assert.DoesNotContain("Server=gizli", text);
            Assert.DoesNotContain("CUST-", text);
        }
    }

    [Fact]
    public async Task Api_FailureBeforeFirstRow_StillReturnsProblemDetails_NotABrokenFile()
    {
        // Sınır davranışı korunuyor: ilk satırdan ÖNCEKİ hata akış başlamadan 503 olur (yarım dosya yok).
        var logs = new CapturingLoggerProvider();
        await using var api = await StartApi(new FakeOrderRepository
        {
            ExportRows = 0,
            ThrowAfterExportRows = new DataSourceUnavailableException(new InvalidOperationException(Secret)),
        }, logs);

        var response = await api.Client.GetAsync("/api/orders/export?startDate=2025-01-01&endDate=2025-12-31");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.DoesNotContain(Secret, await response.Content.ReadAsStringAsync());
        Assert.DoesNotContain(Secret, logs.AllText);
    }

    private sealed class CountingStream : Stream
    {
        private long _length;
        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
        public override long Length => _length;
        public override long Position { get => _length; set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => _length += count;
        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            _length += buffer.Length;
            return ValueTask.CompletedTask;
        }
    }
}
