using Campoverde.Domain.Entities;

namespace Campoverde.Application.Common.Idempotency;

public enum IdempotencyOutcome
{
    Execute,
    Replay,
    KeyReused,
}

public static class IdempotencyDecision
{
    public static IdempotencyOutcome Decide(IdempotencyRecord? existing, string requestHash) =>
        existing is null ? IdempotencyOutcome.Execute
        : string.Equals(existing.RequestHash, requestHash, StringComparison.Ordinal) ? IdempotencyOutcome.Replay
        : IdempotencyOutcome.KeyReused;
}
