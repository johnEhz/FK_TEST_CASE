using Microsoft.AspNetCore.Mvc;

namespace ProntoPago.Api.Contracts;

/// <summary>Consulta de GET /negotiations/pdf (ADR-025). Solo <c>status</c> se acepta; page y pageSize se leen para rechazarlos.</summary>
public sealed class NegotiationsPdfQuery
{
    [FromQuery(Name = "status")]
    public string? Status { get; init; }

    [FromQuery(Name = "page")]
    public string? Page { get; init; }

    [FromQuery(Name = "pageSize")]
    public string? PageSize { get; init; }

    /// <summary>Parámetros de paginación que el cliente envió y el PDF no acepta.</summary>
    public IReadOnlyCollection<string> UnsupportedParameters()
    {
        var sent = new List<string>();
        if (Page is not null)
        {
            sent.Add("page");
        }

        if (PageSize is not null)
        {
            sent.Add("pageSize");
        }

        return sent;
    }
}