using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Xunit;
using ZoeNurAnalytics.API.Controllers;
using ZoeNurAnalytics.Entity.Diagnostics;

namespace ZoeNurAnalytics.Tests.Api;

public class SystemControllerTests
{
    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    [Fact]
    public void Ping_Returns200_WithOkStatusServiceNameAndServerTime()
    {
        var now = new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);
        var controller = new SystemController(new FixedTimeProvider(now));

        var result = controller.Ping();

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status200OK, ok.StatusCode);
        var body = Assert.IsType<SystemPingResponse>(ok.Value);
        Assert.Equal(SystemPingResponse.OkStatus, body.Status);
        Assert.Equal(SystemController.ServiceName, body.Service);
        Assert.Equal(now, body.ServerTimeUtc);
    }
}
