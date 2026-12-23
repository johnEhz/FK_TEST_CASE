using ProntoPago.Application.Ports;

namespace ProntoPago.Application.Invoices;

/// <summary>ADR-027: resumen de la seleccion. TotalAmount es la suma del valor nominal y coincide con CreditImpact.ToReserve.</summary>
public sealed record InvoiceSelectionView(
    int Count, decimal TotalAmount, int MinTermDays, int MaxTermDays,
    IReadOnlyList<InvoiceSelectionItemView> Items, CreditImpact CreditImpact);