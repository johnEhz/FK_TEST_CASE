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

namespace ProntoPago.Api.Mappers;

/// <summary>Formato del contrato: montos con 2 decimales y tasas con 4, como texto (ADR-003).</summary>
public static class Fmt
{
    public static string Money(decimal v) => v.ToString("0.00", CultureInfo.InvariantCulture);
    public static string Rate(decimal v) => v.ToString("0.0000", CultureInfo.InvariantCulture);
    public static string Date(DateOnly v) => v.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
