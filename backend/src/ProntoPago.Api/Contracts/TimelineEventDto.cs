using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using ProntoPago.Api.Http;
using ProntoPago.Application.Negotiations;
using ProntoPago.Application.Ports;
using ProntoPago.Domain;

namespace ProntoPago.Api.Contracts;

public sealed record TimelineEventDto(
    int Sequence, DateTimeOffset OccurredAt, string Type, string? FromStatus, string? ToStatus, string Actor, string CorrelationId,
    string Note, string? CreditScope, string? CreditMovement, string? Amount, int? Attempt, string? Outcome);
