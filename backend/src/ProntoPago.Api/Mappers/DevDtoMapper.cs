using ProntoPago.Infrastructure.Treasury;

namespace ProntoPago.Api.Mappers;

public static class DevDtoMapper
{
    public static TreasuryPaymentListDto ToDto(IEnumerable<TreasuryPaymentRecord> payments, TimeSpan offset) =>
        new(payments.Select(p => new TreasuryPaymentDto(
            p.Reference, p.NegotiationId, p.SupplierId, Fmt.Money(p.Amount), p.ExecutedAt.ToOffset(offset))).ToList());
}