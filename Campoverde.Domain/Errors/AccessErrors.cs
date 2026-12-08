using Campoverde.Domain.Common;

namespace Campoverde.Domain.Errors;

public static class AuthErrors
{
    public static readonly Error InvalidCredentials =
        Error.Unauthorized("Auth.InvalidCredentials", "Correo o contraseña incorrectos.");

    public static readonly Error InvalidToken =
        Error.Unauthorized("Auth.InvalidToken", "Tu sesión no es válida.");

    public static readonly Error UserInactive =
        Error.Forbidden("Auth.UserInactive", "Tu usuario está desactivado.");

    public static readonly Error TemporaryPasswordExpired =
        Error.Forbidden("Auth.TemporaryPasswordExpired", "La contraseña temporal venció. Pide una nueva.");

    public static readonly Error PasswordChangeRequired =
        Error.Forbidden("Auth.PasswordChangeRequired", "Debes cambiar tu contraseña temporal.");

    public static readonly Error PasswordReused =
        Error.Validation("Auth.PasswordReused", "La nueva contraseña debe ser distinta de la temporal.");

    public static readonly Error InvalidCurrentPassword =
        Error.Validation("Auth.InvalidCurrentPassword", "La contraseña actual no es correcta.");

    public static Error TooManyAttempts(TimeSpan retryAfter) =>
        Error.TooManyRequests("Auth.TooManyAttempts", "Demasiados intentos. Espera unos minutos.", retryAfter);
}

public static class UserErrors
{
    public static readonly Error NotFound = Error.NotFound("User.NotFound", "No encontramos ese usuario.");

    public static readonly Error EmailTaken = Error.Conflict("User.EmailTaken", "Ya existe un usuario con ese correo.");

    public static readonly Error LastAdmin = Error.Conflict("User.LastAdmin", "Debe quedar al menos un administrador activo.");
}
