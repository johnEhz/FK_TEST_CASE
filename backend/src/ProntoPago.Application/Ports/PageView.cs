namespace ProntoPago.Application.Ports;

public sealed record PageView<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalItems, int TotalPages);
