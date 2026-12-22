using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using System.Text.Json;
using System.Text.Json.Serialization;
using ProntoPago.Api.Http;
using ProntoPago.Application.Credit;
using ProntoPago.Application.Invoices;
using ProntoPago.Application.Negotiations;
using ProntoPago.Application.Ports;
using ProntoPago.Domain;
using ProntoPago.Domain.Errors;

namespace ProntoPago.Api.Contracts;

public sealed record NegotiationDto(
    string Id, string Status, string SupplierId, string ValueDate, DateTimeOffset CreatedAt, DateTimeOffset ExpiresAt,
    DateTimeOffset? ConfirmedAt, IReadOnlyList<NegotiationItemDto> Items, TotalsDto Totals, string? PaymentReference,
    int DisbursementCycle, bool PaymentUnconfirmed);
