using System.Text.RegularExpressions;

namespace Voce.Core.Models;

/// <summary>
/// Everything about the PDF's look that the user can change. Text values may contain placeholders:
/// {NUMBER} {DATE} {DUE_DATE} {NAME} {EMPLOYER} {TOTAL}; the footer also takes {PAGE} and {PAGES}.
/// Stored as JSON in the settings table, so new properties simply take their defaults.
/// </summary>
public sealed class InvoiceLayout
{
    // ----- Text -----
    public string Title { get; set; } = "INVOICE";
    public string NumberLabel { get; set; } = "Invoice no.";
    public string DateLabel { get; set; } = "Date";
    public string DueLabel { get; set; } = "Due";
    public string UtrLabel { get; set; } = "UTR";
    public string BillToLabel { get; set; } = "Bill to";
    public string DateColumnLabel { get; set; } = "Date";
    public string DescriptionColumnLabel { get; set; } = "Description";
    public string AmountColumnLabel { get; set; } = "Amount";
    public string TotalLabel { get; set; } = "Total";
    public string PaymentHeading { get; set; } = "Payment details";
    public string PaymentInstructionsWithDueDate { get; set; } = "Please pay by bank transfer by {DUE_DATE}, quoting invoice number {NUMBER}.";
    public string PaymentInstructionsNoDueDate { get; set; } = "Please pay by bank transfer, quoting invoice number {NUMBER}.";
    public string AccountNameLabel { get; set; } = "Account name";
    public string BankLabel { get; set; } = "Bank";
    public string SortCodeLabel { get; set; } = "Sort code";
    public string AccountNumberLabel { get; set; } = "Account number";
    public string ReferenceLabel { get; set; } = "Reference";
    public string ClosingText { get; set; } = "Thank you.";
    public string FooterText { get; set; } = "Invoice {NUMBER} · page {PAGE} of {PAGES}";

    // ----- Colours (#RRGGBB) -----
    public string AccentColour { get; set; } = "#2F3E5C";
    public string TextColour { get; set; } = "#212121";
    public string MutedColour { get; set; } = "#757575";
    public string TableHeaderTextColour { get; set; } = "#FFFFFF";
    public string RuleColour { get; set; } = "#E0E0E0";
    public string PaymentBoxColour { get; set; } = "#F5F5F5";

    // ----- Fonts and spacing -----
    public string FontFamily { get; set; } = "Lato";
    public double BaseFontSize { get; set; } = 10;
    public double NameFontSize { get; set; } = 20;
    public double TitleFontSize { get; set; } = 26;
    public double PageMarginMm { get; set; } = 20;
    public double SectionSpacing { get; set; } = 18;
    public double RowPadding { get; set; } = 6;

    // ----- Formats and options -----
    public string DateFormat { get; set; } = "d MMMM yyyy";
    public string LineDateFormat { get; set; } = "dd/MM/yyyy";
    public bool ShowVoicePart { get; set; } = true;
    public bool ShowPaymentBox { get; set; } = true;
    public bool ShowReference { get; set; } = true;

    public InvoiceLayout Clone() => (InvoiceLayout)MemberwiseClone();

    private static readonly Regex HexColour = new("^#([0-9A-Fa-f]{6}|[0-9A-Fa-f]{8})$");

    public static bool IsValidColour(string? s) => s is not null && HexColour.IsMatch(s);

    /// <summary>Returns <paramref name="value"/> if it is a valid #RRGGBB colour, otherwise <paramref name="fallback"/>.</summary>
    public static string Colour(string? value, string fallback) => IsValidColour(value) ? value! : fallback;

    /// <summary>The property names for the text section, in display order, with a friendly label.</summary>
    public static readonly (string Property, string Label)[] TextFields =
    [
        (nameof(Title), "Title"),
        (nameof(NumberLabel), "Invoice number label"),
        (nameof(DateLabel), "Invoice date label"),
        (nameof(DueLabel), "Due date label"),
        (nameof(UtrLabel), "UTR label"),
        (nameof(BillToLabel), "Bill-to heading"),
        (nameof(DateColumnLabel), "Line date column"),
        (nameof(DescriptionColumnLabel), "Description column"),
        (nameof(AmountColumnLabel), "Amount column"),
        (nameof(TotalLabel), "Total label"),
        (nameof(PaymentHeading), "Payment heading"),
        (nameof(PaymentInstructionsWithDueDate), "Payment instructions (with due date)"),
        (nameof(PaymentInstructionsNoDueDate), "Payment instructions (no due date)"),
        (nameof(AccountNameLabel), "Account name label"),
        (nameof(BankLabel), "Bank label"),
        (nameof(SortCodeLabel), "Sort code label"),
        (nameof(AccountNumberLabel), "Account number label"),
        (nameof(ReferenceLabel), "Reference label"),
        (nameof(ClosingText), "Closing text"),
        (nameof(FooterText), "Footer"),
    ];

    public static readonly (string Property, string Label)[] ColourFields =
    [
        (nameof(AccentColour), "Accent (name, title, headings, table header)"),
        (nameof(TextColour), "Body text"),
        (nameof(MutedColour), "Secondary text"),
        (nameof(TableHeaderTextColour), "Table header text"),
        (nameof(RuleColour), "Table row lines"),
        (nameof(PaymentBoxColour), "Payment box background"),
    ];
}
