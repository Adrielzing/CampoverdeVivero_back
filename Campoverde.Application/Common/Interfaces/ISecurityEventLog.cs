namespace Campoverde.Application.Common.Interfaces;

public interface ISecurityEventLog
{
    Task RecordAsync(string eventType, Guid? userId, string outcome, CancellationToken cancellationToken = default);
}
