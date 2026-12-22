using ProntoPago.Api.Http;

namespace ProntoPago.Api.Extensions;

public static class HttpContextExtensions
{
    public static string CorrelationId(this HttpContext http) => ErrorWriter.CorrelationOf(http);
}