# Voce

Invoice generator for a freelance singer — a portable Windows 11 app (WinUI 3).

- Employers with their events and default fees
- Several sets of your own address/bank details, one default
- Multi-line PDF invoices, each line with its own optional date
- Configurable invoice numbers (date parts, decimal or hex counters, optional 6-character hash)
- Configurable PDF layout: every printed text, colour, font size and spacing, with a live preview
- Amend (overwrite or save as new number), regenerate, mark paid, delete
- Dashboard for the UK tax year (6 April – 5 April) and CSV export

See [plan.md](plan.md) for the design and database schema.

## Get the app

Every push builds the app on GitHub Actions. Open the latest run of the **build** workflow and download either:

- **Voce-setup** — `VoceSetup-x.y.z.exe`, a per-user installer (no admin rights needed). It installs to
  `%LOCALAPPDATA%\Programs\Voce`. Running a newer installer upgrades in place and keeps your data; Voce updates
  the database format on first start, after saving a backup in `Data\backups`. A first install can copy across the
  `voce.db` from a portable copy. Uninstalling leaves `Data` and `Invoices` behind.
- **Voce-win-x64-portable** — unzip anywhere you can write to and run `Voce.exe`.

Either way, the database is `Data\voce.db` beside `Voce.exe` and PDFs go to `Invoices\` by default.

## Build locally (Windows)

Requires the .NET 8 SDK and Visual Studio (or Build Tools) with the *Windows application development* workload.
Use MSBuild for the app — the WinUI XAML compiler fails silently under `dotnet build`/`dotnet publish`.
Run from a *Developer PowerShell* (use the Build output, not `/t:Publish`, which leaves out `resources.pri`):

```
dotnet test tests/Voce.Core.Tests
msbuild src/Voce.App/Voce.App.csproj /restore /t:Build /p:Configuration=Release /p:Platform=x64 /p:RuntimeIdentifier=win-x64 /p:OutDir=publish\Voce\
iscc /DAppVersion=1.1.0 /DSourceDir=..\publish\Voce installer\Voce.iss   # optional: build the installer (Inno Setup 6)
```

Or open `Voce.sln` in Visual Studio, set the platform to x64 and run `Voce.App`.

`Voce.Core` (database, numbering, PDF, CSV) is plain .NET 8 and builds and tests on any OS.
