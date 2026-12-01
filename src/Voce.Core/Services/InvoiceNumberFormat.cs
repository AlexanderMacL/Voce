using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Voce.Core.Services;

/// <summary>
/// Invoice number pattern. Tokens (case-insensitive):
///   {YYYY} {YY} {MM} {DD}  parts of the invoice date
///   {N} or {N:3}           decimal counter, optionally zero-padded to a width
///   {X} or {X:4}           upper-case hexadecimal counter, optionally zero-padded
/// Exactly one counter token is required. The counter restarts whenever the rest of the rendered pattern
/// changes, so {YYYY}-{MM}-{DD}-{N:3} counts per day, {YYYY}/{N:3} per year and {X:4} never resets.
/// With <see cref="Hash"/> the final number is the first six hex characters of a SHA-256 of the rendered pattern.
/// </summary>
public sealed record InvoiceNumberFormat(string Pattern, bool Hash = false)
{
    public const string DefaultPattern = "{YYYY}-{MM}-{DD}-{N:3}";
    public static readonly InvoiceNumberFormat Default = new(DefaultPattern);
    public const int HashLength = 6;

    private static readonly Regex TokenRegex = new(@"\{(YYYY|YY|MM|DD|N|X)(?::(\d{1,2}))?\}", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>Null if the pattern is usable, otherwise a message explaining why not.</summary>
    public static string? Validate(string pattern)
    {
        if (string.IsNullOrWhiteSpace(pattern)) return "Enter a pattern.";
        var counters = TokenRegex.Matches(pattern).Count(m => IsCounter(m));
        if (counters != 1) return "The pattern needs exactly one counter: {N}, {N:3}, {X} or {X:4}.";
        var leftover = TokenRegex.Replace(pattern, "");
        if (leftover.Contains('{') || leftover.Contains('}'))
            return "Unknown placeholder. Use {YYYY}, {YY}, {MM}, {DD}, {N}, {N:3}, {X} or {X:4}.";
        if (leftover.Contains('#') || leftover.Any(char.IsControl))
            return "The pattern can't contain # or control characters.";
        return null;
    }

    public bool IsValid => Validate(Pattern) is null;

    /// <summary>The counter's scope: the pattern rendered with the counter replaced by '#'.</summary>
    public string Scope(DateOnly date) => Render(date, counter: null);

    /// <summary>The number for a given date and counter value.</summary>
    public string Number(DateOnly date, long counter)
    {
        var plain = Render(date, counter);
        return Hash ? HashOf(plain) : plain;
    }

    public static string HashOf(string s) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s)))[..HashLength];

    /// <summary>Reads the counter back out of an existing (unhashed) number in the same scope, if it matches.</summary>
    public long? ParseCounter(string number, DateOnly date)
    {
        if (Hash) return null;
        var sb = new StringBuilder("^");
        var pos = 0;
        var hex = false;
        foreach (Match m in TokenRegex.Matches(Pattern))
        {
            sb.Append(Regex.Escape(Pattern[pos..m.Index]));
            if (IsCounter(m))
            {
                hex = m.Groups[1].Value.Equals("X", StringComparison.OrdinalIgnoreCase);
                sb.Append(hex ? "([0-9A-Fa-f]+)" : "([0-9]+)");
            }
            else sb.Append(Regex.Escape(RenderDate(m, date)));
            pos = m.Index + m.Length;
        }
        sb.Append(Regex.Escape(Pattern[pos..])).Append('$');
        var match = Regex.Match(number, sb.ToString());
        if (!match.Success) return null;
        var digits = match.Groups[1].Value;
        return long.TryParse(digits, hex ? NumberStyles.HexNumber : NumberStyles.None, CultureInfo.InvariantCulture, out var v) ? v : null;
    }

    private string Render(DateOnly date, long? counter) => TokenRegex.Replace(Pattern, m =>
    {
        if (!IsCounter(m)) return RenderDate(m, date);
        if (counter is null) return "#";
        var width = m.Groups[2].Success ? int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture) : 1;
        var hex = m.Groups[1].Value.Equals("X", StringComparison.OrdinalIgnoreCase);
        return counter.Value.ToString((hex ? "X" : "D") + width, CultureInfo.InvariantCulture);
    });

    private static bool IsCounter(Match m) => m.Groups[1].Value.ToUpperInvariant() is "N" or "X";

    private static string RenderDate(Match m, DateOnly d) => m.Groups[1].Value.ToUpperInvariant() switch
    {
        "YYYY" => d.Year.ToString("0000", CultureInfo.InvariantCulture),
        "YY" => (d.Year % 100).ToString("00", CultureInfo.InvariantCulture),
        "MM" => d.Month.ToString("00", CultureInfo.InvariantCulture),
        "DD" => d.Day.ToString("00", CultureInfo.InvariantCulture),
        _ => m.Value,
    };
}
