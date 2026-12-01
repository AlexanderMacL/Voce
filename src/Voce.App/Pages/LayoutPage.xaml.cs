using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Navigation;
using Voce.App.Helpers;
using Voce.Core.Models;
using Voce.Core.Services;
using Windows.Storage.Streams;

namespace Voce.App.Pages;

/// <summary>
/// Edits <see cref="InvoiceLayout"/>: every printed text, colour, size and spacing, with a live preview of the PDF.
/// The form is generated from the layout's properties so new options appear automatically.
/// </summary>
public sealed partial class LayoutPage : Page
{
    private InvoiceLayout _layout = new();
    private Invoice _sample = new();
    private DispatcherQueueTimer? _previewTimer;
    private int _renderGeneration;

    public LayoutPage()
    {
        InitializeComponent();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        _sample = SampleInvoice();
        _previewTimer = DispatcherQueue.CreateTimer();
        _previewTimer.Interval = TimeSpan.FromMilliseconds(350);
        _previewTimer.IsRepeating = false;
        _previewTimer.Tick += (_, _) => _ = RenderPreviewAsync();
        LoadLayout(AppServices.Settings.Layout);
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e) => _previewTimer?.Stop();

    private void LoadLayout(InvoiceLayout layout)
    {
        _layout = layout.Clone();
        BuildForm();
        SchedulePreview();
    }

    /// <summary>The most recent invoice with lines, or a made-up one from the default details.</summary>
    private static Invoice SampleInvoice()
    {
        var latest = AppServices.Invoices.Invoices.GetAll().FirstOrDefault(i => i.Lines.Count > 0);
        if (latest is not null) return latest;
        var profile = AppServices.Profiles.GetDefault();
        var today = Ui.Today;
        var inv = new Invoice
        {
            Number = AppServices.Invoices.Invoices.PreviewNextNumber(today),
            IssueDate = today,
            DueDate = today.AddDays(30),
            BillToName = "Church A",
            BillToAddress = "Church Lane\nExampletown\nEX1 1AA",
            Lines =
            {
                new InvoiceLine { Date = today.AddDays(-14), Description = $"{profile?.SingerName ?? "Your name"}\t{profile?.VoicePart ?? "Soprano"}", Fee = 86m },
                new InvoiceLine { Date = today.AddDays(-7), Description = "Evensong", Fee = 86m },
                new InvoiceLine { Description = "Travel expenses", Fee = 12.50m },
            },
        };
        if (profile is not null) inv.SnapshotProfile(profile);
        return inv;
    }

    // ---------- form ----------

    private static PropertyInfo Prop(string name) => typeof(InvoiceLayout).GetProperty(name)!;

    private void BuildForm()
    {
        FormPanel.Children.Clear();

        Section("Text", "Placeholders: {NUMBER} {DATE} {DUE_DATE} {NAME} {EMPLOYER} {TOTAL}. The footer can also use {PAGE} and {PAGES}. Leave a field empty to hide it where that makes sense.");
        foreach (var (name, label) in InvoiceLayout.TextFields)
            AddText(name, label);

        Section("Colours", "Click a swatch to pick a colour, or type a hex value such as #2F3E5C.");
        foreach (var (name, label) in InvoiceLayout.ColourFields)
            AddColour(name, label);

        Section("Fonts and spacing", "The font must be installed on this PC (e.g. Calibri, Georgia, Arial, Segoe UI). Lato is built in.");
        AddText(nameof(InvoiceLayout.FontFamily), "Font");
        AddNumber(nameof(InvoiceLayout.BaseFontSize), "Body text size (pt)", 6, 20, 0.5);
        AddNumber(nameof(InvoiceLayout.NameFontSize), "Your name size (pt)", 8, 48, 1);
        AddNumber(nameof(InvoiceLayout.TitleFontSize), "Title size (pt)", 8, 60, 1);
        AddNumber(nameof(InvoiceLayout.PageMarginMm), "Page margin (mm)", 5, 50, 1);
        AddNumber(nameof(InvoiceLayout.SectionSpacing), "Space between sections (pt)", 0, 60, 1);
        AddNumber(nameof(InvoiceLayout.RowPadding), "Table cell padding (pt)", 0, 20, 1);

        Section("Dates and options", "Date formats use .NET codes: d = day, dd = 01, MMM = Nov, MMMM = November, yyyy = 2026.");
        AddText(nameof(InvoiceLayout.DateFormat), "Date format (header and payment text)");
        AddText(nameof(InvoiceLayout.LineDateFormat), "Date format (line dates)");
        AddToggle(nameof(InvoiceLayout.ShowVoicePart), "Show voice part under your name");
        AddToggle(nameof(InvoiceLayout.ShowPaymentBox), "Show payment details box");
        AddToggle(nameof(InvoiceLayout.ShowReference), "Show reference line in payment box");
    }

