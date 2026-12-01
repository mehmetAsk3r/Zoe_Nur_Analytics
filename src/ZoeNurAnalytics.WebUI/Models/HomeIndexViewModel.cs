using ZoeNurAnalytics.WebUI.Services.Api;

namespace ZoeNurAnalytics.WebUI.Models;

public sealed class HomeIndexViewModel
{
    public required ApiPingResult ApiStatus { get; init; }
}
