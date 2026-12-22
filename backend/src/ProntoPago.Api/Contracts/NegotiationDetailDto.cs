using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using ProntoPago.Api.Http;
using ProntoPago.Application.Negotiations;
using ProntoPago.Application.Ports;
using ProntoPago.Domain;

namespace ProntoPago.Api.Contracts;

public sealed record NegotiationDetailDto(
    string Id, string Status, string SupplierId, string ValueDate, DateTimeOffset CreatedAt, DateTimeOffset ExpiresAt,
    DateTimeOffset? ConfirmedAt, IReadOnlyList<NegotiationItemDto> Items, TotalsDto Totals, string? PaymentReference,
    int DisbursementCycle, bool PaymentUnconfirmed, IReadOnlyList<TimelineEventDto> Timeline);
