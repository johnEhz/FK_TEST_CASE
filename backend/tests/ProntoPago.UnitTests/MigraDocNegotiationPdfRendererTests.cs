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
    private static NegotiationDetailView Detail(Guid id, string note = "Cotización creada", string status = "CONFIRMED")
    {
        QuoteItem[] items =
        [
            new("INV-001", 10_000.00m, 45, 0.1050m, 131.25m, 50.00m, 9_818.75m),
            new("INV-002", 2_500.50m, 30, 0.0900m, 18.75m, 12.50m, 2_469.25m),
            new("INV-004", 200.00m, 10, 0.0900m, 0.50m, 2.00m, 197.50m),
        ];
        var totals = new QuoteTotals(12_700.50m, 150.50m, 64.50m, 12_485.50m);
        var view = new NegotiationView(id, status, "S-001", new DateOnly(2026, 3, 2), Now, Now.AddMinutes(15), Now, items, totals,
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

        foreach (var expected in new[] { "$131.25", "$50.00", "$9,818.75", "$18.75", "$12.50", "$2,469.25", "$0.50", "$2.00", "$197.50", "10.50 %", "9.00 %", "45 d", "10 d", "$12,700.50", "$12,485.50", "$215.00" })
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
    public void Render_Single_HasBankStyleSectionsSpanishStatusAndFooter()
    {
        var text = PdfPlainText.Read(_renderer.Render(Model(false, Detail(Id))));

        foreach (var expected in new[] { "Pronto pago", "Detalle de negociación", "Confirmada", "Neto a recibir", "Descuento + comisión",
                     "Referencia de pago", "Fecha valor", "Línea de tiempo", "Generado 2026-03-02 10:00 -05:00", "Página 1 de 1" })
        {
            Assert.Contains(expected, text, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Theory]
    [InlineData("DISBURSED", "Desembolsada")]
    [InlineData("CONFIRMED", "Confirmada")]
    [InlineData("DISBURSING", "En desembolso")]
    [InlineData("DISBURSEMENT_FAILED", "Falló el desembolso")]
    [InlineData("CANCELLED", "Cancelada")]
    [InlineData("CLOSED", "Cerrada")]
    [InlineData("EXPIRED", "Vencida")]
    [InlineData("QUOTED", "Cotizada")]
    public void Status_HasSpanishLabel(string status, string label) => Assert.Equal(label, PdfStatus.Label(status));

    [Theory]
    [InlineData("QUOTED", "Neto a recibir")]
    [InlineData("CONFIRMED", "Neto a recibir")]
    [InlineData("DISBURSING", "Neto a recibir")]
    [InlineData("DISBURSEMENT_FAILED", "Neto a recibir")]
    [InlineData("DISBURSED", "Neto pagado")]
    [InlineData("CANCELLED", "Neto")]
    [InlineData("CLOSED", "Neto")]
    [InlineData("EXPIRED", "Neto")]
    public void NetLabel_DependsOnStatus(string status, string label) => Assert.Equal(label, PdfStatus.NetLabel(status));

    [Theory]
    [InlineData("QUOTED", "Cotizada")]
    [InlineData("CONFIRMED", "Confirmada")]
    [InlineData("DISBURSING", "En desembolso")]
    [InlineData("DISBURSED", "Desembolsada")]
    [InlineData("DISBURSEMENT_FAILED", "Falló el desembolso")]
    [InlineData("CANCELLED", "Cancelada")]
    [InlineData("CLOSED", "Cerrada")]
    [InlineData("EXPIRED", "Vencida")]
    public void Render_Single_PerStatus_ShowsPillAndRightNetLabel(string status, string pill)
    {
        var bytes = _renderer.Render(Model(false, Detail(Id, status: status)));
        var text = PdfPlainText.Read(bytes);

        // El extractor de texto puede perder espacios entre palabras de la misma pastilla.
        Assert.Contains(pill.Replace(" ", ""), text.Replace(" ", ""));
        Assert.Contains(PdfStatus.NetLabel(status), text);
        Assert.Equal(status == "DISBURSED", text.Contains("Neto pagado"));
        Assert.Equal(status is "QUOTED" or "CONFIRMED" or "DISBURSING" or "DISBURSEMENT_FAILED", text.Contains("Neto a recibir"));
        var dir = Path.Combine(Path.GetTempPath(), "prontopago-pdf-status");
        Directory.CreateDirectory(dir);
        File.WriteAllBytes(Path.Combine(dir, status + ".pdf"), bytes);
    }

    [Theory]
    [InlineData("QUOTED")]
    [InlineData("CONFIRMED")]
    [InlineData("DISBURSING")]
    [InlineData("DISBURSED")]
    [InlineData("DISBURSEMENT_FAILED")]
    [InlineData("CANCELLED")]
    [InlineData("CLOSED")]
    [InlineData("EXPIRED")]
    public void StatusColors_HaveAaContrastOnTheirBackgroundAndOnWhite(string status)
    {
        Assert.True(Contrast(PdfStatus.Color(status), PdfStatus.Background(status)) >= 4.5);
        Assert.True(Contrast(PdfStatus.Color(status), MigraDoc.DocumentObjectModel.Colors.White) >= 4.5);
    }

    private static double Contrast(MigraDoc.DocumentObjectModel.Color a, MigraDoc.DocumentObjectModel.Color b)
    {
        static double Lum(MigraDoc.DocumentObjectModel.Color c)
        {
            static double Ch(uint v)
            {
                var s = v / 255.0;
                return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
            }

            return 0.2126 * Ch(c.R) + 0.7152 * Ch(c.G) + 0.0722 * Ch(c.B);
        }

        var (hi, lo) = (Math.Max(Lum(a), Lum(b)), Math.Min(Lum(a), Lum(b)));
        return (hi + 0.05) / (lo + 0.05);
    }
    [Fact]
    public void Render_Timeline_ShowsLocalTimeAndNeverRawEventTypes()
    {
        var detail = Detail(Id, "Cupo del pagador reservado") with
        {
            Timeline =
            [
                new(1, Now.ToUniversalTime(), "STATE_CHANGE", null, "CONFIRMED", "U-001", "c", "Confirmada", null, null, null, null, null),
                new(2, Now, "CREDIT_MOVEMENT", null, null, "U-001", "c", "Cupo del pagador reservado", "PAYER", "RESERVE", 12_700.50m, null, null),
            ],
        };

        var text = PdfPlainText.Read(_renderer.Render(Model(false, detail)));

        Assert.DoesNotContain("STATE_CHANGE", text);
        Assert.DoesNotContain("CREDIT_MOVEMENT", text);
        Assert.Contains("2026-03-02 10:00", text); // 15:00 UTC se muestra en UTC-5
        Assert.Contains("Cupo del pagador reservado: $12,700.50", text);
    }

    [Fact]
    public void Money_AndRate_FormatForDisplay()
    {
        Assert.Equal("$12,700.50", PdfText.Money(12_700.50m));
        Assert.Equal("$0.50", PdfText.Money(0.5m));
        Assert.Equal("10.50 %", PdfText.Rate(0.1050m));
        Assert.Equal("45 d", PdfText.Term(45));
    }

    [Fact]
    public void Render_LongUnbrokenTexts_AreClippedSoTheyStayInsideTheirCell()
    {
        var text = PdfPlainText.Read(_renderer.Render(Model(false, Detail(Id, new string('x', 400)))));

        Assert.DoesNotContain(new string('x', 120), text);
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

        Assert.Contains(PdfText.ShortId(Id), text);
        Assert.Contains(PdfText.ShortId(other), text);
        Assert.Contains("Totales", text);
        Assert.Contains("$25,401.00", text); // 2 x 12.700,50
    }
}