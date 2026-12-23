using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using MigraDoc.Rendering;
using PdfSharp.Fonts;
using ProntoPago.Application.Pdf;
using ProntoPago.Application.Ports;

namespace ProntoPago.Infrastructure.Pdf;

/// <summary>Único lugar que usa PDFsharp y MigraDoc (ADR-025). Imprime texto de la base como texto, sin interpretar marcado.</summary>
public sealed class MigraDocNegotiationPdfRenderer : INegotiationPdfRenderer
{
    private const int CellMax = 90;

    static MigraDocNegotiationPdfRenderer()
    {
        // Se fija una sola vez por proceso: PDFsharp no admite cambiarlo una vez que usó una fuente.
        GlobalFontSettings.FontResolver ??= new EmbeddedFontResolver();
    }

    public byte[] Render(NegotiationPdfModel model)
    {
        var document = new Document();
        document.Info.Title = model.IsGlobal
            ? $"Negociaciones ({model.FilterLabel})"
            : $"Negociación {model.Negotiations[0].Negotiation.Id:D}";
        document.Info.Author = "Pronto pago";
        DefineStyles(document);
        var section = document.AddSection();
        section.PageSetup.PageFormat = PageFormat.A4;
        section.PageSetup.LeftMargin = Unit.FromCentimeter(1.5);
        section.PageSetup.RightMargin = Unit.FromCentimeter(1.5);
        section.PageSetup.TopMargin = Unit.FromCentimeter(1.5);
        section.PageSetup.BottomMargin = Unit.FromCentimeter(2);
        AddFooter(section, model.CorrelationId);

        if (model.IsGlobal)
        {
            AddCover(section, model);
        }

        for (var i = 0; i < model.Negotiations.Count; i++)
        {
            if (model.IsGlobal || i > 0)
            {
                section.AddPageBreak();
            }

            AddNegotiation(section, model, model.Negotiations[i]);
        }

        if (model.IsGlobal && model.Negotiations.Count > 0)
        {
            section.AddParagraph("Total general (USD)", "Heading2");
            AddTotals(section, model.GrandTotals);
        }

        var renderer = new PdfDocumentRenderer { Document = document };
        renderer.RenderDocument();
        using var stream = new MemoryStream();
        renderer.PdfDocument.Save(stream, false);
        return stream.ToArray();
    }

    private static void DefineStyles(Document document)
    {
        var normal = document.Styles[StyleNames.Normal]!;
        normal.Font.Name = EmbeddedFontResolver.Family;
        normal.Font.Size = 9;
        normal.ParagraphFormat.SpaceAfter = Unit.FromPoint(3);
        var h1 = document.Styles[StyleNames.Heading1]!;
        h1.Font.Name = EmbeddedFontResolver.Family;
        h1.Font.Size = 16;
        h1.Font.Bold = true;
        h1.Font.Color = Colors.Black;
        h1.ParagraphFormat.SpaceAfter = Unit.FromPoint(6);
        var h2 = document.Styles[StyleNames.Heading2]!;
        h2.Font.Name = EmbeddedFontResolver.Family;
        h2.Font.Size = 11;
        h2.Font.Bold = true;
        h2.Font.Color = Colors.Black;
        h2.ParagraphFormat.SpaceBefore = Unit.FromPoint(10);
        h2.ParagraphFormat.SpaceAfter = Unit.FromPoint(4);
    }

    private static void AddFooter(Section section, string correlationId)
    {
        var footer = section.Footers.Primary.AddParagraph();
        footer.Format.Font.Size = 7;
        footer.Format.Alignment = ParagraphAlignment.Center;
        footer.AddText($"correlationId: {PdfText.Clip(correlationId, 64)}  |  Página ");
        footer.AddPageField();
        footer.AddText(" de ");
        footer.AddNumPagesField();
    }

