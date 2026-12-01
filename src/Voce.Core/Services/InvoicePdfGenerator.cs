using System.Globalization;
using System.Text.RegularExpressions;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using Voce.Core.Models;

namespace Voce.Core.Services;

/// <summary>Renders an invoice to an A4 PDF using an <see cref="InvoiceLayout"/>.</summary>
public static class InvoicePdfGenerator
{
    static InvoicePdfGenerator()
    {
        // Free for individuals and small businesses: https://www.questpdf.com/license/
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public static void Generate(Invoice inv, string path, InvoiceLayout? layout = null)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        File.WriteAllBytes(path, GenerateBytes(inv, layout));
    }

    public static byte[] GenerateBytes(Invoice inv, InvoiceLayout? layout = null) =>
        Build(inv, layout ?? new InvoiceLayout()).GeneratePdf();

    /// <summary>PNG of the first page, for the layout editor's live preview.</summary>
    public static byte[] RenderPreviewPng(Invoice inv, InvoiceLayout layout, int dpi = 96) =>
        Build(inv, layout).GenerateImages(new ImageGenerationSettings { ImageFormat = ImageFormat.Png, RasterDpi = dpi }).First();

    private static Document Build(Invoice inv, InvoiceLayout L)
    {
        var s = new Style(L);
        return Document.Create(doc => doc.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin((float)Math.Clamp(L.PageMarginMm, 5, 50), Unit.Millimetre);
            page.DefaultTextStyle(t => t.FontSize(s.Base).FontColor(s.Text).FontFamily(L.FontFamily, Fonts.Lato));

            page.Header().Element(c => Header(c, inv, L, s));
            page.Content().PaddingVertical(s.Section).Element(c => Content(c, inv, L, s));
            page.Footer().AlignCenter().Text(t =>
            {
                t.DefaultTextStyle(x => x.FontSize(s.Base * 0.8f).FontColor(s.Muted));
                foreach (var part in Regex.Split(L.FooterText, @"(\{PAGE\}|\{PAGES\})"))
                {
                    if (part == "{PAGE}") t.CurrentPageNumber();
                    else if (part == "{PAGES}") t.TotalPages();
                    else if (part.Length > 0) t.Span(Fill(part, inv, L));
                }
            });
        }));
    }

    /// <summary>Resolved, validated values used while drawing.</summary>
    private sealed class Style(InvoiceLayout l)
    {
        public readonly string Accent = InvoiceLayout.Colour(l.AccentColour, "#2F3E5C");
        public readonly string Text = InvoiceLayout.Colour(l.TextColour, "#212121");
        public readonly string Muted = InvoiceLayout.Colour(l.MutedColour, "#757575");
        public readonly string HeaderText = InvoiceLayout.Colour(l.TableHeaderTextColour, "#FFFFFF");
        public readonly string Rule = InvoiceLayout.Colour(l.RuleColour, "#E0E0E0");
        public readonly string Box = InvoiceLayout.Colour(l.PaymentBoxColour, "#F5F5F5");
        public readonly float Base = (float)Math.Clamp(l.BaseFontSize, 6, 20);
        public readonly float Name = (float)Math.Clamp(l.NameFontSize, 8, 48);
        public readonly float Title = (float)Math.Clamp(l.TitleFontSize, 8, 60);
        public readonly float Section = (float)Math.Clamp(l.SectionSpacing, 0, 60);
        public readonly float Pad = (float)Math.Clamp(l.RowPadding, 0, 20);
    }

    /// <summary>Replaces {NUMBER} {DATE} {DUE_DATE} {NAME} {EMPLOYER} {TOTAL}.</summary>
    public static string Fill(string text, Invoice inv, InvoiceLayout L) => text
        .Replace("{NUMBER}", inv.Number, StringComparison.OrdinalIgnoreCase)
        .Replace("{DUE_DATE}", inv.DueDate is { } d ? FormatDate(d, L.DateFormat) : "", StringComparison.OrdinalIgnoreCase)
        .Replace("{DATE}", FormatDate(inv.IssueDate, L.DateFormat), StringComparison.OrdinalIgnoreCase)
        .Replace("{NAME}", inv.FromSingerName, StringComparison.OrdinalIgnoreCase)
        .Replace("{EMPLOYER}", inv.BillToName, StringComparison.OrdinalIgnoreCase)
        .Replace("{TOTAL}", Money.Format(inv.Total), StringComparison.OrdinalIgnoreCase);

    private static string FormatDate(DateOnly d, string format)
    {
        try { return d.ToString(string.IsNullOrWhiteSpace(format) ? "d MMMM yyyy" : format, Money.UkCulture); }
        catch (FormatException) { return d.ToString("d MMMM yyyy", Money.UkCulture); }
    }

    private static void Header(IContainer c, Invoice inv, InvoiceLayout L, Style s) => c.Column(col =>
    {
        col.Item().Row(row =>
        {
            row.RelativeItem().Column(left =>
            {
                left.Item().Text(inv.FromSingerName).FontSize(s.Name).Bold().FontColor(s.Accent);
                if (L.ShowVoicePart && !string.IsNullOrWhiteSpace(inv.FromVoicePart))
                    left.Item().Text(inv.FromVoicePart).FontSize(s.Base + 1).Italic();
                left.Item().PaddingTop(6).Element(e => MultiLine(e, inv.FromAddress));
                if (!string.IsNullOrWhiteSpace(inv.FromEmail)) left.Item().Text(inv.FromEmail);
                if (!string.IsNullOrWhiteSpace(inv.FromPhone)) left.Item().Text(inv.FromPhone);
                if (!string.IsNullOrWhiteSpace(inv.FromUtr)) left.Item().Text($"{Fill(L.UtrLabel, inv, L)}: {inv.FromUtr}");
            });
            row.ConstantItem(220).AlignRight().Column(right =>
            {
                right.Item().AlignRight().Text(Fill(L.Title, inv, L)).FontSize(s.Title).Bold().FontColor(s.Accent);
                right.Item().PaddingTop(8).Element(e => KeyValue(e, Fill(L.NumberLabel, inv, L), inv.Number));
                right.Item().Element(e => KeyValue(e, Fill(L.DateLabel, inv, L), FormatDate(inv.IssueDate, L.DateFormat)));
                if (inv.DueDate is { } due)
                    right.Item().Element(e => KeyValue(e, Fill(L.DueLabel, inv, L), FormatDate(due, L.DateFormat)));
            });
        });
        col.Item().PaddingTop(12).LineHorizontal(1).LineColor(s.Accent);
    });

    /// <summary>Prints each line of a multi-line value on its own line (handles \r, \n and \r\n).</summary>
    private static void MultiLine(IContainer c, string value) => c.Column(col =>
    {
        foreach (var line in TextUtil.Lines(value))
            col.Item().Text(line);
    });

    private static void KeyValue(IContainer c, string key, string value) => c.Row(r =>
    {
        r.RelativeItem().AlignRight().Text(key.Length > 0 ? key + ":" : "").SemiBold();
        r.ConstantItem(110).AlignRight().Text(value);
    });

    private static void Content(IContainer c, Invoice inv, InvoiceLayout L, Style s) => c.Column(col =>
    {
        col.Spacing(s.Section);

        col.Item().Column(bill =>
        {
            bill.Item().Text(Fill(L.BillToLabel, inv, L)).FontSize(s.Base * 0.9f).SemiBold().FontColor(s.Muted);
            bill.Item().Text(inv.BillToName).Bold();
            if (!string.IsNullOrWhiteSpace(inv.BillToAddress)) bill.Item().Element(e => MultiLine(e, inv.BillToAddress));
        });

        var hasDates = inv.Lines.Any(l => l.Date is not null);
        col.Item().Table(table =>
        {
            table.ColumnsDefinition(cd =>
            {
                if (hasDates) cd.ConstantColumn(80);
                cd.RelativeColumn();
                cd.ConstantColumn(90);
            });
            table.Header(h =>
            {
                if (hasDates) h.Cell().Background(s.Accent).Padding(s.Pad).Text(Fill(L.DateColumnLabel, inv, L)).FontColor(s.HeaderText).SemiBold();
                h.Cell().Background(s.Accent).Padding(s.Pad).Text(Fill(L.DescriptionColumnLabel, inv, L)).FontColor(s.HeaderText).SemiBold();
                h.Cell().Background(s.Accent).Padding(s.Pad).AlignRight().Text(Fill(L.AmountColumnLabel, inv, L)).FontColor(s.HeaderText).SemiBold();
            });
            foreach (var line in inv.Lines)
            {
                if (hasDates)
                    table.Cell().BorderBottom(0.5f).BorderColor(s.Rule).Padding(s.Pad)
                        .Text(line.Date is { } d ? FormatDate(d, L.LineDateFormat) : "");
                table.Cell().BorderBottom(0.5f).BorderColor(s.Rule).Padding(s.Pad).Row(r =>
                {
                    foreach (var cell in line.Description.Split('\t'))
                        r.RelativeItem().Text(cell);
                });
                table.Cell().BorderBottom(0.5f).BorderColor(s.Rule).Padding(s.Pad).AlignRight().Text(Money.Format(line.Fee));
            }
            table.Cell().ColumnSpan(hasDates ? 2u : 1u).Padding(s.Pad).AlignRight().Text(Fill(L.TotalLabel, inv, L)).Bold();
            table.Cell().Padding(s.Pad).AlignRight().Text(Money.Format(inv.Total)).Bold().FontSize(s.Base + 2);
        });

        if (!string.IsNullOrWhiteSpace(inv.Notes))
            col.Item().Element(e => MultiLine(e, inv.Notes));

        if (L.ShowPaymentBox)
        {
            col.Item().Background(s.Box).Padding(12).Column(pay =>
            {
                pay.Spacing(2);
                pay.Item().Text(Fill(L.PaymentHeading, inv, L)).Bold().FontColor(s.Accent);
                var instructions = Fill(inv.DueDate is null ? L.PaymentInstructionsNoDueDate : L.PaymentInstructionsWithDueDate, inv, L);
                if (!string.IsNullOrWhiteSpace(instructions)) pay.Item().PaddingBottom(4).Text(instructions);
                if (!string.IsNullOrWhiteSpace(inv.FromAccountName)) pay.Item().Element(e => PayRow(e, Fill(L.AccountNameLabel, inv, L), inv.FromAccountName));
                if (!string.IsNullOrWhiteSpace(inv.FromBankName)) pay.Item().Element(e => PayRow(e, Fill(L.BankLabel, inv, L), inv.FromBankName));
                if (!string.IsNullOrWhiteSpace(inv.FromSortCode)) pay.Item().Element(e => PayRow(e, Fill(L.SortCodeLabel, inv, L), inv.FromSortCode));
                if (!string.IsNullOrWhiteSpace(inv.FromAccountNumber)) pay.Item().Element(e => PayRow(e, Fill(L.AccountNumberLabel, inv, L), inv.FromAccountNumber));
                if (L.ShowReference) pay.Item().Element(e => PayRow(e, Fill(L.ReferenceLabel, inv, L), inv.Number));
            });
        }

        var closing = Fill(L.ClosingText, inv, L);
        if (!string.IsNullOrWhiteSpace(closing))
            col.Item().AlignCenter().Text(closing).Italic().FontColor(s.Muted);
    });

    private static void PayRow(IContainer c, string key, string value) => c.Row(r =>
    {
        r.ConstantItem(110).Text(key).SemiBold();
        r.RelativeItem().Text(value);
    });
}
