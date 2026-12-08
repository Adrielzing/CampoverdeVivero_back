using Campoverde.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;

namespace Campoverde.Infrastructure.Persistence;

public sealed class UnitOfWork(CampoverdeDbContext db, ILogger<UnitOfWork> logger) : IUnitOfWork, IScopedDependency
{
    private readonly List<Func<Task>> _compensations = [];
    private IDbContextTransaction? _transaction;

    public async Task<T> ExecuteInTransactionAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken cancellationToken = default)
    {
        if (db.Database.CurrentTransaction is not null)
        {
            return await work(cancellationToken);
        }

        await BeginAsync(cancellationToken);
        try
        {
            var result = await work(cancellationToken);
            if (result is Domain.Common.Result { IsFailure: true })
            {
                await RollbackAsync();
            }
            else
            {
                await CommitAsync(cancellationToken);
            }

            return result;
        }
        catch
        {
            await RollbackAsync();
            throw;
        }
    }

    public void OnRollback(Func<Task> compensation) => _compensations.Add(compensation);

    public async Task BeginAsync(CancellationToken cancellationToken = default) =>
        _transaction = await db.Database.BeginTransactionAsync(cancellationToken);

    public async Task CommitAsync(CancellationToken cancellationToken = default)
    {
        if (_transaction is null)
        {
            return;
        }

        await _transaction.CommitAsync(cancellationToken);
        await DisposeTransactionAsync();
        _compensations.Clear();
    }

    public async Task RollbackAsync()
    {
        if (_transaction is not null)
        {
            await _transaction.RollbackAsync();
            await DisposeTransactionAsync();
        }

        db.ChangeTracker.Clear();
        foreach (var compensation in _compensations)
        {
            try
            {
                await compensation();
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "A rollback compensation failed.");
            }
        }

        _compensations.Clear();
    }

    private async Task DisposeTransactionAsync()
    {
        await _transaction!.DisposeAsync();
        _transaction = null;
    }
}