    private static void AddCover(Section section, NegotiationPdfModel model)
    {
        section.AddParagraph("Negociaciones de pronto pago", "Heading1");
        var table = NewTable(section, 4.5, 13.5);
        AddRow(table, false, ["Filtro por estado", model.FilterLabel]);
        AddRow(table, false, ["Alcance", model.SupplierScope is null ? "Todos los proveedores" : $"Proveedor {PdfText.Clip(model.SupplierScope, CellMax)}"]);
        AddRow(table, false, ["Pagador", $"{PdfText.Clip(model.PayerId, CellMax)} {PdfText.Clip(model.PayerName, CellMax)}"]);
        AddRow(table, false, ["Generado", PdfText.Instant(model.GeneratedAt)]);
        AddRow(table, false, ["Negociaciones", model.Negotiations.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)]);
        if (model.Negotiations.Count == 0)
        {
            section.AddParagraph("Sin negociaciones").Format.SpaceBefore = Unit.FromPoint(12);
        }
    }

    private static void AddNegotiation(Section section, NegotiationPdfModel model, NegotiationDetailView detail)
    {
        var n = detail.Negotiation;
        section.AddParagraph($"Negociación {n.Id:D}", "Heading1");
        var header = NewTable(section, 4.5, 13.5);
        AddRow(header, false, ["Estado", n.Status]);
        AddRow(header, false, ["Proveedor", PdfText.Clip(n.SupplierId, CellMax)]);
        AddRow(header, false, ["Pagador", $"{PdfText.Clip(model.PayerId, CellMax)} {PdfText.Clip(model.PayerName, CellMax)}"]);
        AddRow(header, false, ["Creada", PdfText.Instant(n.CreatedAt)]);
        if (n.Status == "QUOTED")
        {
            AddRow(header, false, ["Vence la cotización", PdfText.Instant(n.ExpiresAt)]);
        }

        AddRow(header, false, ["Fecha valor", PdfText.Date(n.ValueDate)]);
        if (n.PaymentReference is not null)
        {
            AddRow(header, false, ["Referencia de pago", PdfText.Clip(n.PaymentReference, CellMax)]);
        }

        AddRow(header, false, ["Generado", PdfText.Instant(model.GeneratedAt)]);

        section.AddParagraph("Facturas (USD)", "Heading2");
        var invoices = NewTable(section, 3.5, 1.6, 2.0, 2.7, 2.6, 2.6, 3.0);
        var right = ParagraphAlignment.Right;
        AddRow(invoices, true, ["Factura", "Plazo", "Tasa anual", "Valor", "Descuento", "Comisión", "Neto"],
            [ParagraphAlignment.Left, right, right, right, right, right, right]);
        foreach (var item in n.Items)
        {
            AddRow(invoices, false,
                [PdfText.Clip(item.InvoiceId, CellMax), item.TermDays.ToString(System.Globalization.CultureInfo.InvariantCulture),
                 PdfText.Rate(item.AnnualRate), PdfText.Money(item.Amount), PdfText.Money(item.Discount),
                 PdfText.Money(item.Commission), PdfText.Money(item.Net)],
                [ParagraphAlignment.Left, right, right, right, right, right, right]);
        }

        section.AddParagraph("Totales (USD)", "Heading2");
        AddTotals(section, n.Totals);

        section.AddParagraph("Línea de tiempo", "Heading2");
        var timeline = NewTable(section, 0.9, 3.6, 3.0, 3.6, 2.6, 4.3);
        AddRow(timeline, true, ["#", "Instante", "Tipo", "Estado", "Actor", "Detalle"]);
        foreach (var e in detail.Timeline)
        {
            AddRow(timeline, false,
                [e.Sequence.ToString(System.Globalization.CultureInfo.InvariantCulture), PdfText.Instant(e.OccurredAt),
                 PdfText.Clip(e.Type, 30), $"{e.FromStatus ?? "-"} > {e.ToStatus ?? "-"}", PdfText.Clip(e.Actor, 30),
                 PdfText.Clip(Detail(e), CellMax)]);
        }
    }

    private static string Detail(TimelineEvent e)
    {
        var parts = new List<string> { e.Note };
        if (e.CreditMovement is not null && e.Amount is not null)
        {
            parts.Add($"{e.CreditScope} {e.CreditMovement} {PdfText.Money(e.Amount.Value)}");
        }

        if (e.Outcome is not null)
        {
            parts.Add($"resultado {e.Outcome}");
        }

        return string.Join(" | ", parts.Where(p => !string.IsNullOrWhiteSpace(p)));
    }

    private static void AddTotals(Section section, QuoteTotals totals)
    {
        var table = NewTable(section, 4.5, 4.5, 4.5, 4.5);
        var right = ParagraphAlignment.Right;
        AddRow(table, true, ["Valor", "Descuento", "Comisión", "Neto"], [right, right, right, right]);
        AddRow(table, false,
            [PdfText.Money(totals.Amount), PdfText.Money(totals.Discount), PdfText.Money(totals.Commission), PdfText.Money(totals.Net)],
            [right, right, right, right]);
    }

    private static Table NewTable(Section section, params double[] widthsCm)
    {
        var table = section.AddTable();
        table.Borders.Width = 0.25;
        table.Borders.Color = Colors.Gray;
        table.TopPadding = Unit.FromPoint(2);
        table.BottomPadding = Unit.FromPoint(2);
        foreach (var width in widthsCm)
        {
            table.AddColumn(Unit.FromCentimeter(width));
        }

        return table;
    }

    private static void AddRow(Table table, bool header, string[] cells, ParagraphAlignment[]? alignments = null)
    {
        var row = table.AddRow();
        if (header)
        {
            row.HeadingFormat = true;
            row.Shading.Color = Colors.LightGray;
            row.Format.Font.Bold = true;
        }

        for (var i = 0; i < cells.Length; i++)
        {
            row.Cells[i].AddParagraph(cells[i]);
            if (alignments is not null)
            {
                row.Cells[i].Format.Alignment = alignments[i];
            }
        }
    }
}