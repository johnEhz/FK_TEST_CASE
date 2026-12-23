using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using MigraDoc.Rendering;
using PdfSharp.Fonts;
using ProntoPago.Application.Pdf;
using ProntoPago.Application.Ports;

namespace ProntoPago.Infrastructure.Pdf;

/// <summary>
/// Único lugar que usa PDFsharp y MigraDoc (ADR-025). Estilo "Banca moderna". Imprime texto de la base como texto, sin interpretar marcado.
/// Solo da formato: ningún monto se calcula aquí, salvo la suma descuento + comisión de cada cifra ya redondeada y guardada.
/// </summary>
public sealed class MigraDocNegotiationPdfRenderer : INegotiationPdfRenderer
{
    private const int CellMax = 90;
    private const double PageWidthCm = 18;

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
        section.PageSetup.TopMargin = Unit.FromCentimeter(1.2);
        section.PageSetup.BottomMargin = Unit.FromCentimeter(2);
        AddFooter(section, model.GeneratedAt);

        if (model.IsGlobal)
        {
            AddList(section, model);
        }
        else
        {
            AddNegotiation(section, model, model.Negotiations[0]);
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
        normal.Font.Color = PdfPalette.Text;
        normal.ParagraphFormat.SpaceAfter = Unit.FromPoint(2);
        var h2 = document.Styles[StyleNames.Heading2]!;
        h2.Font.Name = EmbeddedFontResolver.Family;
        h2.Font.Size = 11;
        h2.Font.Bold = true;
        h2.Font.Color = PdfPalette.Header;
        h2.ParagraphFormat.SpaceBefore = Unit.FromPoint(14);
        h2.ParagraphFormat.SpaceAfter = Unit.FromPoint(5);
        h2.ParagraphFormat.KeepWithNext = true;
    }

    // Pie: "Generado <fecha -05:00>" a la izquierda y "Página X de Y" a la derecha.
    private static void AddFooter(Section section, DateTimeOffset generatedAt)
    {
        var footer = section.Footers.Primary.AddParagraph();
        footer.Format.Font.Size = 8;
        footer.Format.Font.Color = PdfPalette.Muted;
        footer.Format.TabStops.AddTabStop(Unit.FromCentimeter(PageWidthCm), TabAlignment.Right);
        footer.AddText($"Generado {PdfText.Instant(generatedAt)}");
        footer.AddTab();
        footer.AddText("Página ");
        footer.AddPageField();
        footer.AddText(" de ");
        footer.AddNumPagesField();
    }

    // Cabecera verde oscura con título, pastilla de estado (opcional) e id corto o conteo, y la franja fina debajo.
    private static void AddBand(Section section, string subtitle, string? status, string rightText)
    {
        var band = section.AddTable();
        band.AddColumn(Unit.FromCentimeter(9.6));
        band.AddColumn(Unit.FromCentimeter(4.4));
        band.AddColumn(Unit.FromCentimeter(PageWidthCm - 14.0));
        var row = band.AddRow();
        row.Height = Unit.FromCentimeter(1.9);
        row.HeightRule = RowHeightRule.AtLeast;
        row.VerticalAlignment = VerticalAlignment.Center;
        row.Shading.Color = PdfPalette.Header;
        row.Format.Font.Color = PdfPalette.White;

        var title = row.Cells[0].AddParagraph();
        title.Format.LeftIndent = Unit.FromPoint(10);
        title.Format.Font.Size = 20;
        title.Format.Font.Bold = true;
        title.AddText("Pronto pago");
        var sub = row.Cells[0].AddParagraph(subtitle);
        sub.Format.LeftIndent = Unit.FromPoint(10);
        sub.Format.Font.Size = 10;

        if (status is not null)
        {
            // Pastilla: tabla interior de una fila, con fondo suave y texto oscuro, centrada en la celda. Sin bordes.
            row.Cells[1].Format.Alignment = ParagraphAlignment.Center;
            var pillTable = row.Cells[1].Elements.AddTable();
            pillTable.Borders.Visible = false;
            pillTable.Rows.Alignment = RowAlignment.Center;
            pillTable.AddColumn(Unit.FromCentimeter(3.6));
            var pillRow = pillTable.AddRow();
            pillRow.Height = Unit.FromPoint(17);
            pillRow.HeightRule = RowHeightRule.Exactly;
            pillRow.VerticalAlignment = VerticalAlignment.Center;
            pillRow.Shading.Color = PdfStatus.Background(status);
            var text = pillRow.Cells[0].AddParagraph(PdfStatus.Label(status));
            text.Format.Alignment = ParagraphAlignment.Center;
            text.Format.SpaceAfter = Unit.FromPoint(0);
            text.Format.Font.Color = PdfStatus.Color(status);
            text.Format.Font.Bold = true;
            text.Format.Font.Size = 9;
        }
        var right = row.Cells[2].AddParagraph(rightText);
        right.Format.Alignment = ParagraphAlignment.Right;
        right.Format.RightIndent = Unit.FromPoint(10);
        right.Format.Font.Bold = true;
        right.Format.Font.Size = 12;

        var stripe = section.AddTable();
        stripe.AddColumn(Unit.FromCentimeter(PageWidthCm));
        var line = stripe.AddRow();
        line.Height = Unit.FromPoint(4);
        line.HeightRule = RowHeightRule.Exactly;
        line.Shading.Color = PdfPalette.Accent;
        line.Cells[0].AddParagraph().Format.Font.Size = 1;
        section.AddParagraph().Format.SpaceAfter = Unit.FromPoint(6);
    }

