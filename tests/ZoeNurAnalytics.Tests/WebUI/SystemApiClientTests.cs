using System.Net;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using ZoeNurAnalytics.WebUI.Services.Api;

namespace ZoeNurAnalytics.Tests.WebUI;

public class SystemApiClientTests
{
    private const string BaseUrl = "https://localhost:7110/";

    /// <summary>Gerçek ağa çıkmadan HttpClient'a istenen davranışı verdirir.</summary>
    private sealed class StubHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        public Uri? LastRequestUri { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastRequestUri = request.RequestUri;
            return send(request, cancellationToken);
        }
    }

    private static (SystemApiClient Client, StubHandler Handler) CreateClient(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send,
        TimeSpan? timeout = null)
    {
        var handler = new StubHandler(send);
        var http = new HttpClient(handler)
        {
            BaseAddress = new Uri(BaseUrl),
            Timeout = timeout ?? TimeSpan.FromSeconds(10)
        };
        return (new SystemApiClient(http, NullLogger<SystemApiClient>.Instance), handler);
    }

    private static Task<HttpResponseMessage> Respond(HttpStatusCode code, string body, string mediaType = "application/json") =>
        Task.FromResult(new HttpResponseMessage(code) { Content = new StringContent(body, Encoding.UTF8, mediaType) });

    [Fact]
    public async Task PingAsync_ReturnsConnected_WhenApiAnswersOk()
    {
        var (client, handler) = CreateClient((_, _) => Respond(HttpStatusCode.OK,
            """{"status":"ok","service":"ZoeNurAnalytics.API","serverTimeUtc":"2026-12-01T10:00:00+00:00"}"""));

        var result = await client.PingAsync();

        Assert.Equal(ApiConnectionStatus.Connected, result.Status);
        Assert.True(result.IsConnected);
        Assert.NotNull(result.Response);
        Assert.Equal("ZoeNurAnalytics.API", result.Response!.Service);
        Assert.Equal(new Uri(BaseUrl + SystemApiClient.PingPath), handler.LastRequestUri);
    }

    [Fact]
    public async Task PingAsync_ReturnsUnavailable_WhenApiIsDown()
    {
        var (client, _) = CreateClient((_, _) => throw new HttpRequestException("Bağlantı reddedildi."));

        var result = await client.PingAsync();

        Assert.Equal(ApiConnectionStatus.Unavailable, result.Status);
        Assert.False(result.IsConnected);
        Assert.Null(result.Response);
    }

    [Fact]
    public async Task PingAsync_ReturnsTimeout_WhenHttpClientTimeoutElapses()
    {
        var (client, _) = CreateClient(async (_, ct) =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            return new HttpResponseMessage(HttpStatusCode.OK);
        }, timeout: TimeSpan.FromMilliseconds(200));

        var result = await client.PingAsync();

        Assert.Equal(ApiConnectionStatus.Timeout, result.Status);
    }

    [Fact]
    public async Task PingAsync_PropagatesCancellation_WhenCallerCancels()
    {
        var (client, _) = CreateClient(async (_, ct) =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.PingAsync(cts.Token));
    }

    [Fact]
    public async Task PingAsync_ReturnsInvalidResponse_OnServerError()
    {
        var (client, _) = CreateClient((_, _) => Respond(HttpStatusCode.InternalServerError, """{"title":"error"}"""));

        var result = await client.PingAsync();

        Assert.Equal(ApiConnectionStatus.InvalidResponse, result.Status);
        Assert.Contains("500", result.Message);
    }

    [Theory]
    [InlineData("{ bozuk json", "application/json")]
    [InlineData("null", "application/json")]
    [InlineData("""{"status":"down","service":"x","serverTimeUtc":"2026-12-01T10:00:00+00:00"}""", "application/json")]
    [InlineData("<html><body>Hata</body></html>", "text/html")]
    public async Task PingAsync_ReturnsInvalidResponse_OnUnexpectedBody(string body, string mediaType)
    {
        var (client, _) = CreateClient((_, _) => Respond(HttpStatusCode.OK, body, mediaType));

        var result = await client.PingAsync();

        Assert.Equal(ApiConnectionStatus.InvalidResponse, result.Status);
        Assert.Null(result.Response);
    }
}
