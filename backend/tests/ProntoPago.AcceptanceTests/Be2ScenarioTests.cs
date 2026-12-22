using System.Net;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace ProntoPago.AcceptanceTests;

/// <summary>
/// Escenarios que solo necesitan simular, listar facturas y consultar el cupo (BE-2): ES-02, ES-04, la mitad de ES-01,
/// ES-11 (aislamiento) y las peticiones de las revisiones. Escritas contra docs/api/openapi.yaml y errors.md.
/// </summary>
public sealed class Be2ScenarioTests : IDisposable
{
    private const string Simulate = "/api/v1/negotiations/simulate";
    private readonly AcceptanceApp _app = new();

    public void Dispose() => _app.Dispose();

    private static HashSet<(string Id, string Code)> Reasons(Resp r) =>
        r.Json.GetProperty("invoices").EnumerateArray()
            .Select(e => (e.GetProperty("invoiceId").GetString()!, e.GetProperty("code").GetString()!)).ToHashSet();

    [Fact(Skip = Pending.Be2)]
    public async Task Es01_Simulate_AnnexBVectorsAndReservesNothing()
    {
        var s1 = await _app.LoginAsync(AcceptanceApp.Supplier1);
        var before = await s1.Get("/api/v1/credit");

        var r = await s1.Post(Simulate, new { invoiceIds = new[] { "INV-001", "INV-002", "INV-004" } });

        Assert.Equal(HttpStatusCode.Created, r.Status);
        Assert.Equal("QUOTED", r.Str("status"));
        Assert.Equal("S-001", r.Str("supplierId"));
        Assert.Equal("2026-03-02", r.Str("valueDate"));
        Assert.Equal(DateTimeOffset.Parse("2026-03-02T10:15:00-05:00"), DateTimeOffset.Parse(r.Str("expiresAt")));
        var items = r.Json.GetProperty("items").EnumerateArray().ToDictionary(e => e.GetProperty("invoiceId").GetString()!);
        Assert.Equal(("45", "0.1050", "131.25", "50.00", "9818.75"), Row(items["INV-001"]));
        Assert.Equal(("30", "0.0900", "18.75", "12.50", "2469.25"), Row(items["INV-002"]));
        Assert.Equal(("10", "0.0900", "0.50", "2.00", "197.50"), Row(items["INV-004"]));
        var totals = r.Json.GetProperty("totals");
        Assert.Equal("12700.50", totals.GetProperty("amount").GetString());
        Assert.Equal("150.50", totals.GetProperty("discount").GetString());
        Assert.Equal("64.50", totals.GetProperty("commission").GetString());
        Assert.Equal("12485.50", totals.GetProperty("net").GetString()); // suma de valores ya redondeados (RN-01)

        // RN-10: simular no reserva nada.
        Assert.Equal(0, _app.Scalar("SELECT reserved_cents + used_cents FROM payers"));
        Assert.Equal(0, _app.Scalar("SELECT COUNT(*) FROM invoices WHERE status <> 'AVAILABLE' AND supplier_id = 'S-001' AND id IN ('INV-001','INV-002','INV-004')"));
        Assert.Equal(3, _app.Scalar("SELECT COUNT(*) FROM negotiation_items WHERE is_active = 0"));
        Assert.Equal(0, _app.Scalar("SELECT COUNT(*) FROM negotiation_items WHERE is_active = 1"));
        Assert.Equal((await s1.Get("/api/v1/credit")).Raw, before.Raw);
    }

    private static bool IsAbsentOrNull(JsonElement e, string name) =>
        !e.TryGetProperty(name, out var v) || v.ValueKind == JsonValueKind.Null;

    private static (string, string, string, string, string) Row(JsonElement e) =>
        (e.GetProperty("termDays").GetInt32().ToString(), e.GetProperty("annualRate").GetString()!,
            e.GetProperty("discount").GetString()!, e.GetProperty("commission").GetString()!, e.GetProperty("net").GetString()!);