    // Tres cifras: Valor, Descuento + comisión y Neto resaltado (su etiqueta depende del estado).
    private static void AddKeyFigures(Section section, QuoteTotals totals, string netLabel)
    {
        var table = section.AddTable();
        table.Borders.Color = PdfPalette.Line;
        table.Borders.Width = 0.5;
        for (var i = 0; i < 3; i++)
        {
            table.AddColumn(Unit.FromCentimeter(PageWidthCm / 3));
        }

        var row = table.AddRow();
        row.TopPadding = Unit.FromPoint(7);
        row.BottomPadding = Unit.FromPoint(7);
        AddFigure(row.Cells[0], "Valor", PdfText.Money(totals.Amount), false);
        AddFigure(row.Cells[1], "Descuento + comisión", PdfText.Money(totals.Discount + totals.Commission), false);
        AddFigure(row.Cells[2], netLabel, PdfText.Money(totals.Net), true);
    }

    private static void AddFigure(Cell cell, string label, string value, bool highlight)
    {
        var caption = cell.AddParagraph(label);
        caption.Format.LeftIndent = Unit.FromPoint(8);
        caption.Format.Font.Size = 8;
        var amount = cell.AddParagraph(value);
        amount.Format.LeftIndent = Unit.FromPoint(8);
        amount.Format.Font.Size = 16;
        amount.Format.Font.Bold = true;
        if (highlight)
        {
            cell.Shading.Color = PdfPalette.Accent;
            cell.Format.Font.Color = PdfPalette.White;
        }
        else
        {
            caption.Format.Font.Color = PdfPalette.Muted;
        }
    }

    // Línea de datos: etiqueta pequeña y valor debajo.
    private static void AddFacts(Section section, params (string Label, string Value, double WidthCm)[] facts)
    {
        var table = section.AddTable();
        foreach (var fact in facts)
        {
            table.AddColumn(Unit.FromCentimeter(fact.WidthCm));
        }

        var row = table.AddRow();
        row.TopPadding = Unit.FromPoint(8);
        for (var i = 0; i < facts.Length; i++)
        {
            var label = row.Cells[i].AddParagraph(facts[i].Label);
            label.Format.Font.Size = 7.5;
            label.Format.Font.Color = PdfPalette.Muted;
            var value = row.Cells[i].AddParagraph(PdfText.Clip(facts[i].Value, CellMax));
            value.Format.Font.Size = 9;
            value.Format.Font.Bold = true;
        }
    }

    private static void AddNegotiation(Section section, NegotiationPdfModel model, NegotiationDetailView detail)
    {
        var n = detail.Negotiation;
        AddBand(section, "Detalle de negociación", n.Status, PdfText.ShortId(n.Id));
        AddKeyFigures(section, n.Totals, PdfStatus.NetLabel(n.Status));
        AddFacts(section,
            ("PROVEEDOR", n.SupplierId, 3.0),
            ("PAGADOR", $"{model.PayerId} {model.PayerName}", 6.0),
            ("FECHA VALOR", PdfText.Date(n.ValueDate), 3.0),
            ("REFERENCIA DE PAGO", n.PaymentReference ?? "-", 6.0));
        AddFacts(section, ("NEGOCIACIÓN", n.Id.ToString("D"), PageWidthCm));

        section.AddParagraph("Facturas", "Heading2");
        var invoices = NewTable(section, 3.2, 1.8, 2.2, 2.8, 2.6, 2.6, 2.8);
        var right = ParagraphAlignment.Right;
        ParagraphAlignment[] aligns = [ParagraphAlignment.Left, right, right, right, right, right, right];
        AddRow(invoices, true, ["Factura", "Plazo", "Tasa", "Valor", "Descuento", "Comisión", "Neto"], aligns);
        foreach (var item in n.Items)
        {
            AddRow(invoices, false,
                [PdfText.Clip(item.InvoiceId, CellMax), PdfText.Term(item.TermDays), PdfText.Rate(item.AnnualRate),
                 PdfText.Money(item.Amount), PdfText.Money(item.Discount), PdfText.Money(item.Commission), PdfText.Money(item.Net)],
                aligns, boldColumn: 6);
        }

        section.AddParagraph("Línea de tiempo", "Heading2");
        foreach (var e in detail.Timeline)
        {
            var bullet = section.AddParagraph();
            bullet.Format.LeftIndent = Unit.FromCentimeter(0.6);
            bullet.Format.FirstLineIndent = Unit.FromCentimeter(-0.6);
            bullet.Format.TabStops.AddTabStop(Unit.FromCentimeter(0.6));
            bullet.Format.SpaceAfter = Unit.FromPoint(3);
            bullet.AddText("•\t");
            bullet.AddFormattedText(PdfText.LocalTime(e.OccurredAt) + "  ", TextFormat.Bold);
            bullet.AddText(PdfTimelineText.Phrase(e));
        }
    }

