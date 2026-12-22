using System.ComponentModel.DataAnnotations;

namespace ProntoPago.Api.Contracts;

public sealed record SimulateRequest([Required] List<string?>? InvoiceIds);
