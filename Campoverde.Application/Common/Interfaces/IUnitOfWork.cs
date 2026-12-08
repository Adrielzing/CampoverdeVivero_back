namespace Campoverde.Application.Common.Interfaces;

public interface IUnitOfWork
{
    /// <summary>Ejecuta el trabajo en una transacción; si ya hay una abierta, se une a ella.</summary>
    Task<T> ExecuteInTransactionAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken cancellationToken = default);

    /// <summary>Se ejecuta solo si la transacción en curso se revierte (p. ej. borrar un archivo recién escrito).</summary>
    void OnRollback(Func<Task> compensation);

    Task BeginAsync(CancellationToken cancellationToken = default);

    Task CommitAsync(CancellationToken cancellationToken = default);

    Task RollbackAsync();
}
