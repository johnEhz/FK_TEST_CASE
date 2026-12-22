using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using ProntoPago.Application.Ports;

namespace ProntoPago.Api.Responses;

/// <summary>Respuesta que RN-18 guarda con la clave: el mismo sobre que escribe el controlador, con el correlationId de la solicitud.</summary>
public sealed class EnvelopeRenderer(IOptions<JsonOptions> json, ICorrelationContext correlation) : IStoredResponseRenderer
{
    public StoredResponse Render(Quote quote) =>
        ApiResult.Created(NegotiationDtoMapper.ToDto(quote)).Render(correlation.Id, json.Value.JsonSerializerOptions);

    public StoredResponse Render(NegotiationView negotiation) =>
        ApiResult.Ok(NegotiationDtoMapper.ToDto(negotiation)).Render(correlation.Id, json.Value.JsonSerializerOptions);
}