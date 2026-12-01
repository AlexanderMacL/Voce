using System.Reflection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Voce.App.Helpers;
using Voce.Core.Data;
using Voce.Core.Services;
using Windows.Storage.Pickers;

namespace Voce.App.Pages;

public sealed partial class SettingsPage : Page
{
    private static readonly (string Label, string Pattern)[] Presets =
    [
        ("Date and daily counter — 2026-11-17-001", "{YYYY}-{MM}-{DD}-{N:3}"),
        ("Year and counter — 2026-001", "{YYYY}-{N:3}"),
        ("Plain counter — 0001", "{N:4}"),
        ("Hexadecimal counter, no date — 00FF", "{X:4}"),
        ("Prefix, year/month and counter — INV-2611-01", "INV-{YY}{MM}-{N:2}"),
    ];

    private bool _loading;

    public SettingsPage()
    {
        InitializeComponent();
        foreach (var p in Presets) PresetCombo.Items.Add(p.Label);
    }

    protected override void OnNavigatedTo(NavigationEventArgs e) => Load();

    private void Load()
    {
        _loading = true;
        var format = AppServices.Settings.NumberFormat;
        NumberPatternBox.Text = format.Pattern;
        NumberHashCheck.IsChecked = format.Hash;
        PdfFolderBox.Text = AppServices.Settings.PdfFolder;
        PatternBox.Text = AppServices.Settings.FileNamePattern;
        DbPathText.Text = AppServices.Database.FilePath;
        var v = Assembly.GetExecutingAssembly().GetName().Version;
        VersionText.Text = $"Voce {v?.ToString(3)} · database version {Migrations.LatestVersion}";
        _loading = false;
        UpdateNumberPreview();
    }

    private InvoiceNumberFormat EditedFormat => new(NumberPatternBox.Text.Trim(), NumberHashCheck.IsChecked == true);

    private void UpdateNumberPreview()
    {
        var error = InvoiceNumberFormat.Validate(NumberPatternBox.Text.Trim());
        NumberErrorText.Text = error ?? "";
        NumberPreviewText.Text = error is null
            ? "Next invoice dated today: " + AppServices.Invoices.Invoices.PreviewNextNumber(Ui.Today, EditedFormat)
            : "";
    }

    private void Preset_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (PresetCombo.SelectedIndex >= 0) NumberPatternBox.Text = Presets[PresetCombo.SelectedIndex].Pattern;
    }

    private void NumberPattern_Changed(object sender, TextChangedEventArgs e)
    {
        if (!_loading) UpdateNumberPreview();
    }

    private void NumberHash_Toggled(object sender, RoutedEventArgs e)
    {
        if (!_loading) UpdateNumberPreview();
    }

    private async void Browse_Click(object sender, RoutedEventArgs e)
    {
        var picker = new FolderPicker { SuggestedStartLocation = PickerLocationId.DocumentsLibrary };
        picker.FileTypeFilter.Add("*");
        Ui.AttachToWindow(picker);
        var folder = await picker.PickSingleFolderAsync();
        if (folder is not null) PdfFolderBox.Text = folder.Path;
    }

    private void OpenPdfFolder_Click(object sender, RoutedEventArgs e) => Ui.OpenFolder(AppServices.Settings.PdfFolder);

    private void OpenDataFolder_Click(object sender, RoutedEventArgs e) =>
        Ui.OpenFolder(Path.GetDirectoryName(AppServices.Database.FilePath)!);

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        if (InvoiceNumberFormat.Validate(NumberPatternBox.Text.Trim()) is { } error)
        {
            await Ui.Message(XamlRoot, "Check the number pattern", error);
            return;
        }
        try
        {
            AppServices.Settings.NumberFormat = EditedFormat;
            var folder = PdfFolderBox.Text.Trim();
            AppServices.Settings.PdfFolder = string.IsNullOrEmpty(folder) ? SettingsRepository.DefaultPdfFolder : folder;
            AppServices.Settings.FileNamePattern = string.IsNullOrWhiteSpace(PatternBox.Text)
                ? SettingsRepository.DefaultFileNamePattern
                : PatternBox.Text.Trim();
            Load();
            await Ui.Message(XamlRoot, "Saved", "Settings saved. They apply to invoices created from now on; existing numbers don't change.");
        }
        catch (Exception ex) { await Ui.Error(XamlRoot, ex); }
    }

    private async void Backup_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var picker = new FileSavePicker
            {
                SuggestedFileName = $"voce-backup-{DateTime.Now:yyyy-MM-dd}",
                SuggestedStartLocation = PickerLocationId.DocumentsLibrary,
            };
            picker.FileTypeChoices.Add("SQLite database", new List<string> { ".db" });
            Ui.AttachToWindow(picker);
            var file = await picker.PickSaveFileAsync();
            if (file is null) return;
            // The picker creates an empty file; the SQLite backup API overwrites it.
            AppServices.Database.BackupTo(file.Path);
            await Ui.Message(XamlRoot, "Backed up", $"Database copied to\n{file.Path}");
        }
        catch (Exception ex) { await Ui.Error(XamlRoot, ex); }
    }
}
