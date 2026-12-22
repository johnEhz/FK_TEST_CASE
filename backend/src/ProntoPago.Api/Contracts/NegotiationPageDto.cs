using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using ProntoPago.Api.Http;
using ProntoPago.Application.Negotiations;
using ProntoPago.Application.Ports;
using ProntoPago.Domain;

namespace ProntoPago.Api.Contracts;

public sealed record NegotiationPageDto(IReadOnlyList<NegotiationSummaryDto> Items, int Page, int PageSize, int TotalItems, int TotalPages);
