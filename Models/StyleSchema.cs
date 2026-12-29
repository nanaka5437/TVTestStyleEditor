using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;

namespace TVTestStyleEditor.Models;

public enum StyleValueKind
{
    Dimension, // int + optional unit ("", "px", "pt", "dp")
    Integer,   // unitless int
    Boolean,   // true / false
    Enum,      // quoted string from fixed options
    String     // quoted string
}

public sealed record EnumOption(string RawValue, string DisplayName);

public sealed class StyleFieldDefinition
{
    public required string Section { get; init; }
    public required string Category { get; init; }
    public required string Key { get; init; }
    public required StyleValueKind Kind { get; init; }
    public required string DefaultRawValue { get; init; }
    public string Description { get; init; } = string.Empty;
    public IReadOnlyList<EnumOption> EnumOptions { get; init; } = [];
    public bool IsUnknownCustom { get; init; }
}

public static partial class StyleSchema
{
    private static readonly Lazy<IReadOnlyList<StyleFieldDefinition>> _definitions = new(BuildDefinitions);
    private static readonly Lazy<string> _templateText = new(LoadTemplateText);

    public static string TemplateText => _templateText.Value;
    public static IReadOnlyList<StyleFieldDefinition> Definitions => _definitions.Value;

    public static readonly string[] DimensionUnits = ["", "px", "pt", "dp"];

    public static string UnitToDisplay(string unit) => unit switch
    {
        "" => "なし (論理px)",
        "px" => "px (物理px)",
        "pt" => "pt (ポイント)",
        "dp" => "dp (dip)",
        _ => unit
    };

    public static (int Value, string Unit) ParseDimension(string raw)
    {
        return TryParseDimension(raw, out int value, out string unit) ? (value, unit) : (0, "");
    }

    public static bool TryParseDimension(string raw, out int value, out string unit)
    {
        var m = DimensionRegex().Match(raw.Trim());
        if (m.Success && int.TryParse(m.Groups[1].Value, out value))
        {
            unit = m.Groups[2].Value.ToLowerInvariant();
            return true;
        }
        value = 0;
        unit = "";
        return false;
    }

    public static string FormatDimension(int value, string unit)
        => string.IsNullOrEmpty(unit) ? value.ToString() : $"{value}{unit}";

    public static string Unquote(string raw)
    {
        var t = raw.Trim();
        if (t.Length >= 2 && t.StartsWith('"') && t.EndsWith('"'))
            return t[1..^1];
        return t;
    }

    public static string Quote(string value)
    {
        if (value.StartsWith('"') && value.EndsWith('"') && value.Length >= 2)
            return value;
        return $"\"{value}\"";
    }

    public static StyleFieldDefinition? Find(string section, string key)
    {
        return Definitions.FirstOrDefault(d =>
            string.Equals(d.Section, section, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(d.Key, key, StringComparison.OrdinalIgnoreCase));
    }

    private static readonly Dictionary<string, IReadOnlyList<EnumOption>> KnownEnums = new(StringComparer.OrdinalIgnoreCase)
    {
        ["main-window.corner.style"] =
        [
            new("\"\"", "デフォルト (通常枠のみ角丸)"),
            new("\"round\"", "round (角丸)"),
            new("\"small-round\"", "small-round (小さい角丸)"),
            new("\"square\"", "square (四角)")
        ],
        ["channel-osd.logo.effect"] =
        [
            new("\"\"", "なし"),
            new("\"gloss\"", "gloss (テカリ効果)")
        ]
    };

    private static readonly HashSet<string> UnitlessIntegerKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "DPI",
        "osd.text-size-ratio",
        "osd.composite-text-size-ratio",
        "volume-osd.horizontal-scale",
        "volume-osd.steps",
        "event-osd.text-size-ratio",
        "event-osd.text-outline",
        "display.text-size-ratio.horz",
        "display.text-size-ratio.vert",
        "display.text-size-scale-base"
    };