    [Fact(Skip = Pending.Be2)]
    public async Task Es02_MixedBatch_RejectsEverythingWithOneReasonPerInvoice()
    {
        var s1 = await _app.LoginAsync(AcceptanceApp.Supplier1);

        // INV-005: plazo de 4 dÃ­as. INV-010: de S-002. INV-013: BLOCKED.
        var r = await s1.Post(Simulate, new { invoiceIds = new[] { "INV-005", "INV-010", "INV-013" } });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, r.Status);
        Assert.Equal("INVOICES_NOT_ELIGIBLE", r.Code);
        Assert.Equal(
            new HashSet<(string, string)> { ("INV-005", "TERM_TOO_SHORT"), ("INV-010", "NOT_FOUND"), ("INV-013", "INVOICE_NOT_AVAILABLE") },
            Reasons(r));
        Assert.False(string.IsNullOrWhiteSpace(r.Str("correlationId")));
        Assert.Equal(0, _app.Scalar("SELECT COUNT(*) FROM negotiations"));
        Assert.Equal(0, _app.Scalar("SELECT COUNT(*) FROM negotiation_items"));
        Assert.Equal(0, _app.Scalar("SELECT reserved_cents + used_cents FROM payers"));
        Assert.Equal(11, _app.Scalar("SELECT COUNT(*) FROM invoices WHERE status = 'AVAILABLE'"));
    }

    [Fact(Skip = Pending.Be2)]
    public async Task Es02_ForeignInvoice_LooksTheSameAsMissingInvoice()
    {
        var s1 = await _app.LoginAsync(AcceptanceApp.Supplier1);

        var foreign = await s1.Post(Simulate, new { invoiceIds = new[] { "INV-010" } });
        var missing = await s1.Post(Simulate, new { invoiceIds = new[] { "INV-999" } });

        Assert.Equal(foreign.Status, missing.Status);
        Assert.Equal(foreign.Code, missing.Code);
        var f = foreign.Json.GetProperty("invoices")[0];
        var m = missing.Json.GetProperty("invoices")[0];
        Assert.Equal(f.GetProperty("code").GetString(), m.GetProperty("code").GetString());
        Assert.Equal(f.GetProperty("message").GetString(), m.GetProperty("message").GetString());
    }

    [Fact(Skip = Pending.Be2)]
    public async Task Es02_DuplicateIdAndEmptyBatch_AreRejected()
    {
        var s1 = await _app.LoginAsync(AcceptanceApp.Supplier1);

        var dup = await s1.Post(Simulate, new { invoiceIds = new[] { "INV-001", "INV-001" } });
        var empty = await s1.Post(Simulate, new { invoiceIds = Array.Empty<string>() });

        Assert.Equal("INVOICES_NOT_ELIGIBLE", dup.Code);
        Assert.Contains(("INV-001", "DUPLICATE_IN_BATCH"), Reasons(dup));
        Assert.Equal(HttpStatusCode.BadRequest, empty.Status);
        Assert.Equal("VALIDATION_ERROR", empty.Code);
        Assert.Equal(0, _app.Scalar("SELECT COUNT(*) FROM negotiations"));
    }

    [Theory(Skip = Pending.Be2)]
    [InlineData("amount")]
    [InlineData("rate")]
    [InlineData("net")]
    [InlineData("status")]
    [InlineData("role")]
    [InlineData("supplierId")]
    public async Task Simulate_ExtraFieldFromClient_IsRejectedWithValidationError(string field)
    {
        var s1 = await _app.LoginAsync(AcceptanceApp.Supplier1);
        var raw = $$"""{ "invoiceIds": ["INV-001"], "{{field}}": "1" }""";

        var r = await s1.Send(HttpMethod.Post, Simulate, null, Api.NewKey(), rawBody: raw);

        Assert.Equal(HttpStatusCode.BadRequest, r.Status);
        Assert.Equal("VALIDATION_ERROR", r.Code);
        Assert.Equal(0, _app.Scalar("SELECT COUNT(*) FROM negotiations"));
    }

    [Fact(Skip = Pending.Be2)]
    public async Task Es04_SameKeyDifferentContent_ReturnsKeyReusedWithoutEffects()
    {
        var s1 = await _app.LoginAsync(AcceptanceApp.Supplier1);
        var key = Api.NewKey("es04");

        var first = await s1.Post(Simulate, new { invoiceIds = new[] { "INV-001" } }, key);
        var second = await s1.Post(Simulate, new { invoiceIds = new[] { "INV-002" } }, key);

        Assert.Equal(HttpStatusCode.Created, first.Status);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, second.Status);
        Assert.Equal("IDEMPOTENCY_KEY_REUSED", second.Code);
        Assert.Equal(1, _app.Scalar("SELECT COUNT(*) FROM negotiations"));
        Assert.Equal(1, _app.Scalar("SELECT COUNT(*) FROM negotiation_items"));
    }

    [Fact(Skip = Pending.Be3 + ". La ruta /cancel no existe en BE-2 (404 antes de llegar al middleware)")]
    public async Task Es04_SameKeyOtherRoute_ReturnsKeyReused()
    {
        var s1 = await _app.LoginAsync(AcceptanceApp.Supplier1);
        var key = Api.NewKey("es04r");
        var first = await s1.Post(Simulate, new { invoiceIds = new[] { "INV-001" } }, key);

        var other = await s1.Post($"/api/v1/negotiations/{first.Str("id")}/cancel", null, key);

        Assert.Equal("IDEMPOTENCY_KEY_REUSED", other.Code);
        Assert.Equal(1, _app.Scalar("SELECT COUNT(*) FROM negotiations"));
    }

    [Fact(Skip = Pending.Be2)]
    public async Task Idempotency_SameKeySameContent_ReplaysTheSameResponseWithoutNewQuote()
    {
        var s1 = await _app.LoginAsync(AcceptanceApp.Supplier1);
        var key = Api.NewKey("rep");
        var body = new { invoiceIds = new[] { "INV-001" } };

        var first = await s1.Post(Simulate, body, key);
        var second = await s1.Post(Simulate, body, key);

        Assert.Equal(first.Status, second.Status);
        Assert.Equal(first.Raw, second.Raw);
        Assert.Equal("true", second.Headers.GetValues("Idempotent-Replayed").Single());
        Assert.Equal(1, _app.Scalar("SELECT COUNT(*) FROM negotiations"));
    }

    [Fact(Skip = Pending.Be2)]
    public async Task Idempotency_SameKeyFromAnotherCaller_IsNotShared()
    {
        var s1 = await _app.LoginAsync(AcceptanceApp.Supplier1);
        var s2 = await _app.LoginAsync(AcceptanceApp.Supplier2);
        var key = Api.NewKey("two");

        var a = await s1.Post(Simulate, new { invoiceIds = new[] { "INV-001" } }, key);
        var b = await s2.Post(Simulate, new { invoiceIds = new[] { "INV-010" } }, key);

        Assert.Equal(HttpStatusCode.Created, a.Status);
        Assert.Equal(HttpStatusCode.Created, b.Status);
        Assert.Equal(2, _app.Scalar("SELECT COUNT(*) FROM negotiations"));
    }

    [Fact(Skip = Pending.Be2)]
    public async Task Simulate_WithoutIdempotencyKey_Returns400KeyRequired()
    {
        var s1 = await _app.LoginAsync(AcceptanceApp.Supplier1);

        var r = await s1.Send(HttpMethod.Post, Simulate, new { invoiceIds = new[] { "INV-001" } }, key: null);

        Assert.Equal(HttpStatusCode.BadRequest, r.Status);
        Assert.Equal("IDEMPOTENCY_KEY_REQUIRED", r.Code);
        Assert.Equal(0, _app.Scalar("SELECT COUNT(*) FROM negotiations"));
    }

    [Fact(Skip = Pending.Be2)]
    public async Task Simulate_TwoQuotesOfTheSameInvoice_BothQuotedAndNeitherActive()
    {
        var s1 = await _app.LoginAsync(AcceptanceApp.Supplier1);

        var a = await s1.Post(Simulate, new { invoiceIds = new[] { "INV-001" } });
        var b = await s1.Post(Simulate, new { invoiceIds = new[] { "INV-001" } });

        Assert.Equal(HttpStatusCode.Created, a.Status);
        Assert.Equal(HttpStatusCode.Created, b.Status);
        Assert.NotEqual(a.Str("id"), b.Str("id"));
        Assert.Equal(2, _app.Scalar("SELECT COUNT(*) FROM negotiations WHERE status = 'QUOTED'"));
        Assert.Equal(0, _app.Scalar("SELECT COUNT(*) FROM negotiation_items WHERE is_active = 1"));
        Assert.Equal(0, _app.Scalar("SELECT reserved_cents FROM payers"));
    }

    [Fact(Skip = Pending.Be2)]
    public async Task Simulate_ByOperator_Returns403Forbidden()
    {
        var op = await _app.LoginAsync(AcceptanceApp.Operator);

        var r = await op.Post(Simulate, new { invoiceIds = new[] { "INV-001" } });

        Assert.Equal(HttpStatusCode.Forbidden, r.Status);
        Assert.Equal("FORBIDDEN", r.Code);
    }

    [Fact(Skip = Pending.Be2)]
    public async Task Simulate_QuoteCreation_LeavesImmutableAuditRow()
    {
        var s1 = await _app.LoginAsync(AcceptanceApp.Supplier1);
        await s1.Post(Simulate, new { invoiceIds = new[] { "INV-001" } });

        Assert.Equal(1, _app.Scalar("SELECT COUNT(*) FROM audit_log WHERE to_status = 'QUOTED' AND actor = 'SUPPLIER:S-001'"));
        Assert.Throws<SqliteException>(() => _app.Scalar("UPDATE audit_log SET actor = 'X'"));
        Assert.Throws<SqliteException>(() => _app.Scalar("DELETE FROM audit_log"));
        Assert.Equal(1, _app.Scalar("SELECT COUNT(*) FROM audit_log"));
    }

    [Fact(Skip = Pending.Be2)]
    public async Task Es11_Invoices_SupplierSeesOnlyItsOwn()
    {
        var s2 = await _app.LoginAsync(AcceptanceApp.Supplier2);

        var r = await s2.Get("/api/v1/invoices");

        Assert.Equal(HttpStatusCode.OK, r.Status);
        var ids = r.Json.GetProperty("items").EnumerateArray().Select(e => e.GetProperty("id").GetString()).Order().ToArray();
        Assert.Equal(new[] { "INV-010", "INV-011" }, ids);
        Assert.Equal("2026-03-02", r.Str("valueDate"));
    }

    [Fact(Skip = Pending.Be2)]
    public async Task Invoices_ByOperator_Returns403Forbidden()
    {
        var op = await _app.LoginAsync(AcceptanceApp.Operator);

        var r = await op.Get("/api/v1/invoices");

        Assert.Equal(HttpStatusCode.Forbidden, r.Status);
        Assert.Equal("FORBIDDEN", r.Code);
    }

    [Fact(Skip = Pending.Be2)]
    public async Task Es11_NoTokenAndTamperedToken_GetTheSame401Body()
    {
        var s1 = await _app.LoginAsync(AcceptanceApp.Supplier1);
        var token = s1.Token!;
        var tampered = token[..^3] + (token[^3] == 'A' ? "BBB" : "AAA");

        var none = await _app.Anonymous().Get("/api/v1/invoices");
        var bad = await _app.Anonymous().Send(HttpMethod.Get, "/api/v1/invoices", null, null, bearerOverride: tampered);
        var garbage = await _app.Anonymous().Send(HttpMethod.Get, "/api/v1/invoices", null, null, bearerOverride: "no-es-un-jwt");

        foreach (var r in new[] { none, bad, garbage })
        {
            Assert.Equal(HttpStatusCode.Unauthorized, r.Status);
            Assert.Equal("UNAUTHENTICATED", r.Code);
            Assert.Equal(none.Str("message"), r.Str("message"));
        }
    }

    [Fact(Skip = Pending.Be2)]
    public async Task Credit_Supplier_SeesPayerLimitAndAvailableAndOwnUsageOnly()
    {
        var s1 = await _app.LoginAsync(AcceptanceApp.Supplier1);

        var r = await s1.Get("/api/v1/credit");

        Assert.Equal(HttpStatusCode.OK, r.Status);
        Assert.Equal("SUPPLIER", r.Str("view"));
        Assert.Equal("50000.00", r.Str("payerLimit"));
        Assert.Equal("50000.00", r.Str("payerAvailable"));
        var own = r.Json.GetProperty("supplier");
        Assert.Equal("S-001", own.GetProperty("supplierId").GetString());
        Assert.Equal("0.00", own.GetProperty("reserved").GetString());
        Assert.Equal("0.00", own.GetProperty("used").GetString());
        // SUP-10: ni el reservado/utilizado del pagador ni los demÃ¡s proveedores.
        Assert.True(IsAbsentOrNull(r.Json, "payer"));
        Assert.True(IsAbsentOrNull(r.Json, "suppliers"));
        Assert.DoesNotContain("S-002", r.Raw);
    }

    [Fact(Skip = Pending.Be2)]
    public async Task Credit_Operator_SeesPayerAndEverySupplier()
    {
        var op = await _app.LoginAsync(AcceptanceApp.Operator);

        var r = await op.Get("/api/v1/credit");

        Assert.Equal(HttpStatusCode.OK, r.Status);
        Assert.Equal("OPERATOR", r.Str("view"));
        var payer = r.Json.GetProperty("payer");
        Assert.Equal("P-001", payer.GetProperty("id").GetString());
        Assert.Equal("50000.00", payer.GetProperty("limit").GetString());
        Assert.Equal("0.00", payer.GetProperty("reserved").GetString());
        Assert.Equal("0.00", payer.GetProperty("used").GetString());
        Assert.Equal("50000.00", payer.GetProperty("available").GetString());
        Assert.Equal(new[] { "S-001", "S-002" },
            r.Json.GetProperty("suppliers").EnumerateArray().Select(e => e.GetProperty("supplierId").GetString()).Order().ToArray());
    }

    [Fact(Skip = Pending.Be2)]
    public async Task Credit_WithoutToken_Returns401()
    {
        var r = await _app.Anonymous().Get("/api/v1/credit");

        Assert.Equal(HttpStatusCode.Unauthorized, r.Status);
        Assert.Equal("UNAUTHENTICATED", r.Code);
    }
}

