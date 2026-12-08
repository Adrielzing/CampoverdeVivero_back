namespace Campoverde.Domain.Constants;

public static class RoleConstants
{
    public const string Admin = "Admin";
    public const string CatalogEditor = "CatalogEditor";
    public const string Sales = "Sales";
    public const string Customer = "Customer";

    public const string CatalogManagers = Admin + "," + CatalogEditor;

    /// <summary>Roles que un Admin puede asignar al personal.</summary>
    public static readonly IReadOnlyList<string> Staff = [Admin, CatalogEditor, Sales];
    public const string OrderManagers = $"{Admin},{Sales}";
}