    private static readonly Dictionary<string, string> ExtraDescriptions = new(StringComparer.OrdinalIgnoreCase)
    {
        ["main-window.corner.style"] = "Windows 11 のウィンドウの角のスタイル。デフォルトでは通常枠のみ角丸になります。",
        ["channel-osd.logo.effect"] = "チャンネル変更時の局ロゴ表示効果。\"gloss\" でテカリ効果、\"\" で効果なし。",
        ["channel-osd.animation"] = "チャンネル変更時の OSD をアニメーション表示するかどうか。",
        ["program-guide.header.shadow.height"] = "EPG 番組表の上部の影の高さ（0 で影なし）。",
        ["program-guide.event.line-spacing"] = "EPG 番組表の行間。",
        ["program-guide.extend-frame"] = "EPG 番組表のウィンドウ枠拡張。",
        ["program-guide.allow-dark-mode"] = "EPG 番組表でダークモードを許可する。",
        ["main-window.allow-dark-mode"] = "メインウィンドウでダークモードを許可する。",
        ["osd.text-size-ratio"] = "OSD の文字サイズを画面幅の何分の1にするか。",
        ["osd.composite-text-size-ratio"] = "映像合成 OSD の文字サイズを画面幅の何分の1にするか。",
        ["display.text-size-ratio.horz"] = "ホーム/チャンネル選択画面の文字サイズ（幅の何分の1か）。",
        ["display.text-size-ratio.vert"] = "ホーム/チャンネル選択画面の文字サイズ（高さの何分の1か）。",
        ["display.text-size-scale-base"] = "ホーム/チャンネル選択画面の文字サイズ調整基準（大きいほど文字が小さめ）。"
    };

    private static string LoadTemplateText()
    {
        var asm = Assembly.GetExecutingAssembly();
        using var stream = asm.GetManifestResourceStream("TVTestStyleEditor.Resources.Template.style.ini")
            ?? throw new InvalidOperationException("埋め込みリソース Template.style.ini が見つかりません。");
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }

    private static IReadOnlyList<StyleFieldDefinition> BuildDefinitions()
    {
        var doc = StyleIniDocument.Parse(TemplateText);
        var list = new List<StyleFieldDefinition>();

        string currentCategory = "全般";
        var pendingComments = new List<string>();
        bool seenFirstSection = false;

        foreach (var line in doc.Lines)
        {
            if (line.Kind == IniLineKind.Section)
            {
                seenFirstSection = true;
                pendingComments.Clear();
                currentCategory = line.Section.Equals("Settings", StringComparison.OrdinalIgnoreCase)
                    ? "[Settings] 全般設定"
                    : "全般";
                continue;
            }

            if (!seenFirstSection)
                continue;

            if (line.Kind == IniLineKind.Blank)
            {
                pendingComments.Clear();
                continue;
            }

            if (line.Kind == IniLineKind.Comment)
            {
                var text = line.RawText.TrimStart(';').Trim();
                if (!string.IsNullOrEmpty(text))
                    pendingComments.Add(text);
                continue;
            }

            if (line.Kind == IniLineKind.Entry)
            {
                string description = string.Empty;

                if (line.Section.Equals("Styles", StringComparison.OrdinalIgnoreCase))
                {
                    // Single short comment before a group is a category header in Template.style.ini
                    if (pendingComments.Count == 1 &&
                        !pendingComments[0].Contains('。') &&
                        !pendingComments[0].Contains("場合"))
                    {
                        currentCategory = pendingComments[0];
                    }
                    else if (pendingComments.Count > 0)
                    {
                        description = string.Join(Environment.NewLine, pendingComments);
                    }
                }
                else
                {
                    if (pendingComments.Count > 0)
                        description = string.Join(Environment.NewLine, pendingComments);
                }

                pendingComments.Clear();

                if (string.IsNullOrEmpty(description) && ExtraDescriptions.TryGetValue(line.Key, out var extra))
                    description = extra;

                var kind = InferKind(line.Key, line.Value);
                KnownEnums.TryGetValue(line.Key, out var enumOptions);

                list.Add(new StyleFieldDefinition
                {
                    Section = line.Section,
                    Category = currentCategory,
                    Key = line.Key,
                    Kind = kind,
                    DefaultRawValue = line.Value,
                    Description = description,
                    EnumOptions = enumOptions ?? []
                });
            }
        }

        return list;
    }

    private static StyleValueKind InferKind(string key, string rawValue)
    {
        if (KnownEnums.ContainsKey(key))
            return StyleValueKind.Enum;

        var trimmed = rawValue.Trim();
        if (trimmed.Equals("true", StringComparison.OrdinalIgnoreCase) ||
            trimmed.Equals("false", StringComparison.OrdinalIgnoreCase))
            return StyleValueKind.Boolean;

        if (trimmed.StartsWith('"') && trimmed.EndsWith('"'))
            return StyleValueKind.String;

        if (UnitlessIntegerKeys.Contains(key))
            return StyleValueKind.Integer;

        if (DimensionRegex().IsMatch(trimmed))
            return StyleValueKind.Dimension;

        return StyleValueKind.String;
    }

    [GeneratedRegex(@"^(-?\d+)\s*(px|pt|dp)?$", RegexOptions.IgnoreCase)]
    private static partial Regex DimensionRegex();
}
