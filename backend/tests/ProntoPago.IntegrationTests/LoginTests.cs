using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace ProntoPago.IntegrationTests;

/// <summary>ADR-024 punto 3: login por correo sin revelar si existe, y limite de intentos (SEC-EMAIL).</summary>
public sealed class LoginTests
{
    private static Task<HttpResponseMessage> Login(HttpClient client, string email, string password) =>
        client.PostAsJsonAsync("/api/v1/auth/login", new { email, password });

    private static async Task<(HttpStatusCode Status, string Code, string Message, string? WwwAuthenticate)> Failure(HttpResponseMessage r)
    {
        var body = await r.ReadRawAsync();
        return (r.StatusCode, body.GetProperty("code").GetString()!, body.GetProperty("message").GetString()!,
            r.Headers.WwwAuthenticate.FirstOrDefault()?.ToString());
    }

    [Fact]
    public async Task UnknownEmailAndWrongPassword_ReturnTheSame401()
    {
        using var app = new TestApp();
        var client = app.CreateClient();

        var unknown = await Failure(await Login(client, "nadie@demo.test", TestApp.Password));
        var wrong = await Failure(await Login(client, "proveedor1@demo.test", "otra-clave"));

        Assert.Equal(HttpStatusCode.Unauthorized, unknown.Status);
        Assert.Equal("UNAUTHENTICATED", unknown.Code);
        Assert.Equal(unknown, wrong);
    }

    [Theory]
    [InlineData("no-es-un-correo")]
    [InlineData("")]
    public async Task MalformedEmail_Is400ValidationError(string email)
    {
        using var app = new TestApp();

        var response = await Login(app.CreateClient(), email, TestApp.Password);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("VALIDATION_ERROR", (await response.ReadRawAsync()).GetProperty("code").GetString());
    }

    [Fact]
    public async Task EmailIsNormalized_SpacesAndCase()
    {
        using var app = new TestApp();

        var response = await Login(app.CreateClient(), "  Proveedor1@Demo.Test ", TestApp.Password);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task SixthAttemptInAMinute_Is429WithRetryAfter_AlsoForUnknownEmails()
    {
        using var app = new TestApp(extra: new() { ["Auth:LoginRateLimit:PermitLimit"] = "5" });
        var client = app.CreateClient();

        for (var i = 0; i < 5; i++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await Login(client, "nadie@demo.test", "mala")).StatusCode);
        }

        var sixth = await Login(client, "nadie@demo.test", "mala");
        var body = await sixth.ReadRawAsync();

        Assert.Equal(HttpStatusCode.TooManyRequests, sixth.StatusCode);
        Assert.Equal("TOO_MANY_ATTEMPTS", body.GetProperty("code").GetString());
        Assert.False(string.IsNullOrEmpty(body.GetProperty("correlationId").GetString()));
        var retry = int.Parse(sixth.Headers.GetValues("Retry-After").Single());
        Assert.InRange(retry, 1, 60);
        // El conteo no distingue cuentas existentes: la valida tambien queda limitada (por IP y por correo).
        Assert.Equal(HttpStatusCode.TooManyRequests, (await Login(client, "proveedor1@demo.test", TestApp.Password)).StatusCode);
    }
}