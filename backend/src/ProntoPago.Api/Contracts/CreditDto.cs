using System.Text.Json.Serialization;

namespace ProntoPago.Api.Contracts;

/// <summary>SupplierCreditView u OperatorCreditView del contrato: los campos del otro rol se omiten, no van en null.</summary>
public sealed record CreditDto(
    string View,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? PayerLimit,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? PayerAvailable,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] SupplierCreditDto? Supplier,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] PayerCreditDto? Payer,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<SupplierCreditDto>? Suppliers);
