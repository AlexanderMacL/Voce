using System.Text.Json;
using Microsoft.Data.Sqlite;
using Voce.Core.Models;
using Voce.Core.Services;

namespace Voce.Core.Data;

public sealed class SettingsRepository(VoceDatabase db)
{
    public const string PdfFolderKey = "pdf_folder";
    public const string FileNamePatternKey = "file_name_pattern";
    public const string DefaultFileNamePattern = "Invoice-{EMPLOYER}-{NAME}";
    public const string NumberPatternKey = "number_pattern";
    public const string NumberHashKey = "number_hash";
    public const string LayoutKey = "invoice_layout";

    public static string DefaultPdfFolder => Path.Combine(AppContext.BaseDirectory, "Invoices");

    public string? Get(string key)
    {
        using var c = db.Open();
        return c.Scalar<string>("SELECT value FROM settings WHERE key = $k", ("$k", key));
    }

    public void Set(string key, string value)
    {
        using var c = db.Open();
        c.Execute("INSERT INTO settings (key, value) VALUES ($k, $v) ON CONFLICT(key) DO UPDATE SET value = excluded.value",
            ("$k", key), ("$v", value));
    }

    /// <summary>The PDF output folder. Relative paths are resolved against the exe folder.</summary>
    public string PdfFolder
    {
        get
        {
            var v = Get(PdfFolderKey);
            if (string.IsNullOrWhiteSpace(v)) return DefaultPdfFolder;
            return Path.IsPathRooted(v) ? v : Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, v));
        }
        set => Set(PdfFolderKey, value);
    }

    public string FileNamePattern
    {
        get { var v = Get(FileNamePatternKey); return string.IsNullOrWhiteSpace(v) ? DefaultFileNamePattern : v; }
        set => Set(FileNamePatternKey, value);
    }

    public InvoiceNumberFormat NumberFormat
    {
        get { using var c = db.Open(); return ReadNumberFormat(c); }
        set
        {
            if (InvoiceNumberFormat.Validate(value.Pattern) is { } error) throw new ArgumentException(error);
            Set(NumberPatternKey, value.Pattern);
            Set(NumberHashKey, value.Hash ? "1" : "0");
        }
    }

    internal static InvoiceNumberFormat ReadNumberFormat(SqliteConnection c)
    {
        var pattern = c.Scalar<string>("SELECT value FROM settings WHERE key = $k", ("$k", NumberPatternKey));
        var hash = c.Scalar<string>("SELECT value FROM settings WHERE key = $k", ("$k", NumberHashKey)) == "1";
        var format = new InvoiceNumberFormat(string.IsNullOrWhiteSpace(pattern) ? InvoiceNumberFormat.DefaultPattern : pattern, hash);
        return format.IsValid ? format : InvoiceNumberFormat.Default with { Hash = hash };
    }

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    /// <summary>PDF layout settings. Missing or unreadable values fall back to the defaults.</summary>
    public InvoiceLayout Layout
    {
        get
        {
            var json = Get(LayoutKey);
            if (string.IsNullOrWhiteSpace(json)) return new InvoiceLayout();
            try { return JsonSerializer.Deserialize<InvoiceLayout>(json, JsonOptions) ?? new InvoiceLayout(); }
            catch (JsonException) { return new InvoiceLayout(); }
        }
        set => Set(LayoutKey, JsonSerializer.Serialize(value, JsonOptions));
    }
}
