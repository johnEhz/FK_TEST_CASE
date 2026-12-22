namespace ProntoPago.Application.Ports;

public sealed record InvoiceData(string Id, decimal Amount, DateOnly DueDate, string Status);
