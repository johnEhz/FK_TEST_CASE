using System.Text;
using ProntoPago.Application.Pdf;
using ProntoPago.Application.Ports;
using ProntoPago.Infrastructure.Pdf;

namespace ProntoPago.UnitTests;

public sealed class MigraDocNegotiationPdfRendererTests
{
    private static readonly Guid Id = Guid.Parse("3f2b8c1e-6a4d-4c8e-9b1a-0d5e7f9a1b2c");
    private static readonly DateTimeOffset Now = new(2026, 3, 2, 10, 0, 0, TimeSpan.FromHours(-5));

    private readonly MigraDocNegotiationPdfRenderer _renderer = new();

    // Anexo B (fecha valor 2026-03-02): los montos salen tal cual del modelo, sin recalcular.
    private static NegotiationDetailView Detail(Guid id, string note = "Cotización creada")
    {
        QuoteItem[] items =
        [
            new("INV-001", 10_000.00m, 45, 0.1050m, 131.25m, 50.00m, 9_818.75m),
            new("INV-002", 2_500.50m, 30, 0.0900m, 18.75m, 12.50m, 2_469.25m),
            new("INV-004", 200.00m, 10, 0.0900m, 0.50m, 2.00m, 197.50m),
        ];
        var totals = new QuoteTotals(12_700.50m, 150.50m, 64.50m, 12_485.50m);
        var view = new NegotiationView(id, "CONFIRMED", "S-001", new DateOnly(2026, 3, 2), Now, Now.AddMinutes(15), Now, items, totals,
            "PAY-" + id.ToString("N"), 1, false);
        TimelineEvent[] timeline = [new(1, Now, "STATE_CHANGE", null, "QUOTED", "U-001", "corr-1", note, null, null, null, null, null)];
        return new NegotiationDetailView(view, timeline);
    }

    private static NegotiationPdfModel Model(bool global, params NegotiationDetailView[] details) =>
        new(global, "todas", global ? null : "S-001", Now, "corr-test", "P-001", "Corporación Ancla Demo S.A.", details,
            new QuoteTotals(details.Sum(d => d.Negotiation.Totals.Amount), details.Sum(d => d.Negotiation.Totals.Discount),
                details.Sum(d => d.Negotiation.Totals.Commission), details.Sum(d => d.Negotiation.Totals.Net)));

    [Fact]
    public void Render_Single_StartsWithPdfHeaderAndContainsNegotiationId()
    {
        var bytes = _renderer.Render(Model(false, Detail(Id)));

        Assert.Equal("%PDF-", Encoding.ASCII.GetString(bytes, 0, 5));
        Assert.Contains(Id.ToString("D"), PdfPlainText.Read(bytes));
    }

    [Fact]
    public void Render_AnnexBVectors_PrintsStoredAmountsWithTwoDecimals()
    {
        var text = PdfPlainText.Read(_renderer.Render(Model(false, Detail(Id))));

        foreach (var expected in new[] { "131.25", "50.00", "9818.75", "18.75", "12.50", "2469.25", "0.50", "2.00", "197.50", "0.1050", "12485.50" })
        {
            Assert.Contains(expected, text);
        }
    }

    [Fact]
    public void Render_AccentedText_DoesNotFailAndKeepsTheCharacters()
    {
        var bytes = _renderer.Render(Model(false, Detail(Id, "Ñandú ó é á í ü")));

        var text = PdfPlainText.Read(bytes);
        Assert.Contains("Ñandú", text);
        Assert.Contains("Corporación", text);
    }

    [Fact]
    public void Render_TextWithMarkupCharacters_IsPrintedAsText()
    {
        var text = PdfPlainText.Read(_renderer.Render(Model(false, Detail(Id, "<b>negrita</b> \\fs40 {x}"))));

        Assert.Contains("<b>negrita</b>", text);
    }

    [Fact]
    public void Render_GlobalWithoutNegotiations_SaysSinNegociaciones()
    {
        var bytes = _renderer.Render(Model(true));

        Assert.Equal("%PDF-", Encoding.ASCII.GetString(bytes, 0, 5));
        Assert.Contains("Sin negociaciones", PdfPlainText.Read(bytes));
    }

    [Fact]
    public void Render_GlobalWithSeveralNegotiations_ListsEachOneAndTheGeneralTotal()
    {
        var other = Guid.Parse("11111111-2222-3333-4444-555555555555");

        var text = PdfPlainText.Read(_renderer.Render(Model(true, Detail(Id), Detail(other))));

        Assert.Contains(Id.ToString("D"), text);
        Assert.Contains(other.ToString("D"), text);
        Assert.Contains("Total general", text);
        Assert.Contains("25401.00", text); // 2 x 12.700,50
    }
}