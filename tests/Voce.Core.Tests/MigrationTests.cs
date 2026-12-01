using Microsoft.Data.Sqlite;
using Voce.Core.Data;
using Voce.Core.Services;

namespace Voce.Core.Tests;

public class MigrationTests
{
    /// <summary>Builds a database exactly as version 1 of the app would have (schema from git history).</summary>
    private static VoceDatabase CreateV1(string folder)
    {
        var path = Path.Combine(folder, "voce.db");
        using (var c = new SqliteConnection($"Data Source={path};Pooling=False"))
        {
            c.Open();
            using var cmd = c.CreateCommand();
            cmd.CommandText = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "schema-v1.sql")) + """

                INSERT INTO profiles (id, label, singer_name, address, payment_terms_days, is_default)
                    VALUES (1, 'Main', 'Jane', '1 Street' || char(13) || 'Town', 30, 1);
                INSERT INTO employers (id, name, address) VALUES (1, 'Church A', 'Church Lane');
                INSERT INTO events (employer_id, name, default_fee_pence) VALUES (1, 'Evensong', 8600);
                INSERT INTO invoices (id, number, issue_date, due_date, event_date, employer_id, profile_id, bill_to_name,
                        from_singer_name, created_at, updated_at)
                    VALUES (1, '2026-11-17-001', '2026-11-17', '2026-12-17', '2026-11-15', 1, 1, 'Church A', 'Jane',
                        '2026-11-17T10:00:00', '2026-11-17T10:00:00');
                INSERT INTO invoice_lines (invoice_id, position, description, fee_pence) VALUES (1, 0, 'Evensong', 8600);
                INSERT INTO invoice_lines (invoice_id, position, description, fee_pence) VALUES (1, 1, 'Travel', 1000);
                INSERT INTO number_sequences (date, last_value) VALUES ('2026-11-17', 2);
                """;
            cmd.ExecuteNonQuery();
        }
        return new VoceDatabase(path);
    }

    [Fact]
    public void Upgrades_v1_database_keeping_data_and_taking_a_backup()
    {
        using var t = new TestDb();
        var folder = Path.Combine(t.Folder, "old");
        Directory.CreateDirectory(folder);
        var db = CreateV1(folder);

        Assert.False(db.Initialize()); // not new: no placeholder seeding
        Assert.NotNull(db.LastBackupPath);
        Assert.True(File.Exists(db.LastBackupPath));

        using (var c = db.Open())
            Assert.Equal(Migrations.LatestVersion, Migrations.DetectVersion(c));

        var inv = new InvoiceRepository(db).GetAll().Single();
        Assert.Equal(new DateOnly(2026, 11, 15), inv.Lines[0].Date); // old event date moved to first line
        Assert.Null(inv.Lines[1].Date);
        Assert.Equal(96m, inv.Total);
        Assert.Equal(new DateOnly(2026, 12, 17), inv.DueDate);
        Assert.Equal(30, new ProfileRepository(db).GetDefault()!.PaymentTermsDays);

        // Sequence carried over: 002 was used (then deleted) in v1, so the next is 003.
        Assert.Equal("2026-11-17-003", new InvoiceRepository(db).PreviewNextNumber(new DateOnly(2026, 11, 17)));

        // Now-optional fields accept nulls.
        var p = new ProfileRepository(db).GetDefault()!;
        p.PaymentTermsDays = null;
        new ProfileRepository(db).Save(p);
        Assert.Null(new ProfileRepository(db).GetDefault()!.PaymentTermsDays);

        // Upgraded database behaves like a new one end to end.
        var svc = new InvoiceService(db);
        svc.Settings.PdfFolder = Path.Combine(t.Folder, "pdf");
        var employer = new EmployerRepository(db).GetAll().Single();
        var draft = InvoiceService.NewDraft(p, employer, employer.Events[0], new DateOnly(2026, 11, 17), null);
        Assert.Null(draft.DueDate);
        svc.CreateAndGenerate(draft);
        Assert.Equal("2026-11-17-003", draft.Number);

        // Running again is a no-op.
        Assert.False(db.Initialize());
    }

    [Fact]
    public void Refuses_database_from_newer_version()
    {
        using var t = new TestDb();
        using (var c = t.Db.Open())
        using (var cmd = c.CreateCommand()) { cmd.CommandText = "PRAGMA user_version = 99"; cmd.ExecuteNonQuery(); }
        var ex = Assert.Throws<InvalidOperationException>(() => t.Db.Initialize());
        Assert.Contains("newer version", ex.Message);
    }

    [Fact]
    public void Upgrades_the_binary_v1_fixture_used_by_the_installer_test()
    {
        using var t = new TestDb();
        var path = Path.Combine(t.Folder, "fixture", "voce.db");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Fixtures", "voce-v1.db"), path);
        var db = new VoceDatabase(path);
        Assert.False(db.Initialize());
        var inv = new InvoiceRepository(db).GetAll().Single();
        Assert.Equal(new DateOnly(2026, 11, 15), inv.Lines.Single().Date);
        Assert.Equal("Jane Upgrade", new ProfileRepository(db).GetDefault()!.SingerName);
    }
}
