namespace ProntoPago.Api.Contracts;

public sealed record TreasuryModeRequest(string? Mode, int? TransientFailures);
