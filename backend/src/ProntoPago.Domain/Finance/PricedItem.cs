namespace ProntoPago.Domain.Finance;

public sealed record PricedItem(decimal Discount, decimal Commission, decimal Net);
