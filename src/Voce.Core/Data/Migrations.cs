using Microsoft.Data.Sqlite;

namespace Voce.Core.Data;

/// <summary>
/// Upgrades older databases to <see cref="LatestVersion"/>. The version is kept in PRAGMA user_version;
/// databases created before versioning existed (version 1) report 0 but already have tables.
/// </summary>
public static class Migrations
{
    public const int LatestVersion = 2;

    /// <summary>Version of an existing database, or 0 if it has no Voce tables yet.</summary>
    public static int DetectVersion(SqliteConnection c)
    {
        var v = (int)c.Scalar<long>("PRAGMA user_version");
        if (v > 0) return v;
        var hasTables = c.Scalar<long>("SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'invoices'") > 0;
        return hasTables ? 1 : 0;
    }

    /// <summary>Applies every migration from <paramref name="from"/> up to the latest version.</summary>
    public static void Apply(SqliteConnection c, int from)
    {
        if (from > LatestVersion)
            throw new InvalidOperationException(
                $"This database was written by a newer version of Voce (database version {from}). Please update Voce.");

        // Table rebuilds need foreign key enforcement off; it can only be changed outside a transaction.
        c.Execute("PRAGMA foreign_keys = OFF");
        try
        {
            for (var v = from; v < LatestVersion; v++)
            {
                using var tx = c.BeginTransaction();
                Steps[v](c);
                c.Execute($"PRAGMA user_version = {v + 1}");
                var problems = c.Query("PRAGMA foreign_key_check", r => r.GetString(0));
                if (problems.Count > 0)
                    throw new InvalidOperationException($"Migration to version {v + 1} left broken links in: {string.Join(", ", problems.Distinct())}");
                tx.Commit();
            }
        }
        finally
        {
            c.Execute("PRAGMA foreign_keys = ON");
        }
    }

    private static readonly Dictionary<int, Action<SqliteConnection>> Steps = new()
    {
        [1] = V1ToV2,
    };

    /// <summary>
    /// v2: per-line dates (the old invoice event date moves to the first line), optional due date and
    /// payment terms, number sequences keyed by pattern scope.
    /// </summary>
    private static void V1ToV2(SqliteConnection c)
    {
        // Tables a hand-built v1 database might lack.
        c.Execute("CREATE TABLE IF NOT EXISTS number_sequences (date TEXT PRIMARY KEY, last_value INTEGER NOT NULL)");
        c.Execute("CREATE TABLE IF NOT EXISTS settings (key TEXT PRIMARY KEY, value TEXT NOT NULL)");

        c.Execute("ALTER TABLE invoice_lines ADD COLUMN line_date TEXT NULL");
        c.Execute("""
            UPDATE invoice_lines SET line_date = (SELECT event_date FROM invoices i WHERE i.id = invoice_lines.invoice_id)
            WHERE position = (SELECT MIN(position) FROM invoice_lines l2 WHERE l2.invoice_id = invoice_lines.invoice_id)
            """);

        c.Execute("""
            CREATE TABLE invoices_new (
                id                  INTEGER PRIMARY KEY AUTOINCREMENT,
                number              TEXT    NOT NULL UNIQUE,
                issue_date          TEXT    NOT NULL,
                due_date            TEXT    NULL,
                employer_id         INTEGER NULL REFERENCES employers(id) ON DELETE SET NULL,
                profile_id          INTEGER NULL REFERENCES profiles(id) ON DELETE SET NULL,
                bill_to_name        TEXT    NOT NULL DEFAULT '',
                bill_to_address     TEXT    NOT NULL DEFAULT '',
                from_singer_name    TEXT    NOT NULL DEFAULT '',
                from_voice_part     TEXT    NOT NULL DEFAULT '',
                from_address        TEXT    NOT NULL DEFAULT '',
                from_email          TEXT    NOT NULL DEFAULT '',
                from_phone          TEXT    NOT NULL DEFAULT '',
                from_utr            TEXT    NOT NULL DEFAULT '',
                from_bank_name      TEXT    NOT NULL DEFAULT '',
                from_account_name   TEXT    NOT NULL DEFAULT '',
                from_sort_code      TEXT    NOT NULL DEFAULT '',
                from_account_number TEXT    NOT NULL DEFAULT '',
                notes               TEXT    NOT NULL DEFAULT '',
                paid_date           TEXT    NULL,
                pdf_path            TEXT    NULL,
                created_at          TEXT    NOT NULL,
                updated_at          TEXT    NOT NULL
            )
            """);
        const string invoiceCols = "id, number, issue_date, due_date, employer_id, profile_id, bill_to_name, bill_to_address, " +
            "from_singer_name, from_voice_part, from_address, from_email, from_phone, from_utr, from_bank_name, " +
            "from_account_name, from_sort_code, from_account_number, notes, paid_date, pdf_path, created_at, updated_at";
        c.Execute($"INSERT INTO invoices_new ({invoiceCols}) SELECT {invoiceCols} FROM invoices");
        c.Execute("DROP TABLE invoices");
        c.Execute("ALTER TABLE invoices_new RENAME TO invoices");
        c.Execute("CREATE INDEX IF NOT EXISTS ix_invoices_issue_date ON invoices(issue_date)");

        c.Execute("""
            CREATE TABLE profiles_new (
                id                  INTEGER PRIMARY KEY AUTOINCREMENT,
                label               TEXT    NOT NULL,
                singer_name         TEXT    NOT NULL DEFAULT '',
                voice_part          TEXT    NOT NULL DEFAULT '',
                address             TEXT    NOT NULL DEFAULT '',
                email               TEXT    NOT NULL DEFAULT '',
                phone               TEXT    NOT NULL DEFAULT '',
                utr                 TEXT    NOT NULL DEFAULT '',
                bank_name           TEXT    NOT NULL DEFAULT '',
                account_name        TEXT    NOT NULL DEFAULT '',
                sort_code           TEXT    NOT NULL DEFAULT '',
                account_number      TEXT    NOT NULL DEFAULT '',
                payment_terms_days  INTEGER NULL     DEFAULT 30,
                first_line_template TEXT    NOT NULL DEFAULT '{NAME}	{VOICE}	{FEE}',
                is_default          INTEGER NOT NULL DEFAULT 0
            )
            """);
        const string profileCols = "id, label, singer_name, voice_part, address, email, phone, utr, bank_name, account_name, " +
            "sort_code, account_number, payment_terms_days, first_line_template, is_default";
        c.Execute($"INSERT INTO profiles_new ({profileCols}) SELECT {profileCols} FROM profiles");
        c.Execute("DROP TABLE profiles");
        c.Execute("ALTER TABLE profiles_new RENAME TO profiles");

        // v1 sequences were keyed by issue date with the fixed yyyy-MM-dd-NNN format: '2026-11-17' -> '2026-11-17-#'.
        c.Execute("ALTER TABLE number_sequences RENAME COLUMN date TO scope");
        c.Execute("UPDATE number_sequences SET scope = scope || '-#'");
    }
}