    // Lista: una fila por negociación, con el estado de color, y los totales al final.
    private static void AddList(Section section, NegotiationPdfModel model)
    {
        var count = model.Negotiations.Count;
        AddBand(section, "Negociaciones", null, count == 1 ? "1 negociación" : $"{count} negociaciones");
        AddFacts(section,
            ("FILTRO POR ESTADO", model.FilterLabel, 4.5),
            ("ALCANCE", model.SupplierScope is null ? "Todos los proveedores" : $"Proveedor {model.SupplierScope}", 5.0),
            ("PAGADOR", $"{model.PayerId} {model.PayerName}", 8.5));

        if (count == 0)
        {
            section.AddParagraph("Sin negociaciones").Format.SpaceBefore = Unit.FromPoint(14);
            return;
        }

        section.AddParagraph("Negociaciones", "Heading2");
        var table = NewTable(section, 2.2, 1.9, 3.0, 2.2, 1.2, 2.5, 2.5, 2.5);
        var right = ParagraphAlignment.Right;
        ParagraphAlignment[] aligns = [ParagraphAlignment.Left, ParagraphAlignment.Left, ParagraphAlignment.Left, ParagraphAlignment.Left, right, right, right, right];
        AddRow(table, true, ["Negociación", "Proveedor", "Estado", "Fecha valor", "Fact.", "Valor", "Desc. + com.", "Neto"], aligns);
        foreach (var d in model.Negotiations)
        {
            var n = d.Negotiation;
            var row = AddRow(table, false,
                [PdfText.ShortId(n.Id), PdfText.Clip(n.SupplierId, 12), PdfStatus.Label(n.Status), PdfText.Date(n.ValueDate),
                 n.Items.Count.ToString(System.Globalization.CultureInfo.InvariantCulture), PdfText.Money(n.Totals.Amount),
                 PdfText.Money(n.Totals.Discount + n.Totals.Commission), PdfText.Money(n.Totals.Net)],
                aligns, boldColumn: 7);
            var status = row.Cells[2].Elements.LastObject as Paragraph;
            status!.Format.Font.Color = PdfStatus.Color(n.Status);
            status.Format.Font.Bold = true;
        }

        section.AddParagraph("Totales", "Heading2");
        AddKeyFigures(section, model.GrandTotals, "Neto");
    }

    private static Table NewTable(Section section, params double[] widthsCm)
    {
        var table = section.AddTable();
        table.Borders.Visible = false;
        table.Borders.Bottom.Visible = true;
        table.Borders.Bottom.Color = PdfPalette.Line;
        table.Borders.Bottom.Width = 0.5;
        table.TopPadding = Unit.FromPoint(4);
        table.BottomPadding = Unit.FromPoint(4);
        table.LeftPadding = Unit.FromPoint(4);
        table.RightPadding = Unit.FromPoint(4);
        foreach (var width in widthsCm)
        {
            table.AddColumn(Unit.FromCentimeter(width));
        }

        return table;
    }

    private static Row AddRow(Table table, bool header, string[] cells, ParagraphAlignment[] alignments, int boldColumn = -1)
    {
        var row = table.AddRow();
        row.VerticalAlignment = VerticalAlignment.Center;
        if (header)
        {
            row.HeadingFormat = true;
            row.Shading.Color = PdfPalette.TableHead;
            row.Format.Font.Bold = true;
            row.Format.Font.Color = PdfPalette.Header;
        }

        for (var i = 0; i < cells.Length; i++)
        {
            var paragraph = row.Cells[i].AddParagraph(cells[i]);
            paragraph.Format.Alignment = alignments[i];
            if (!header && i == boldColumn)
            {
                paragraph.Format.Font.Bold = true;
            }
        }

        return row;
    }
}
