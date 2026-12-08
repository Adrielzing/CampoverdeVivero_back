using Campoverde.Domain.Common;
using FluentValidation;

namespace Campoverde.Application.Common.Extensions;

public static class ValidationExtensions
{
    public static async Task<Error?> CheckAsync<T>(this IValidator<T> validator, T request, CancellationToken cancellationToken)
    {
        var result = await validator.ValidateAsync(request, cancellationToken);
        if (result.IsValid)
        {
            return null;
        }

        var errors = result.Errors.Select(e => e.ErrorMessage).Distinct().ToList();
        return Error.Validation("Request.Invalid", errors[0], errors);
    }
}
