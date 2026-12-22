namespace ProntoPago.Domain.Finance;

public sealed record PricedItem(decimal Discount, decimal Commission, decimal Net);

/// <summary>RN-05, RN-06, RN-07. Cada componente se redondea una sola vez por factura.</summary>
public static class PricingCalculator
{
    public const decimal MinCommission = 2.00m;
    public const decimal CommissionRate = 0.005m;

    public static PricedItem Price(decimal amount, int termDays, decimal annualRate)
    {
        // Se multiplica antes de dividir para no perder exactitud (decimal es exacto en estos rangos).
        var discount = Money.Round(amount * annualRate * termDays / 360m);
        var commission = Math.Max(MinCommission, Money.Round(amount * CommissionRate));
        var net = amount - discount - commission;
        if (net <= 0m)
        {
            // RN-07. No ocurre con RN-08 (valor >= 100,00, tasa <= 13,5 %, plazo <= 120), pero se protege el pago.
            throw new InvalidOperationException("El neto debe ser mayor que 0.");
        }

        return new PricedItem(discount, commission, net);
    }
}
