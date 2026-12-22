namespace ProntoPago.Domain.Finance;

public sealed record RateTier(int FromDays, int ToDays, decimal Rate);
