namespace ProntoPago.Application.Ports;

public sealed record QuoteItem(
    string InvoiceId, decimal Amount, int TermDays, decimal AnnualRate, decimal Discount, decimal Commission, decimal Net);
