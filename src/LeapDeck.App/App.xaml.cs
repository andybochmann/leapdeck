using System.Windows;

namespace LeapDeck.App;

public partial class App : Application
{
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var args = e.Args;
        if (args.Contains("--probe"))
        {
            ConsoleModes.AttachConsole();
            await ConsoleModes.ProbeAsync(OptionValue(args, "--sdk-path"));
        }
        else if (args.Contains("--check-platform"))
        {
            ConsoleModes.AttachConsole();
            await ConsoleModes.CheckPlatformAsync(int.TryParse(OptionValue(args, "--activate"), out var n) ? n : null);
        }
        Shutdown();
    }

    private static string? OptionValue(string[] args, string name)
    {
        var index = Array.IndexOf(args, name);
        return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
    }
}
