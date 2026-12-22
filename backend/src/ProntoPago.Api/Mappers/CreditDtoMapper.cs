using ProntoPago.Application.Credit;

namespace ProntoPago.Api.Mappers;

public static class CreditDtoMapper
{
    public static CreditDto ToDto(CreditView v) => new(
        v.View, Money(v.PayerLimit), Money(v.PayerAvailable), v.Supplier is null ? null : ToDto(v.Supplier),
        v.Payer is null ? null : new PayerCreditDto(v.Payer.Id, v.Payer.Name, Fmt.Money(v.Payer.Limit),
            Fmt.Money(v.Payer.Reserved), Fmt.Money(v.Payer.Used), Fmt.Money(v.Payer.Available)),
        v.Suppliers?.Select(ToDto).ToList());

    public static SupplierCreditDto ToDto(SupplierCreditView s) =>
        new(s.SupplierId, s.Name, Money(s.Limit), Fmt.Money(s.Reserved), Fmt.Money(s.Used), Money(s.Available));

    private static string? Money(decimal? v) => v is null ? null : Fmt.Money(v.Value);
}