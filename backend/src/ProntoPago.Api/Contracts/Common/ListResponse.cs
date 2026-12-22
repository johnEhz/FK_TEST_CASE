namespace ProntoPago.Api.Contracts.Common;

/// <summary>Lista sin paginar: solo items.</summary>
public sealed record ListResponse<T>(IReadOnlyList<T> Items);
