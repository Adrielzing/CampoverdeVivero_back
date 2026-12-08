using Campoverde.Application.Common.Interfaces;
using Microsoft.Extensions.Logging;

namespace Campoverde.Infrastructure.Services;

public sealed class SecurityEventLog(ICurrentUserService currentUser, IAuditSink sink, ILoggerFactory loggerFactory)
    : ISecurityEventLog, IScopedDependency
{
    private readonly ILogger _logger = loggerFactory.CreateLogger("Security");

    public async Task RecordAsync(string eventType, Guid? userId, string outcome, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Security event {EventType} {Outcome} user={UserId} ip={ClientIp}",
            eventType, outcome, userId, currentUser.IpAddress);
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(2));
            await sink.WriteAsync(
                new SecurityEntry(eventType, userId, outcome, currentUser.IpAddress, DateTimeOffset.UtcNow), timeout.Token);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Security event {EventType} could not be stored.", eventType);
        }
    }
}
