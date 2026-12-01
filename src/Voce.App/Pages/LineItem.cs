namespace Voce.App.Pages;

/// <summary>Editable row in the invoice editor. Description uses " | " in place of tabs.</summary>
public sealed class LineItem
{
    /// <summary>Optional date of the engagement on this line.</summary>
    public DateTimeOffset? Date { get; set; }
    public string Description { get; set; } = "";
    /// <summary>NaN means blank.</summary>
    public double Fee { get; set; } = double.NaN;
}
