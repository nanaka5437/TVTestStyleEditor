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

    // Panel colors
    public Color PanelBack { get; private set; } = Color.FromArgb(0x22, 0x22, 0x22);
    public Color PanelText { get; private set; } = Color.FromArgb(0xB0, 0xB0, 0xB0);
    public Color PanelTitleBack { get; private set; } = Color.FromArgb(0x2C, 0x2C, 0x2C);
    public Color PanelTitleText { get; private set; } = Color.FromArgb(0xCC, 0xCC, 0xCC);
    public Color PanelTabBack { get; private set; } = Color.FromArgb(0x26, 0x26, 0x26);
    public Color PanelCurTabBack { get; private set; } = Color.FromArgb(0x1E, 0x75, 0xBB);
    public Color PanelCurTabText { get; private set; } = Color.FromArgb(0xEE, 0xEE, 0xEE);

    // Program Guide colors
    public Color ProgramGuideBack { get; private set; } = Color.FromArgb(0x33, 0x33, 0x33);
    public Color ProgramGuideChannelBack { get; private set; } = Color.FromArgb(0x24, 0x24, 0x24);
    public Color ProgramGuideChannelText { get; private set; } = Color.FromArgb(0xCC, 0xCC, 0xCC);
    public Color ProgramGuideTimeBack { get; private set; } = Color.FromArgb(0x20, 0x20, 0x20);
    public Color ProgramGuideTimeText { get; private set; } = Color.FromArgb(0xCC, 0xCC, 0xCC);
    public Color ProgramGuideCurTimeLine { get; private set; } = Color.FromArgb(0x00, 0xBC, 0xF2);
    public Color ProgramGuideHighlightBorder { get; private set; } = Color.FromArgb(0x66, 0x66, 0xFF);
    public Color EpgNews { get; private set; } = Color.FromArgb(0xFF, 0xFF, 0xE0);
    public Color EpgAnime { get; private set; } = Color.FromArgb(0xFF, 0xE0, 0xFF);
    public Color EpgDrama { get; private set; } = Color.FromArgb(0xFF, 0xE0, 0xE0);

    // OSD
    public Color OsdTextColor { get; private set; } = Color.FromArgb(0x00, 0xFF, 0x00);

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
            var colors = ReadColors(tvTestIni);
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

            if (TryGet(colors, "PanelBack", out c))
                scheme.PanelBack = c;
            if (TryGet(colors, "PanelText", out c))
                scheme.PanelText = c;
            if (TryGet(colors, "PanelTitleBack", out c))
                scheme.PanelTitleBack = c;
            if (TryGet(colors, "PanelTitleText", out c))
                scheme.PanelTitleText = c;
            if (TryGet(colors, "PanelTabBack", out c))
                scheme.PanelTabBack = c;
            if (TryGet(colors, "PanelCurTabBack", out c))
                scheme.PanelCurTabBack = c;
            if (TryGet(colors, "PanelCurTabText", out c))
                scheme.PanelCurTabText = c;

            if (TryGet(colors, "ProgramGuideBack", out c))
                scheme.ProgramGuideBack = c;
            if (TryGet(colors, "ProgramGuideChannelBack", out c))
                scheme.ProgramGuideChannelBack = c;
            if (TryGet(colors, "ProgramGuideChannelText", out c))
                scheme.ProgramGuideChannelText = c;
            if (TryGet(colors, "ProgramGuideTimeBack", out c))
                scheme.ProgramGuideTimeBack = c;
            if (TryGet(colors, "ProgramGuideTimeText", out c))
                scheme.ProgramGuideTimeText = c;
            if (TryGet(colors, "ProgramGuideCurTimeLine", out c))
                scheme.ProgramGuideCurTimeLine = c;
            if (TryGet(colors, "ProgramGuideHighlightBorder", out c))
                scheme.ProgramGuideHighlightBorder = c;
            if (TryGet(colors, "EPGContentNews", out c))
                scheme.EpgNews = c;
            if (TryGet(colors, "EPGContentAnime", out c))
                scheme.EpgAnime = c;
            if (TryGet(colors, "EPGContentDrama", out c))
                scheme.EpgDrama = c;

            if (TryGet(colors, "OSDTextColor", out c))
                scheme.OsdTextColor = c;

            return scheme;
        }
        catch
        {
            return CreateDefault();
        }
    }

    private static Dictionary<string, Color> ReadColors(string iniPath)
    {
        var result = new Dictionary<string, Color>(StringComparer.OrdinalIgnoreCase);
        var bytes = File.ReadAllBytes(iniPath);
        string text = DecodeIniBytes(bytes);

        string section = string.Empty;
        foreach (var rawLine in text.Replace("\r\n", "\n").Split('\n'))
        {
            var line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith(';'))
                continue;

            if (line.StartsWith('[') && line.EndsWith(']'))
            {
                section = line[1..^1].Trim();
                continue;
            }

            if (!section.Equals("ColorScheme", StringComparison.OrdinalIgnoreCase) &&
                !section.Equals("Settings", StringComparison.OrdinalIgnoreCase))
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

    private static string DecodeIniBytes(byte[] bytes)
    {
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
            return Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
        if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
            return Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2);
        if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
            return Encoding.BigEndianUnicode.GetString(bytes, 2, bytes.Length - 2);

        try
        {
            return new UTF8Encoding(false, true).GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            return Encoding.GetEncoding(932).GetString(bytes);
        }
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
