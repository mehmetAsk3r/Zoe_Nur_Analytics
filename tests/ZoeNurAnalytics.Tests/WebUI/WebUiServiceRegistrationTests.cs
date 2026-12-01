using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;
using ZoeNurAnalytics.WebUI.Extensions;
using ZoeNurAnalytics.WebUI.Services.Api;

namespace ZoeNurAnalytics.Tests.WebUI;

public class WebUiServiceRegistrationTests
{
    private static ServiceProvider BuildProvider(string? baseUrl, string? timeoutSeconds)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Api:BaseUrl"] = baseUrl,
                ["Api:TimeoutSeconds"] = timeoutSeconds
            })
            .Build();

        return new ServiceCollection()
            .AddLogging()
            .RegisterServices(configuration)
            .BuildServiceProvider();
    }

    [Fact]
    public void TypedHttpClient_UsesBaseUrlAndTimeout_FromConfiguration()
    {
        using var provider = BuildProvider("https://localhost:7110", "7");

        Assert.IsType<SystemApiClient>(provider.GetRequiredService<ISystemApiClient>());

        // AddHttpClient<TClient, TImpl> istemciyi TClient'ın adıyla kaydeder.
        var http = provider.GetRequiredService<IHttpClientFactory>().CreateClient(nameof(ISystemApiClient));
        Assert.Equal(new Uri("https://localhost:7110/"), http.BaseAddress);
        Assert.Equal(TimeSpan.FromSeconds(7), http.Timeout);
    }

    [Theory]
    [InlineData("", "10")]
    [InlineData("localhost-adres-degil", "10")]
    [InlineData("https://localhost:7110/", "0")]
    public void InvalidApiOptions_FailValidation(string baseUrl, string timeoutSeconds)
    {
        using var provider = BuildProvider(baseUrl, timeoutSeconds);

        Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<IOptions<ApiOptions>>().Value);
    }
}
