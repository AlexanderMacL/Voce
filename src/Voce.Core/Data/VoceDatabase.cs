using System.Reflection;
using Microsoft.Data.Sqlite;

namespace Voce.Core.Data;

/// <summary>Owns the SQLite file and hands out open connections.</summary>
public sealed class VoceDatabase
{
    public string FilePath { get; }
    private readonly string _connectionString;

    public VoceDatabase(string filePath)
    {
        FilePath = Path.GetFullPath(filePath);
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = FilePath,
            ForeignKeys = true,
            Pooling = false, // release the file handle so the db can be copied/backed up while the app runs
        }.ToString();
    }

    /// <summary>Default location: Data\voce.db next to the executable.</summary>
    public static string DefaultPath => Path.Combine(AppContext.BaseDirectory, "Data", "voce.db");

    public SqliteConnection Open()
    {
        var c = new SqliteConnection(_connectionString);
        c.Open();
        return c;
    }

    /// <summary>
    /// Creates the file and tables if needed, or upgrades an older database (after taking a backup in
    /// Data\backups). Returns true when the database was brand new, in which case placeholder data is
    /// added if <paramref name="seed"/> is set.
    /// </summary>
    public bool Initialize(bool seed = true)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        int version;
        using (var c = Open())
        {
            version = Migrations.DetectVersion(c);
            if (version == 0)
                c.Execute(ReadSchema());
        }

        if (version is > 0 and < Migrations.LatestVersion)
        {
            LastBackupPath = BackupBeforeMigration(version);
            using var c = Open();
            Migrations.Apply(c, version);
        }
        else if (version > Migrations.LatestVersion)
        {
            using var c = Open();
            Migrations.Apply(c, version); // throws a clear "newer version" error
        }

        if (version == 0 && seed)
            PlaceholderData.Seed(this);
        return version == 0;
    }

    /// <summary>The backup written before the most recent upgrade, if any (shown to the user).</summary>
    public string? LastBackupPath { get; private set; }

    private string BackupBeforeMigration(int fromVersion)
    {
        var dir = Path.Combine(Path.GetDirectoryName(FilePath)!, "backups");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, $"voce-v{fromVersion}-before-upgrade-{DateTime.Now:yyyyMMdd-HHmmss}.db");
        BackupTo(path);
        return path;
    }

    public static string ReadSchema()
    {
        using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Voce.Core.Schema.sql")
            ?? throw new InvalidOperationException("Schema resource missing");
        using var reader = new StreamReader(s);
        return reader.ReadToEnd();
    }

    /// <summary>Copies the database file to <paramref name="destination"/> (used for backups).</summary>
    public void BackupTo(string destination)
    {
        using var src = Open();
        using var dst = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = destination, Pooling = false }.ToString());
        dst.Open();
        src.BackupDatabase(dst);
    }
}
