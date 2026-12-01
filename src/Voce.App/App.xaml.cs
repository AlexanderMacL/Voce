using Microsoft.UI.Xaml;
using Voce.Core.Data;

namespace Voce.App;

public partial class App : Application
{
    public static MainWindow MainWindow { get; private set; } = null!;

    public App()
    {
        InitializeComponent();
        UnhandledException += OnUnhandledException;
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        try
        {
            AppServices.Initialize(VoceDatabase.DefaultPath);
        }
        catch (Exception ex)
        {
            // e.g. a database from a newer version, or a failed upgrade: say so instead of crashing.
            Log(ex.ToString());
            var window = new Window { Title = "Voce could not open its data" };
            window.Content = new Microsoft.UI.Xaml.Controls.TextBlock
            {
                Text = $"Voce could not open its database:\n{VoceDatabase.DefaultPath}\n\n{ex.Message}\n\n" +
                       "Your data has not been changed. Any backup taken before an upgrade is in the Data\\backups folder.",
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(24),
                IsTextSelectionEnabled = true,
            };
            window.Activate();
            return;
        }
        MainWindow = new MainWindow();
        MainWindow.Activate();
    }

    private static void OnUnhandledException(object sender, Microsoft.UI.Xaml.UnhandledExceptionEventArgs e)
    {
        Log($"{e.Message}\n{e.Exception}");
    }

    private static void Log(string text)
    {
        try
        {
            var log = Path.Combine(AppContext.BaseDirectory, "Data", "error.log");
            Directory.CreateDirectory(Path.GetDirectoryName(log)!);
            File.AppendAllText(log, $"[{DateTime.Now:s}] {text}\n\n");
        }
        catch { /* never throw from the crash handler */ }
    }
}
