namespace TVTestStyleEditor.Models;

public readonly record struct BoxMargins(int Left, int Top, int Right, int Bottom)
{
    public int Horizontal => Left + Right;
    public int Vertical => Top + Bottom;
}

/// <summary>
/// Replicates TVTest's CStyleScaling::ToPixels unit conversion logic.
/// </summary>
public sealed class StyleMetrics
{
    private readonly StyleIniDocument _doc;
    public int Dpi { get; }

    public StyleMetrics(StyleIniDocument doc, int previewDpi = 96)
    {
        _doc = doc;
        Dpi = previewDpi > 0 ? previewDpi : 96;
    }

    public int? GetForcedDpiFromSettings()
    {
        var entry = _doc.GetEntry("Settings", "DPI");
        if (entry.IsEnabled && int.TryParse(entry.Value.Trim(), out int dpi) && dpi > 0)
            return dpi;
        return null;
    }

    public int EffectiveDpi => GetForcedDpiFromSettings() ?? Dpi;

    public string GetRaw(string section, string key)
    {
        var entry = _doc.GetEntry(section, key);
        if (entry.IsEnabled)
            return entry.Value;

        var def = StyleSchema.Find(section, key);
        if (def is not null)
            return def.DefaultRawValue;

        return entry.IsPresent ? entry.Value : string.Empty;
    }

    public int GetPx(string key, int fallback = 0)
    {
        var raw = GetRaw("Styles", key);
        if (string.IsNullOrWhiteSpace(raw))
            return fallback;

        var (val, unit) = StyleSchema.ParseDimension(raw);
        return ToPixels(val, unit, EffectiveDpi);
    }

    public int GetInt(string key, int fallback = 0)
    {
        var raw = GetRaw("Styles", key);
        return int.TryParse(raw.Trim(), out int v) ? v : fallback;
    }

    public bool GetBool(string key, bool fallback = false)
    {
        var raw = GetRaw("Styles", key).Trim();
        if (raw.Equals("true", StringComparison.OrdinalIgnoreCase))
            return true;
        if (raw.Equals("false", StringComparison.OrdinalIgnoreCase))
            return false;
        return fallback;
    }

    public string GetString(string key, string fallback = "")
    {
        var raw = GetRaw("Styles", key);
        return string.IsNullOrEmpty(raw) ? fallback : StyleSchema.Unquote(raw);
    }

    public BoxMargins GetMargins(string prefix)
    {
        return new BoxMargins(
            Math.Max(0, GetPx($"{prefix}.left")),
            Math.Max(0, GetPx($"{prefix}.top")),
            Math.Max(0, GetPx($"{prefix}.right")),
            Math.Max(0, GetPx($"{prefix}.bottom")));
    }

    public static int ToPixels(int value, string unit, int dpi)
    {
        return unit.ToLowerInvariant() switch
        {
            "px" => value,
            "pt" => MulDiv(value, dpi, 72),
            "dp" => MulDiv(value, dpi, 160),
            _ => MulDiv(value, dpi, 96) // LogicalPixel
        };
    }

    public static int FromPixels(int pixels, string unit, int dpi)
    {
        if (dpi <= 0)
            dpi = 96;

        return unit.ToLowerInvariant() switch
        {
            "px" => pixels,
            "pt" => MulDiv(pixels, 72, dpi),
            "dp" => MulDiv(pixels, 160, dpi),
            _ => MulDiv(pixels, 96, dpi)
        };
    }

    private static int MulDiv(int number, int numerator, int denominator)
    {
        if (denominator == 0)
            return 0;
        return (int)Math.Round((double)number * numerator / denominator, MidpointRounding.AwayFromZero);
    }
}
