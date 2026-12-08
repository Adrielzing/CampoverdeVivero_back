using Campoverde.Application.Common.Interfaces;
using Microsoft.Extensions.Logging;

namespace Campoverde.Infrastructure.Services;

public sealed class SecurityEventLog(ICurrentUserService currentUser, ILoggerFactory loggerFactory)
    : ISecurityEventLog, IScopedDependency
{
    private readonly ILogger _logger = loggerFactory.CreateLogger("Security");

    public Task RecordAsync(string eventType, Guid? userId, string outcome, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Security event {EventType} {Outcome} user={UserId} ip={ClientIp}",
            eventType, outcome, userId, currentUser.IpAddress);
        return Task.CompletedTask;
    }
}
