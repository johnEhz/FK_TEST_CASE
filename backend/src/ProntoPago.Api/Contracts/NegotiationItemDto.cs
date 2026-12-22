namespace ProntoPago.Api.Contracts;

public sealed record NegotiationItemDto(
    string InvoiceId, string Amount, int TermDays, string AnnualRate, string Discount, string Commission, string Net);
