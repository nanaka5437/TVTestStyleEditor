using System.Text;
using System.Text.RegularExpressions;

namespace TVTestStyleEditor.Models;

public enum IniLineKind
{
    Blank,
    Comment,
    Section,
    Entry
}

public sealed class IniLine
{
    public IniLineKind Kind { get; set; }
    public string RawText { get; set; } = string.Empty;
    public string Section { get; set; } = string.Empty;
    public string Key { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public bool IsCommented { get; set; }

    public string Format()
    {
        if (Kind != IniLineKind.Entry)
            return RawText;

        return IsCommented ? $";{Key}={Value}" : $"{Key}={Value}";
    }
}

public sealed record IniEntryState(bool IsPresent, bool IsEnabled, string Value);

public sealed partial class StyleIniDocument
{
    private static readonly Regex SectionRegex = MySectionRegex();
    private static readonly Regex EntryRegex = MyEntryRegex();

    public string? FilePath { get; private set; }
    // TVTest's CIniFile::Open supports UTF-16 LE BOM (and CP_ACP), not UTF-8 BOM
    public Encoding Encoding { get; private set; } = Encoding.Unicode;
    public string LineEnding { get; private set; } = "\r\n";
    public List<IniLine> Lines { get; } = [];
    public string OriginalContent { get; private set; } = string.Empty;

    public bool IsDirty => ToText() != OriginalContent;

    public static StyleIniDocument Load(string path)
    {
        var bytes = File.ReadAllBytes(path);
        var encoding = DetectEncoding(bytes, out int preambleLength);
        var text = encoding.GetString(bytes, preambleLength, bytes.Length - preambleLength);

        var doc = Parse(text);
        doc.FilePath = path;
        doc.Encoding = encoding;
        doc.OriginalContent = doc.ToText();
        return doc;
    }

    public static StyleIniDocument CreateFromTemplate(string templateText, string? filePath = null)
    {
        var doc = Parse(templateText);
        doc.FilePath = filePath;
        doc.Encoding = Encoding.Unicode;
        doc.OriginalContent = filePath is null ? string.Empty : doc.ToText();
        return doc;
    }

    public static StyleIniDocument Parse(string text)
    {
        var doc = new StyleIniDocument
        {
            LineEnding = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n"
        };

        var normalized = text.Replace("\r\n", "\n");
        var rawLines = normalized.Split('\n');
        // Keep trailing empty line behavior consistent
        if (rawLines.Length > 0 && rawLines[^1] == string.Empty && normalized.EndsWith('\n'))
        {
            rawLines = rawLines[..^1];
        }

        string currentSection = string.Empty;

        foreach (var raw in rawLines)
        {
            var trimmed = raw.Trim();
            if (trimmed.Length == 0)
            {
                doc.Lines.Add(new IniLine
                {
                    Kind = IniLineKind.Blank,
                    RawText = raw,
                    Section = currentSection
                });
                continue;
            }

            var secMatch = SectionRegex.Match(trimmed);
            if (secMatch.Success)
            {
                currentSection = secMatch.Groups[1].Value.Trim();
                doc.Lines.Add(new IniLine
                {
                    Kind = IniLineKind.Section,
                    RawText = raw,
                    Section = currentSection
                });
                continue;
            }

            // Double semicolon (;;) is always a prose/header comment in TVTest.style.ini
            if (trimmed.StartsWith(";;", StringComparison.Ordinal))
            {
                doc.Lines.Add(new IniLine
                {
                    Kind = IniLineKind.Comment,
                    RawText = raw,
                    Section = currentSection
                });
                continue;
            }

            bool isCommented = trimmed.StartsWith(';');
            var candidate = isCommented ? trimmed[1..] : trimmed;
            var entryMatch = EntryRegex.Match(candidate);
            if (entryMatch.Success && !string.IsNullOrEmpty(currentSection))
            {
                doc.Lines.Add(new IniLine
                {
                    Kind = IniLineKind.Entry,
                    RawText = raw,
                    Section = currentSection,
                    Key = entryMatch.Groups[1].Value.Trim(),
                    Value = entryMatch.Groups[2].Value,
                    IsCommented = isCommented
                });
                continue;
            }

            doc.Lines.Add(new IniLine
            {
                Kind = IniLineKind.Comment,
                RawText = raw,
                Section = currentSection
            });
        }

        doc.OriginalContent = doc.ToText();
        return doc;
    }

