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

/// <summary>SupplierCreditView u OperatorCreditView del contrato: los campos del otro rol se omiten, no van en null.</summary>
public sealed record CreditDto(
    string View,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? PayerLimit,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? PayerAvailable,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] SupplierCreditDto? Supplier,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] PayerCreditDto? Payer,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<SupplierCreditDto>? Suppliers);
