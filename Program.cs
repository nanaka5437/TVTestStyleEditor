using TVTestStyleEditor.Models;
using TVTestStyleEditor.UI;

namespace TVTestStyleEditor;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        var config = AppConfig.Load();
#pragma warning disable WFO5001
        Application.SetColorMode(config.ThemeMode switch
        {
            "Dark" => SystemColorMode.Dark,
            "Light" => SystemColorMode.Classic,
            _ => SystemColorMode.System
        });
#pragma warning restore WFO5001

        string? initialFile = args.Length > 0 ? ResolveStyleIniPath(args[0]) : null;
        try
        {
            Application.Run(new MainForm(config, initialFile));
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"起動中にエラーが発生しました:\n\n{ex}",
                "TVTest Style Editor エラー",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }

    internal static string? ResolveStyleIniPath(string inputPath)
    {
        if (File.Exists(inputPath))
            return Path.GetFullPath(inputPath);

        if (Directory.Exists(inputPath))
        {
            var candidate = Path.Combine(inputPath, "TVTest.style.ini");
            if (File.Exists(candidate))
                return Path.GetFullPath(candidate);
        }

        return null;
    }
}
