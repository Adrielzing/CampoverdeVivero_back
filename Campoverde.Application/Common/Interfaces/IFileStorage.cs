namespace Campoverde.Application.Common.Interfaces;

public interface IFileStorage
{
    /// <summary>Guarda con un nombre generado aquí y lo devuelve; nunca usa el nombre del cliente.</summary>
    Task<string> SaveAsync(Stream content, string extension, CancellationToken cancellationToken);

    Task DeleteAsync(string path, CancellationToken cancellationToken);
}
