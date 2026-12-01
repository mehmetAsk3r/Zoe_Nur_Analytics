using Microsoft.AspNetCore.Mvc;
using ZoeNurAnalytics.Entity.Diagnostics;

namespace ZoeNurAnalytics.API.Controllers;

[ApiController]
[Route("api/system")]
public sealed class SystemController : ControllerBase
{
    public const string ServiceName = "ZoeNurAnalytics.API";

    private readonly TimeProvider _timeProvider;

    public SystemController(TimeProvider timeProvider)
    {
        _timeProvider = timeProvider;
    }

    /// <summary>API sürecinin ayakta olduğunu doğrular. Veritabanına bağlanmaz.</summary>
    [HttpGet("ping")]
    [ProducesResponseType<SystemPingResponse>(StatusCodes.Status200OK)]
    public ActionResult<SystemPingResponse> Ping()
    {
        return Ok(new SystemPingResponse(SystemPingResponse.OkStatus, ServiceName, _timeProvider.GetUtcNow()));
    }
}