    private void Section(string title, string help)
    {
        FormPanel.Children.Add(new TextBlock { Text = title, Style = (Style)Application.Current.Resources["SubtitleTextBlockStyle"], Margin = new Thickness(0, 12, 0, 0) });
        FormPanel.Children.Add(new TextBlock { Text = help, TextWrapping = TextWrapping.Wrap, Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"] });
    }

    private void AddText(string name, string label)
    {
        var p = Prop(name);
        var box = new TextBox { Header = label, Text = (string?)p.GetValue(_layout) ?? "", TextWrapping = TextWrapping.Wrap };
        box.TextChanged += (_, _) => { p.SetValue(_layout, box.Text); SchedulePreview(); };
        FormPanel.Children.Add(box);
    }

    private void AddNumber(string name, string label, double min, double max, double step)
    {
        var p = Prop(name);
        var box = new NumberBox
        {
            Header = label, Minimum = min, Maximum = max, SmallChange = step,
            Value = (double)p.GetValue(_layout)!, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Inline,
            HorizontalAlignment = HorizontalAlignment.Left, Width = 260,
        };
        box.ValueChanged += (_, args) =>
        {
            if (double.IsNaN(args.NewValue)) return;
            p.SetValue(_layout, args.NewValue);
            SchedulePreview();
        };
        FormPanel.Children.Add(box);
    }

    private void AddToggle(string name, string label)
    {
        var p = Prop(name);
        var check = new CheckBox { Content = label, IsChecked = (bool)p.GetValue(_layout)! };
        check.Checked += (_, _) => { p.SetValue(_layout, true); SchedulePreview(); };
        check.Unchecked += (_, _) => { p.SetValue(_layout, false); SchedulePreview(); };
        FormPanel.Children.Add(check);
    }

    private void AddColour(string name, string label)
    {
        var p = Prop(name);
        var hex = (string?)p.GetValue(_layout) ?? "#000000";

        var swatch = new Border { Width = 24, Height = 24, CornerRadius = new CornerRadius(4), BorderThickness = new Thickness(1),
            BorderBrush = new SolidColorBrush(Colors.Gray), Background = new SolidColorBrush(ParseColour(hex) ?? Colors.Transparent) };
        var picker = new ColorPicker { IsAlphaEnabled = false, IsMoreButtonVisible = false, Color = ParseColour(hex) ?? Colors.Black };
        var button = new Button { Content = swatch, Padding = new Thickness(4), VerticalAlignment = VerticalAlignment.Bottom,
            Flyout = new Flyout { Content = picker } };
        var box = new TextBox { Header = label, Text = hex };

        var syncing = false;
        box.TextChanged += (_, _) =>
        {
            if (ParseColour(box.Text.Trim()) is not { } c) return;
            p.SetValue(_layout, box.Text.Trim());
            swatch.Background = new SolidColorBrush(c);
            if (!syncing) { syncing = true; picker.Color = c; syncing = false; }
            SchedulePreview();
        };
        picker.ColorChanged += (_, args) =>
        {
            if (syncing) return;
            syncing = true;
            box.Text = $"#{args.NewColor.R:X2}{args.NewColor.G:X2}{args.NewColor.B:X2}";
            syncing = false;
        };

        var row = new Grid { ColumnSpacing = 8 };
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.Children.Add(box);
        Grid.SetColumn(button, 1);
        row.Children.Add(button);
        FormPanel.Children.Add(row);
    }

    private static Windows.UI.Color? ParseColour(string s)
    {
        if (!InvoiceLayout.IsValidColour(s)) return null;
        var v = uint.Parse(s.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return s.Length == 7
            ? ColorHelper.FromArgb(255, (byte)(v >> 16), (byte)(v >> 8), (byte)v)
            : ColorHelper.FromArgb((byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v);
    }

    // ---------- preview ----------

    private void SchedulePreview()
    {
        StatusText.Text = "";
        _previewTimer?.Stop();
        _previewTimer?.Start();
    }

    private async Task RenderPreviewAsync()
    {
        var generation = ++_renderGeneration;
        var layout = _layout.Clone();
        var sample = _sample;
        PreviewBusy.IsActive = true;
        try
        {
            var png = await Task.Run(() => InvoicePdfGenerator.RenderPreviewPng(sample, layout, 110));
            if (generation != _renderGeneration) return; // a newer render is on its way
            using var stream = new InMemoryRandomAccessStream();
            await stream.WriteAsync(png.AsBuffer());
            stream.Seek(0);
            var bitmap = new BitmapImage();
            await bitmap.SetSourceAsync(stream);
            PreviewImage.Source = bitmap;
        }
        catch (Exception ex)
        {
            StatusText.Text = "Preview failed: " + ex.Message;
        }
        finally
        {
            if (generation == _renderGeneration) PreviewBusy.IsActive = false;
        }
    }

    // ---------- buttons ----------

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            AppServices.Settings.Layout = _layout.Clone();
            StatusText.Text = "Saved. New and regenerated PDFs will use this layout.";
        }
        catch (Exception ex) { await Ui.Error(XamlRoot, ex); }
    }

    private void Revert_Click(object sender, RoutedEventArgs e)
    {
        LoadLayout(AppServices.Settings.Layout);
        StatusText.Text = "Reverted to the saved layout.";
    }

    private async void Reset_Click(object sender, RoutedEventArgs e)
    {
        if (await Ui.Ask(XamlRoot, "Reset layout", new TextBlock { Text = "Replace every layout setting with the defaults? Nothing is saved until you click Save layout." },
                "Reset") != ContentDialogResult.Primary)
            return;
        LoadLayout(new InvoiceLayout());
    }
}
