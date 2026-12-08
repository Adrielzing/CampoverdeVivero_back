using Campoverde.Domain.Common;
using FluentValidation;

namespace Campoverde.Application.Features.Categories;

public sealed record CategoryDto(Guid Id, string Name, string Slug, bool IsActive);

public sealed record SaveCategoryRequest(string Name, bool IsActive = true);

public interface ICategoryService
{
    Task<IReadOnlyList<CategoryDto>> ListAsync(CancellationToken cancellationToken);

    Task<Result<CategoryDto>> CreateAsync(SaveCategoryRequest request, CancellationToken cancellationToken);

    Task<Result<CategoryDto>> UpdateAsync(Guid id, SaveCategoryRequest request, CancellationToken cancellationToken);
}

public sealed class SaveCategoryRequestValidator : AbstractValidator<SaveCategoryRequest>
{
    public SaveCategoryRequestValidator() =>
        RuleFor(r => r.Name).NotEmpty().Length(2, 60).Must(n => n is not null && n.Any(char.IsLetterOrDigit))
            .WithMessage("Escribe un nombre de 2 a 60 caracteres.");
}
