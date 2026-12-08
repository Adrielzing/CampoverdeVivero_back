using System.Net;
using System.Net.Http.Json;
using Campoverde.Api.Filters;
using Campoverde.Application.Common.Interfaces;
using Campoverde.Domain.Constants;
using Campoverde.Infrastructure.Extensions;
using Campoverde.Tests.Idempotency;
using Campoverde.Tests.Integration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Serilog.Events;

namespace Campoverde.Tests.Audit;

[Collection(ApiCollection.Name)]
public class AuditLogTests(ApiFactory factory)
{
    private readonly string _name = $"audit-{Guid.NewGuid():N}";

    private Task<HttpResponseMessage> PostAsync(string key, bool fail = false)
    {
        var message = new HttpRequestMessage(HttpMethod.Post, "/api/v1/test/probe")
        {
            Content = JsonContent.Create(new ProbeRequest(_name, fail)),
        };
        message.Headers.Add(IdempotentAttribute.HeaderName, key);
        return factory.CreateClient().SendAsync(message);
    }

    private int Written() => factory.Audit.Entries.Count(e => e.After?.Contains(_name) == true);

    [Fact]
    public async Task SuccessfulChange_IsWrittenOnce_AndReplayWritesNothing()
    {
        var key = Guid.NewGuid().ToString();

        await PostAsync(key);
        Assert.Equal(1, Written());

        await PostAsync(key);
        Assert.Equal(1, Written());
    }

    [Fact]
    public async Task FailedRequest_WritesNothing()
    {
        await PostAsync(Guid.NewGuid().ToString(), fail: true);

        Assert.Equal(0, Written());
    }

    [Fact]
    public async Task SinkThrows_RequestStillSucceeds_AndErrorIsLogged()
    {
        factory.Audit.FailWhenAfterContains = _name;

        var response = await PostAsync(Guid.NewGuid().ToString());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(factory.LogEvents, e => e.Level == LogEventLevel.Error && e.MessageTemplate.Text.StartsWith("Audit entries could not be stored"));
    }

    [Fact]
    public void NoMongoConfigured_UsesASinkThatDoesNothing()
    {
        var services = new ServiceCollection();

        services.AddMongoDb(new ConfigurationBuilder().Build());

        Assert.Equal("NullAuditSink", services.BuildServiceProvider().GetRequiredService<IAuditSink>().GetType().Name);
    }

    [Fact]
    public async Task UserChanges_AreAuditedWithoutPasswordData_AndLoginsAreSecurityEvents()
    {
        var admin = await factory.SignInAsync(RoleConstants.Admin);

        await admin.Client.PostAsJsonAsync("/api/v1/admin/users",
            new { email = $"{_name}@campoverde.test", fullName = "Ana", roles = new[] { RoleConstants.Sales } });

        var entry = Assert.Single(factory.Audit.Entries, e => e.After?.Contains(_name) == true);
        Assert.Equal("user", entry.Entity);
        Assert.Equal(admin.UserId, entry.UserId);
        Assert.DoesNotContain("password\":\"", entry.After!, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("hash", entry.After!, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(factory.Audit.Security, e => e.UserId == admin.UserId && e.Outcome == "success");
    }
}
