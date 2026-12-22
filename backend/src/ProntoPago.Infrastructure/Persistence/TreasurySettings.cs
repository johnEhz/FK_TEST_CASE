namespace ProntoPago.Infrastructure.Persistence;

public sealed record TreasurySettings(string Mode, int TransientFailures);