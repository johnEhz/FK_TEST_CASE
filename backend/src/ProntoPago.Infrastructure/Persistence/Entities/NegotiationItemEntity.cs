namespace ProntoPago.Infrastructure.Persistence.Entities;

public sealed class NegotiationItemEntity
{
    public string NegotiationId { get; set; } = "";
    public string InvoiceId { get; set; } = "";
    public decimal Amount { get; set; }
    public int TermDays { get; set; }
    public string AnnualRate { get; set; } = "";
    public decimal Discount { get; set; }
    public decimal Commission { get; set; }
    public decimal Net { get; set; }
    public bool IsActive { get; set; }
}
