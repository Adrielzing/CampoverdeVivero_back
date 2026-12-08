using Campoverde.Application.Common.Tracing;

namespace Campoverde.Tests.Integration;

[Collection(ApiCollection.Name)]
public class LoggingTests(ApiFactory factory)
{
    [Fact]
    public async Task Request_IsLoggedWithTraceIdAndClientIp()
    {
        var response = await factory.CreateClient().GetAsync("/api/health");
        var traceId = response.Headers.GetValues(RequestTrace.HeaderName).Single();

        var summary = factory.LogEvents.Single(e =>
            e.MessageTemplate.Text.StartsWith("HTTP ")
            && e.Properties[RequestTrace.LogPropertyName].ToString().Contains(traceId));
        Assert.True(summary.Properties.ContainsKey("ClientIp"));
    }
}
