namespace ProntoPago.Domain;

public static class Roles
{
    public const string Supplier = "SUPPLIER";
    public const string Operator = "OPERATOR";

    /// <summary>Orden fijo de presentacion (ADR-021): SUPPLIER, OPERATOR.</summary>
    public static readonly IReadOnlyList<string> All = [Supplier, Operator];
}