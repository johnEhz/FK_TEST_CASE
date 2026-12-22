namespace ProntoPago.Api.Contracts.Common;

/// <summary>Sobre de todo éxito con cuerpo: { data, meta }.</summary>
public sealed record ApiResponse<T>(T Data, ResponseMeta Meta);