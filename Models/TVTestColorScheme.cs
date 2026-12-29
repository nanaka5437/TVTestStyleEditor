using System.Text;

namespace TVTestStyleEditor.Models;

/// <summary>
/// Loads [ColorScheme] colors from TVTest.ini in the same folder as TVTest.style.ini.
/// </summary>
public sealed class TVTestColorScheme
{
    public string SourceName { get; private set; } = "デフォルト (ダーク)";

    public Color WindowFrame { get; private set; } = Color.FromArgb(0x66, 0x66, 0x66);
    public Color ScreenBorder { get; private set; } = Color.FromArgb(0x22, 0x22, 0x22);

    public Color TitleBarBack1 { get; private set; } = Color.FromArgb(0x28, 0x28, 0x28);
    public Color TitleBarBack2 { get; private set; } = Color.FromArgb(0x1E, 0x1E, 0x1E);
    public Color TitleBarText { get; private set; } = Color.FromArgb(0xCC, 0xCC, 0xCC);
    public Color TitleBarIcon { get; private set; } = Color.FromArgb(0xBB, 0xBB, 0xBB);
    public Color TitleBarBorder { get; private set; } = Color.FromArgb(0x38, 0x38, 0x38);

    public Color StatusBack1 { get; private set; } = Color.FromArgb(0x24, 0x24, 0x24);
    public Color StatusBack2 { get; private set; } = Color.FromArgb(0x1C, 0x1C, 0x1C);
    public Color StatusText { get; private set; } = Color.FromArgb(0xBB, 0xBB, 0xBB);
    public Color StatusBorder { get; private set; } = Color.FromArgb(0x38, 0x38, 0x38);
    public Color StatusHighlight { get; private set; } = Color.FromArgb(0x1E, 0x75, 0xBB);

    public Color SideBarBack1 { get; private set; } = Color.FromArgb(0x22, 0x22, 0x22);
    public Color SideBarBack2 { get; private set; } = Color.FromArgb(0x1C, 0x1C, 0x1C);
    public Color SideBarIcon { get; private set; } = Color.FromArgb(0xAA, 0xAA, 0xAA);
    public Color SideBarBorder { get; private set; } = Color.FromArgb(0x38, 0x38, 0x38);

    public Color NotificationBarBack1 { get; private set; } = Color.FromArgb(0x14, 0x14, 0x14);
    public Color NotificationBarBack2 { get; private set; } = Color.FromArgb(0x14, 0x14, 0x14);
    public Color NotificationBarText { get; private set; } = Color.FromArgb(0xCC, 0xCC, 0xCC);

    public static TVTestColorScheme CreateDefault() => new();

    public static TVTestColorScheme LoadFromCompanionIni(string? styleIniPath)
    {
        if (string.IsNullOrEmpty(styleIniPath))
            return CreateDefault();

        var dir = Path.GetDirectoryName(styleIniPath);
        if (string.IsNullOrEmpty(dir))
            return CreateDefault();

        var tvTestIni = Path.Combine(dir, "TVTest.ini");
        if (!File.Exists(tvTestIni))
            return CreateDefault();

        try
        {
            var colors = ReadColorSchemeSection(tvTestIni);
            if (colors.Count == 0)
                return CreateDefault();

            var scheme = new TVTestColorScheme
            {
                SourceName = Path.GetFileName(dir) + "\\TVTest.ini"
            };

            if (TryGet(colors, "WindowActiveFrame", out var c) || TryGet(colors, "WindowFrame", out c))
                scheme.WindowFrame = c;
            if (TryGet(colors, "ScreenBorder", out c))
                scheme.ScreenBorder = c;

            if (TryGet(colors, "TitleBarBack", out c))
            {
                scheme.TitleBarBack1 = c;
                scheme.TitleBarBack2 = c;
            }
            if (TryGet(colors, "TitleBarBack2", out c))
                scheme.TitleBarBack2 = c;
            if (TryGet(colors, "TitleBarText", out c))
                scheme.TitleBarText = c;
            if (TryGet(colors, "TitleBarIcon", out c))
                scheme.TitleBarIcon = c;
            if (TryGet(colors, "TitleBarBorder", out c))
                scheme.TitleBarBorder = c;

            if (TryGet(colors, "StatusBack", out c))
            {
                scheme.StatusBack1 = c;
                scheme.StatusBack2 = c;
            }
            if (TryGet(colors, "StatusBack2", out c))
                scheme.StatusBack2 = c;
            if (TryGet(colors, "StatusText", out c))
                scheme.StatusText = c;
            if (TryGet(colors, "StatusBorder", out c))
                scheme.StatusBorder = c;
            if (TryGet(colors, "StatusHighlightBack", out c))
                scheme.StatusHighlight = c;

            if (TryGet(colors, "SideBarBack", out c))
            {
                scheme.SideBarBack1 = c;
                scheme.SideBarBack2 = c;
            }
            if (TryGet(colors, "SideBarBack2", out c))
                scheme.SideBarBack2 = c;
            if (TryGet(colors, "SideBarIcon", out c))
                scheme.SideBarIcon = c;
            if (TryGet(colors, "SideBarBorder", out c))
                scheme.SideBarBorder = c;

            if (TryGet(colors, "NotificationBarBack", out c))
            {
                scheme.NotificationBarBack1 = c;
                scheme.NotificationBarBack2 = c;
            }
            if (TryGet(colors, "NotificationBarBack2", out c))
                scheme.NotificationBarBack2 = c;
            if (TryGet(colors, "NotificationBarText", out c))
                scheme.NotificationBarText = c;

            return scheme;
        }
        catch
        {
            return CreateDefault();
        }
    }

    private static Dictionary<string, Color> ReadColorSchemeSection(string iniPath)
    {
        var result = new Dictionary<string, Color>(StringComparer.OrdinalIgnoreCase);
        var bytes = File.ReadAllBytes(iniPath);
        string text;
        try
        {
            text = new UTF8Encoding(false, true).GetString(bytes);
        }
        catch
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            text = Encoding.GetEncoding(932).GetString(bytes);
        }

        bool inSection = false;
        foreach (var rawLine in text.Replace("\r\n", "\n").Split('\n'))
        {
            var line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith(';'))
                continue;

            if (line.StartsWith('[') && line.EndsWith(']'))
            {
                inSection = line.Equals("[ColorScheme]", StringComparison.OrdinalIgnoreCase);
                continue;
            }

            if (!inSection)
                continue;

            int eq = line.IndexOf('=');
            if (eq <= 0)
                continue;

            var key = line[..eq].Trim();
            var val = line[(eq + 1)..].Trim();
            if (TryParseHexColor(val, out var color))
                result[key] = color;
        }

        return result;
    }

    private static bool TryGet(Dictionary<string, Color> map, string key, out Color color)
        => map.TryGetValue(key, out color);

    private static bool TryParseHexColor(string s, out Color color)
    {
        color = default;
        if (s.StartsWith('#'))
            s = s[1..];
        if (s.Length != 6)
            return false;

        if (int.TryParse(s, System.Globalization.NumberStyles.HexNumber, null, out int rgb))
        {
            color = Color.FromArgb((rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF);
            return true;
        }
        return false;
    }
}
