using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;

namespace ProntoPago.IntegrationTests;

/// <summary>Base de las pruebas de desembolso: API en Development con ganchos y worker real con esperas de 0 s.</summary>
public abstract class DisbursementHarness : IDisposable
{
    private readonly List<TestApp> _apps = [];

    public void Dispose() => _apps.ForEach(a => a.Dispose());

    protected TestApp Track(TestApp app)
    {
        _apps.Add(app);
        return app;
    }

    protected TestApp Start(Action<IServiceCollection>? configure = null, Dictionary<string, string?>? extra = null, bool worker = true)
    {
        var values = new Dictionary<string, string?>
        {
            ["Worker:Enabled"] = worker ? "true" : "false",
            ["Dev:EnableHooks"] = "true",
            ["Treasury:BackoffSeconds:0"] = "0",
            ["Treasury:BackoffSeconds:1"] = "0",
            ["Treasury:BackoffSeconds:2"] = "0",
        };
        foreach (var (k, v) in extra ?? [])
        {
            values[k] = v;
        }

        var app = new TestApp(extra: values, configure: configure, environment: "Development");
        _apps.Add(app);
        return app;
    }

    protected static string Key() => "key-" + Guid.NewGuid().ToString("N");

    protected static async Task<JsonElement> Json(HttpResponseMessage r) => await r.Content.ReadFromJsonAsync<JsonElement>();

    protected static long Scalar(TestApp app, string sql)
    {
        using var conn = app.OpenRaw();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        return Convert.ToInt64(cmd.ExecuteScalar());
    }

    protected static void Exec(TestApp app, string sql)
    {
        using var conn = app.OpenRaw();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }

    protected static Task<HttpResponseMessage> Send(HttpClient c, HttpMethod m, string url, object? body = null)
    {
        var r = new HttpRequestMessage(m, url);
        r.Headers.Add("Idempotency-Key", Key());
        if (body is not null)
        {
            r.Content = JsonContent.Create(body);
        }

        return c.SendAsync(r);
    }

    protected static async Task<string> ConfirmedAsync(HttpClient supplier, params string[] invoices)
    {
        var simulated = await Send(supplier, HttpMethod.Post, "/api/v1/negotiations/simulate", new { invoiceIds = invoices });
        Assert.Equal(HttpStatusCode.Created, simulated.StatusCode);
        var id = (await Json(simulated)).GetProperty("id").GetString()!;
        var confirmed = await Send(supplier, HttpMethod.Post, $"/api/v1/negotiations/{id}/confirm");
        Assert.Equal(HttpStatusCode.OK, confirmed.StatusCode);
        return id;
    }

    protected static async Task SetTreasuryAsync(HttpClient op, string mode, int failures = 2) =>
        Assert.Equal(HttpStatusCode.OK, (await Send(op, HttpMethod.Put, "/api/v1/dev/treasury", new { mode, transientFailures = failures })).StatusCode);

    protected static async Task<JsonElement> WaitForAsync(HttpClient client, string id, string status)
    {
        var deadline = DateTime.UtcNow.AddSeconds(20);
        JsonElement last = default;
        while (DateTime.UtcNow < deadline)
        {
            last = await Json(await client.GetAsync($"/api/v1/negotiations/{id}"));
            if (last.GetProperty("status").GetString() == status)
            {
                return last;
            }

            await Task.Delay(50);
        }

        Assert.Fail($"No llegó a {status}; último estado {last.GetProperty("status").GetString()}");
        return last;
    }

    protected static IEnumerable<JsonElement> Events(JsonElement n, string type) =>
        n.GetProperty("timeline").EnumerateArray().Where(e => e.GetProperty("type").GetString() == type);

    protected static async Task<int> PaymentCountAsync(HttpClient op) =>
        (await Json(await op.GetAsync("/api/v1/dev/treasury/payments"))).GetProperty("items").GetArrayLength();
}
