using ProntoPago.Domain.Errors;

namespace ProntoPago.Domain.Invoices;

public static class BusinessLimits
{
    public const int MinTermDays = 10;
    public const int MaxTermDays = 120;
    public const decimal MinAmount = 100.00m;
    public const int MinBatch = 1;
    public const int MaxBatch = 50;
}
