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
    public string? Terminator { get; set; }
    public string Section { get; set; } = string.Empty;
    public string Key { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public bool IsCommented { get; set; }

    internal IniLine Clone() => (IniLine)MemberwiseClone();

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
    private bool _endsWithNewline = true;
    public List<IniLine> Lines { get; } = [];
    public string OriginalContent { get; private set; } = string.Empty;

    public bool IsDirty => ToText() != OriginalContent;

    internal void RestoreText(string text)
    {
        var snapshot = Parse(text);
        Lines.Clear();
        Lines.AddRange(snapshot.Lines);
        LineEnding = snapshot.LineEnding;
        _endsWithNewline = snapshot._endsWithNewline;
    }

    internal IReadOnlyList<IniLine> CaptureLines() => Lines.Select(line => line.Clone()).ToArray();

    internal void RestoreLines(IReadOnlyList<IniLine> snapshot)
    {
        Lines.Clear();
        Lines.AddRange(snapshot.Select(line => line.Clone()));
    }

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
        // Newly created template has not been written to disk yet, so treat as dirty until Save()
        doc.OriginalContent = string.Empty;
        return doc;
    }

    public static StyleIniDocument Parse(string text)
    {
        var doc = new StyleIniDocument
        {
            LineEnding = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n"
        };

        doc._endsWithNewline = text.EndsWith('\n');
        var rawLines = Regex.Matches(text, @"([^\n]*)(\n|$)");

        string currentSection = string.Empty;

        foreach (Match match in rawLines)
        {
            if (match.Length == 0)
                continue;
            var raw = match.Groups[1].Value;
            var terminator = match.Groups[2].Value;
            if (terminator.Length != 0 && raw.EndsWith('\r'))
            {
                raw = raw[..^1];
                terminator = "\r\n";
            }
            var trimmed = raw.Trim();
            if (trimmed.Length == 0)
            {
                doc.Lines.Add(new IniLine
                {
                    Kind = IniLineKind.Blank,
                    RawText = raw,
                    Terminator = terminator,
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
                    Terminator = terminator,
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
                    Terminator = terminator,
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
                    Terminator = terminator,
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
                Terminator = terminator,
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
        var activeMatches = new List<IniLine>();
        IniLine? firstCommented = null;
        IniLine? firstMatch = null;

        foreach (var line in Lines)
        {
            if (line.Kind == IniLineKind.Entry &&
                string.Equals(line.Section, section, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(line.Key, key, StringComparison.OrdinalIgnoreCase))
            {
                firstMatch ??= line;
                if (!line.IsCommented)
                    activeMatches.Add(line);
                else
                    firstCommented ??= line;
            }
        }

        if (activeMatches.Count > 0)
        {
            if (!enabled)
            {
                // Comment out ALL active duplicates so disabling actually takes effect
                foreach (var m in activeMatches)
                {
                    m.IsCommented = true;
                    m.RawText = m.Format();
                }
                // GetEntry returns the first commented match when none are active.
                firstMatch!.Value = value;
                firstMatch.RawText = firstMatch.Format();
                return;
            }

            // Update first active entry and comment out any additional active duplicates
            activeMatches[0].IsCommented = false;
            activeMatches[0].Value = value;
            activeMatches[0].RawText = activeMatches[0].Format();
            for (int i = 1; i < activeMatches.Count; i++)
            {
                activeMatches[i].IsCommented = true;
                activeMatches[i].RawText = activeMatches[i].Format();
            }
            return;
        }

        if (firstCommented is not null)
        {
            firstCommented.IsCommented = !enabled;
            firstCommented.Value = value;
            firstCommented.RawText = firstCommented.Format();
            return;
        }

        // Not present in file yet: only insert if enabled
        if (!enabled)
            return;

        InsertEntryIntoSection(section, key, enabled, value, commentAbove);
    }

    public void RemoveEntry(string section, string key, string? autoCommentAbove = null)
    {
        int idx = Lines.FindLastIndex(line =>
            line.Kind == IniLineKind.Entry &&
            string.Equals(line.Section, section, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(line.Key, key, StringComparison.OrdinalIgnoreCase));

        if (idx < 0)
            return;

        Lines.RemoveAt(idx);

        // Remove matching auto-inserted comment block directly above, if present
        if (!string.IsNullOrWhiteSpace(autoCommentAbove))
        {
            var commentLines = autoCommentAbove
                .Replace("\r\n", "\n")
                .Split('\n')
                .Select(c => c.StartsWith(";;", StringComparison.Ordinal) ? c : $";; {c}")
                .ToArray();

            if (idx >= commentLines.Length)
            {
                bool allMatch = true;
                for (int i = 0; i < commentLines.Length; i++)
                {
                    var l = Lines[idx - commentLines.Length + i];
                    if (l.Kind != IniLineKind.Comment || l.RawText != commentLines[i])
                    {
                        allMatch = false;
                        break;
                    }
                }
                if (allMatch)
                    Lines.RemoveRange(idx - commentLines.Length, commentLines.Length);
            }
        }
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
        for (int i = 0; i < Lines.Count; i++)
        {
            var line = Lines[i];
            sb.Append(line.RawText);
            if (i < Lines.Count - 1 || _endsWithNewline)
                sb.Append(string.IsNullOrEmpty(line.Terminator) ? LineEnding : line.Terminator);
        }
        return sb.ToString();
    }

    public void Save(string? path = null, bool createBackup = true)
    {
        var targetPath = path ?? FilePath ?? throw new InvalidOperationException("保存先パスが指定されていません。");

        var content = ToText();
        var saveEncoding = (Encoding)Encoding.Clone();
        saveEncoding.EncoderFallback = EncoderFallback.ExceptionFallback;
        byte[] body;
        try
        {
            body = saveEncoding.GetBytes(content);
        }
        catch (EncoderFallbackException) when (saveEncoding.CodePage == 932)
        {
            // TVTest supports UTF-16 LE with BOM, including characters absent from CP932.
            saveEncoding = new UnicodeEncoding(false, true, true);
            body = saveEncoding.GetBytes(content);
        }
        var preamble = saveEncoding.GetPreamble();

        if (createBackup && File.Exists(targetPath))
        {
            var backupPath = targetPath + ".bak";
            File.Copy(targetPath, backupPath, overwrite: true);
        }

        using (var fs = new FileStream(targetPath, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            if (preamble.Length > 0)
                fs.Write(preamble, 0, preamble.Length);
            fs.Write(body, 0, body.Length);
        }

        FilePath = targetPath;
        Encoding = saveEncoding;
        OriginalContent = content;
    }

    public List<string> BuildChangeSummaryLines()
    {
        var oldLines = OriginalContent.Replace("\r\n", "\n").Split('\n');
        var newLines = ToText().Replace("\r\n", "\n").Split('\n');

        int n = oldLines.Length;
        int m = newLines.Length;

        // Trim common prefix and suffix to keep LCS table tiny
        int prefix = 0;
        while (prefix < n && prefix < m && oldLines[prefix] == newLines[prefix])
            prefix++;

        int suffix = 0;
        while (suffix < n - prefix && suffix < m - prefix && oldLines[n - 1 - suffix] == newLines[m - 1 - suffix])
            suffix++;

        int midN = n - prefix - suffix;
        int midM = m - prefix - suffix;

        var result = new List<string>();
        if (midN == 0 && midM == 0)
            return result;

        // Standard DP LCS over the differing middle region
        var dp = new int[midN + 1, midM + 1];
        for (int i = midN - 1; i >= 0; i--)
        {
            for (int j = midM - 1; j >= 0; j--)
            {
                if (oldLines[prefix + i] == newLines[prefix + j])
                    dp[i, j] = dp[i + 1, j + 1] + 1;
                else
                    dp[i, j] = Math.Max(dp[i + 1, j], dp[i, j + 1]);
            }
        }

        int ai = 0, bi = 0;
        while (ai < midN || bi < midM)
        {
            if (ai < midN && bi < midM && oldLines[prefix + ai] == newLines[prefix + bi])
            {
                ai++;
                bi++;
            }
            else if (bi < midM && (ai == midN || dp[ai, bi + 1] >= dp[ai + 1, bi]))
            {
                result.Add($"+ {newLines[prefix + bi]}");
                bi++;
            }
            else
            {
                result.Add($"- {oldLines[prefix + ai]}");
                ai++;
            }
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