    public IniEntryState GetEntry(string section, string key)
    {
        IniLine? fallbackCommented = null;
        foreach (var line in Lines)
        {
            if (line.Kind == IniLineKind.Entry &&
                string.Equals(line.Section, section, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(line.Key, key, StringComparison.OrdinalIgnoreCase))
            {
                if (!line.IsCommented)
                    return new IniEntryState(true, true, line.Value);

                fallbackCommented ??= line;
            }
        }

        if (fallbackCommented is not null)
            return new IniEntryState(true, false, fallbackCommented.Value);

        return new IniEntryState(false, false, string.Empty);
    }

    public void SetEntry(string section, string key, bool enabled, string value, string? commentAbove = null)
    {
        // Find active entry first, otherwise commented entry
        IniLine? target = null;
        foreach (var line in Lines)
        {
            if (line.Kind == IniLineKind.Entry &&
                string.Equals(line.Section, section, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(line.Key, key, StringComparison.OrdinalIgnoreCase))
            {
                if (!line.IsCommented)
                {
                    target = line;
                    break;
                }
                target ??= line;
            }
        }

        if (target is not null)
        {
            target.IsCommented = !enabled;
            target.Value = value;
            target.RawText = target.Format();
            return;
        }

        // Not present in file yet: only insert if enabled (or explicitly needed)
        if (!enabled)
            return;

        InsertEntryIntoSection(section, key, enabled, value, commentAbove);
    }

    private void InsertEntryIntoSection(string section, string key, bool enabled, string value, string? commentAbove)
    {
        int sectionStart = -1;
        int sectionEnd = Lines.Count;

        for (int i = 0; i < Lines.Count; i++)
        {
            if (Lines[i].Kind == IniLineKind.Section)
            {
                if (string.Equals(Lines[i].Section, section, StringComparison.OrdinalIgnoreCase))
                {
                    sectionStart = i;
                }
                else if (sectionStart >= 0)
                {
                    sectionEnd = i;
                    break;
                }
            }
        }

        if (sectionStart < 0)
        {
            if (Lines.Count > 0 && Lines[^1].Kind != IniLineKind.Blank)
                Lines.Add(new IniLine { Kind = IniLineKind.Blank, RawText = string.Empty });

            Lines.Add(new IniLine
            {
                Kind = IniLineKind.Section,
                RawText = $"[{section}]",
                Section = section
            });
            sectionEnd = Lines.Count;
        }
        else
        {
            // Insert before trailing blank lines of the section
            while (sectionEnd > sectionStart + 1 && Lines[sectionEnd - 1].Kind == IniLineKind.Blank)
            {
                sectionEnd--;
            }
        }

        int insertIndex = sectionEnd;
        if (!string.IsNullOrWhiteSpace(commentAbove))
        {
            foreach (var cLine in commentAbove.Replace("\r\n", "\n").Split('\n'))
            {
                Lines.Insert(insertIndex++, new IniLine
                {
                    Kind = IniLineKind.Comment,
                    RawText = cLine.StartsWith(";;", StringComparison.Ordinal) ? cLine : $";; {cLine}",
                    Section = section
                });
            }
        }

        var entry = new IniLine
        {
            Kind = IniLineKind.Entry,
            Section = section,
            Key = key,
            Value = value,
            IsCommented = !enabled
        };
        entry.RawText = entry.Format();
        Lines.Insert(insertIndex, entry);
    }

    public IEnumerable<(string Section, string Key, bool IsEnabled, string Value)> EnumerateAllEntries()
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        // Active entries first
        foreach (var line in Lines)
        {
            if (line.Kind == IniLineKind.Entry && !line.IsCommented)
            {
                var composite = $"{line.Section}|{line.Key}";
                if (seen.Add(composite))
                    yield return (line.Section, line.Key, true, line.Value);
            }
        }
        foreach (var line in Lines)
        {
            if (line.Kind == IniLineKind.Entry && line.IsCommented)
            {
                var composite = $"{line.Section}|{line.Key}";
                if (seen.Add(composite))
                    yield return (line.Section, line.Key, false, line.Value);
            }
        }
    }

    public int CountActiveEntries()
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in Lines)
        {
            if (line.Kind == IniLineKind.Entry && !line.IsCommented)
                seen.Add($"{line.Section}|{line.Key}");
        }
        return seen.Count;
    }

