using System.Text.RegularExpressions;

namespace ProntoPago.Api.Http;

/// <summary>Toma o genera el X-Correlation-Id, lo devuelve siempre y lo pone en el ámbito de los logs.</summary>
public sealed partial class CorrelationMiddleware(RequestDelegate next, ILogger<CorrelationMiddleware> logger)
{
    public const string Header = "X-Correlation-Id";
    public const string ItemKey = "correlationId";

    [GeneratedRegex("^[A-Za-z0-9._:-]{1,64}$")]
    private static partial Regex ValidId();

    public async Task InvokeAsync(HttpContext context)
    {
        var supplied = context.Request.Headers[Header].ToString();
        var id = ValidId().IsMatch(supplied) ? supplied : Guid.NewGuid().ToString("N")[..16];
        context.Items[ItemKey] = id;
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[Header] = id;
            return Task.CompletedTask;
        });

        using (logger.BeginScope(new Dictionary<string, object> { ["correlationId"] = id }))
        {
            await next(context);
        }
    }
}
