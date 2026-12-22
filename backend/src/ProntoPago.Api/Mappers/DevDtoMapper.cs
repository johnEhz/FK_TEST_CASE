using ProntoPago.Infrastructure.Dev;
using ProntoPago.Infrastructure.Persistence;
using ProntoPago.Infrastructure.Treasury;

namespace ProntoPago.Api.Mappers;

public static class DevDtoMapper
{
    public static ClockState ToDto(ClockView clock) => new(clock.Mode.ToString(), clock.Now);

    public static TreasuryModeResponse ToDto(TreasurySettings settings) => new(settings.Mode, settings.TransientFailures);

    public static IReadOnlyList<TreasuryPaymentDto> ToDto(IEnumerable<TreasuryPaymentRecord> payments) =>
        payments.Select(p => new TreasuryPaymentDto(p.Reference, p.NegotiationId, p.SupplierId, Fmt.Money(p.Amount), p.ExecutedAt)).ToList();

    public static PublishedMessageDto ToPublished(string messageId) => new(messageId);
}