    public string ToText()
    {
        var sb = new StringBuilder();
        foreach (var line in Lines)
        {
            sb.Append(line.Format());
            sb.Append(LineEnding);
        }
        return sb.ToString();
    }

    public void Save(string? path = null, bool createBackup = true)
    {
        var targetPath = path ?? FilePath ?? throw new InvalidOperationException("保存先パスが指定されていません。");

        if (createBackup && File.Exists(targetPath))
        {
            var backupPath = targetPath + ".bak";
            File.Copy(targetPath, backupPath, overwrite: true);
        }

        var content = ToText();
        var preamble = Encoding.GetPreamble();
        var body = Encoding.GetBytes(content);
        using (var fs = new FileStream(targetPath, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            if (preamble.Length > 0)
                fs.Write(preamble, 0, preamble.Length);
            fs.Write(body, 0, body.Length);
        }

        FilePath = targetPath;
        OriginalContent = content;
    }

    public List<string> BuildChangeSummaryLines()
    {
        var oldLines = OriginalContent.Replace("\r\n", "\n").Split('\n');
        var newLines = ToText().Replace("\r\n", "\n").Split('\n');

        var result = new List<string>();
        int max = Math.Max(oldLines.Length, newLines.Length);
        int i = 0, j = 0;

        // Simple readable line diff
        var oldSet = new Dictionary<string, int>();
        for (int idx = 0; idx < oldLines.Length; idx++)
            oldSet.TryAdd(oldLines[idx], idx);

        while (i < oldLines.Length || j < newLines.Length)
        {
            if (i < oldLines.Length && j < newLines.Length && oldLines[i] == newLines[j])
            {
                i++;
                j++;
                continue;
            }

            if (j < newLines.Length && (i >= oldLines.Length || (j + 1 < newLines.Length && oldLines[i] == newLines[j + 1])))
            {
                result.Add($"+ {newLines[j]}");
                j++;
            }
            else if (i < oldLines.Length && (j >= newLines.Length || (i + 1 < oldLines.Length && oldLines[i + 1] == newLines[j])))
            {
                result.Add($"- {oldLines[i]}");
                i++;
            }
            else
            {
                if (i < oldLines.Length)
                {
                    result.Add($"- {oldLines[i]}");
                    i++;
                }
                if (j < newLines.Length)
                {
                    result.Add($"+ {newLines[j]}");
                    j++;
                }
            }

            if (result.Count > max * 2)
                break;
        }

        return result;
    }

    private static Encoding DetectEncoding(byte[] bytes, out int preambleLength)
    {
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
        {
            preambleLength = 3;
            return new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);
        }
        if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
        {
            preambleLength = 2;
            return Encoding.Unicode;
        }
        if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
        {
            preambleLength = 2;
            return Encoding.BigEndianUnicode;
        }

        preambleLength = 0;
        // Pure ASCII files without BOM should default to CP932 (CP_ACP on Japanese Windows)
        // because TVTest decodes BOM-less INI files with CP_ACP rather than UTF-8.
        bool isAsciiOnly = bytes.All(b => b < 0x80);
        if (isAsciiOnly)
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            return Encoding.GetEncoding(932);
        }

        try
        {
            var utf8Strict = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
            _ = utf8Strict.GetString(bytes);
            return new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
        }
        catch (DecoderFallbackException)
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            return Encoding.GetEncoding(932);
        }
    }

    [GeneratedRegex(@"^\[([^\]]+)\]$")]
    private static partial Regex MySectionRegex();

    [GeneratedRegex(@"^([A-Za-z0-9_.\-]+)\s*=\s*(.*)$")]
    private static partial Regex MyEntryRegex();
}
