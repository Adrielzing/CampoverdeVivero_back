using Campoverde.Application.Common.Extensions;
using Campoverde.Application.Common.Interfaces;
using Campoverde.Application.Features.Categories;
using Campoverde.Domain.Common;
using Campoverde.Domain.Entities;
using Campoverde.Domain.Errors;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Campoverde.Infrastructure.Services;

public sealed class CategoryService(
    IApplicationDbContext db,
    IValidator<SaveCategoryRequest> validator,
    IAuditLog audit,
    ILogger<CategoryService> logger) : ICategoryService
{
    public async Task<IReadOnlyList<CategoryDto>> ListAsync(CancellationToken cancellationToken) =>
        await db.Categories.AsNoTracking().Where(c => !c.IsDeleted).OrderBy(c => c.Name)
            .Select(c => new CategoryDto(c.Id, c.Name, c.Slug, c.IsActive))
            .ToListAsync(cancellationToken);

    public async Task<Result<CategoryDto>> CreateAsync(SaveCategoryRequest request, CancellationToken cancellationToken)
    {
        if (await validator.CheckAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var category = new Category { Name = request.Name.Trim(), IsActive = request.IsActive };
        category.Slug = category.Name.ToSlug();
        if (await db.Categories.AnyAsync(c => c.Slug == category.Slug, cancellationToken))
        {
            return CatalogErrors.CategoryNameTaken;
        }

        db.Categories.Add(category);
        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Category created {CategoryId} {Name}", category.Id, category.Name);
        audit.Add("create", "category", category.Id, null, ToDto(category));
        return ToDto(category);
    }

    public async Task<Result<CategoryDto>> UpdateAsync(Guid id, SaveCategoryRequest request, CancellationToken cancellationToken)
    {
        if (await validator.CheckAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var category = await db.Categories.FirstOrDefaultAsync(c => c.Id == id && !c.IsDeleted, cancellationToken);
        if (category is null)
        {
            return CatalogErrors.CategoryNotFound;
        }

        var slug = request.Name.Trim().ToSlug();
        if (await db.Categories.AnyAsync(c => c.Id != id && c.Slug == slug, cancellationToken))
        {
            return CatalogErrors.CategoryNameTaken;
        }

        var before = ToDto(category);
        category.Name = request.Name.Trim();
        category.Slug = slug;
        category.IsActive = request.IsActive;
        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Category updated {CategoryId}", category.Id);
        audit.Add("update", "category", category.Id, before, ToDto(category));
        return ToDto(category);
    }

    private static CategoryDto ToDto(Category c) => new(c.Id, c.Name, c.Slug, c.IsActive);
}
