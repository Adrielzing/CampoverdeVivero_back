using Campoverde.Application.Common.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace Campoverde.Infrastructure.Services;

public sealed class LocalFileStorage(IConfiguration configuration, IHostEnvironment environment) : IFileStorage
{
    public string RootPath { get; } = Path.GetFullPath(configuration["Storage:RootPath"] ?? "storage", environment.ContentRootPath);

    public async Task<string> SaveAsync(Stream content, string extension, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(RootPath);
        var name = $"{Guid.NewGuid():N}.{extension}";
        await using var file = File.Create(Path.Combine(RootPath, name));
        await content.CopyToAsync(file, cancellationToken);
        return name;
    }

    public Task DeleteAsync(string path, CancellationToken cancellationToken)
    {
        File.Delete(Path.Combine(RootPath, Path.GetFileName(path)));
        return Task.CompletedTask;
    }
}
