namespace Voce.Core.Models;

public static class TextUtil
{
    /// <summary>
    /// WinUI text boxes use a bare '\r' for line breaks, which PDF and CSV output ignore.
    /// Everything is stored and rendered with '\n'.
    /// </summary>
    public static string NormalizeNewlines(string? s) =>
        string.IsNullOrEmpty(s) ? "" : s.Replace("\r\n", "\n").Replace('\r', '\n');

    /// <summary>Lines of a multi-line value, trailing blank lines removed.</summary>
    public static string[] Lines(string? s) => NormalizeNewlines(s).TrimEnd().Split('\n');
}
