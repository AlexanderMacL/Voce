using Voce.Core.Data;
using Voce.Core.Models;
using Voce.Core.Services;

namespace Voce.Core.Tests;

public class LayoutTests
{
    [Fact]
    public void Layout_round_trips_through_settings_and_tolerates_bad_json()
    {
        using var t = new TestDb();
        var settings = new SettingsRepository(t.Db);
        var layout = new InvoiceLayout { BillToLabel = "To", AccentColour = "#112233", BaseFontSize = 11 };
        settings.Layout = layout;
        var back = settings.Layout;
        Assert.Equal("To", back.BillToLabel);
        Assert.Equal("#112233", back.AccentColour);
        Assert.Equal(11, back.BaseFontSize);
        Assert.Equal("Thank you.", back.ClosingText);

        settings.Set(SettingsRepository.LayoutKey, "{not json");
        Assert.Equal("INVOICE", settings.Layout.Title);
    }

    private static Invoice Sample(DateOnly? due) => new()
    {
        Number = "2026-11-17-001", IssueDate = new DateOnly(2026, 11, 17), DueDate = due,
        BillToName = "Church A", BillToAddress = "Line 1\rLine 2\r\nLine 3", FromSingerName = "Jane",
        FromAddress = "1 Street\rTown",
        Lines =
        {
            new InvoiceLine { Date = new DateOnly(2026, 11, 1), Description = "Evensong", Fee = 86m },
            new InvoiceLine { Date = new DateOnly(2026, 11, 8), Description = "Evensong", Fee = 86m },
            new InvoiceLine { Description = "Note" },
        },
    };

    [Fact]
    public void Fill_replaces_placeholders()
    {
        var text = InvoicePdfGenerator.Fill("{NAME} → {EMPLOYER}: {NUMBER} {DATE} due {DUE_DATE} {TOTAL}", Sample(new DateOnly(2026, 12, 17)), new InvoiceLayout());
        Assert.Equal("Jane → Church A: 2026-11-17-001 17 November 2026 due 17 December 2026 £172.00", text);
    }

    [Fact]
    public void Renders_pdf_and_preview_with_custom_layout_and_no_due_date()
    {
        var layout = new InvoiceLayout { AccentColour = "not a colour", DateFormat = "%%bad", FooterText = "p{PAGE}/{PAGES}" };
        var pdf = InvoicePdfGenerator.GenerateBytes(Sample(null), layout);
        Assert.True(pdf.Length > 1000);
        var png = InvoicePdfGenerator.RenderPreviewPng(Sample(new DateOnly(2026, 12, 17)), new InvoiceLayout(), 40);
        Assert.Equal(0x89, png[0]); // PNG signature
    }

    [Theory]
    [InlineData("a\rb", "a\nb")]
    [InlineData("a\r\nb\n", "a\nb\n")]
    public void Newlines_are_normalised(string input, string expected) => Assert.Equal(expected, TextUtil.NormalizeNewlines(input));
}
