using System.Text.Json.Serialization;

namespace ProntoPago.Api.Contracts.Common;

/// <summary>Metadatos de toda respuesta de éxito con cuerpo (ADR-020). Los derivados se serializan con sus campos propios.</summary>
[JsonDerivedType(typeof(PageMeta))]
[JsonDerivedType(typeof(InvoicePageMeta))]
public record ResponseMeta(string CorrelationId);