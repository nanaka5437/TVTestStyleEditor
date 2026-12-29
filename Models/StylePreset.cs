namespace TVTestStyleEditor.Models;

public sealed class PresetEntry
{
    public string Section { get; set; } = "Styles";
    public string Key { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
}

public sealed class StylePreset
{
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public bool IsBuiltIn { get; set; }
    public List<PresetEntry> Entries { get; set; } = [];

    public static IReadOnlyList<StylePreset> GetBuiltInPresets() =>
    [
        new StylePreset
        {
            Name = "[標準] Windows 11 角丸",
            Description = "細枠でも Windows 11 のウィンドウ角丸（round）を適用します。",
            IsBuiltIn = true,
            Entries =
            [
                new PresetEntry { Section = "Styles", Key = "main-window.corner.style", Value = "\"round\"" }
            ]
        },
        new StylePreset
        {
            Name = "[標準] Windows 11 小さい角丸",
            Description = "控えめな角丸（small-round）を適用します。",
            IsBuiltIn = true,
            Entries =
            [
                new PresetEntry { Section = "Styles", Key = "main-window.corner.style", Value = "\"small-round\"" }
            ]
        },
        new StylePreset
        {
            Name = "[標準] コンパクト（省スペース）",
            Description = "タイトルバー・ステータスバー・パネルの余白を詰めて映像領域を広くします。",
            IsBuiltIn = true,
            Entries =
            [
                new PresetEntry { Section = "Styles", Key = "title-bar.label.margin.top", Value = "1" },
                new PresetEntry { Section = "Styles", Key = "title-bar.label.margin.bottom", Value = "1" },
                new PresetEntry { Section = "Styles", Key = "title-bar.label.extra-height", Value = "2" },
                new PresetEntry { Section = "Styles", Key = "title-bar.button.padding.top", Value = "2" },
                new PresetEntry { Section = "Styles", Key = "title-bar.button.padding.bottom", Value = "2" },
                new PresetEntry { Section = "Styles", Key = "status-bar.item.padding.top", Value = "1" },
                new PresetEntry { Section = "Styles", Key = "status-bar.item.padding.bottom", Value = "1" },
                new PresetEntry { Section = "Styles", Key = "status-bar.item.text.extra-height", Value = "2" },
                new PresetEntry { Section = "Styles", Key = "panel.tab.padding.top", Value = "2" },
                new PresetEntry { Section = "Styles", Key = "panel.tab.padding.bottom", Value = "2" },
                new PresetEntry { Section = "Styles", Key = "panel.client.margin.left", Value = "2" },
                new PresetEntry { Section = "Styles", Key = "panel.client.margin.top", Value = "2" },
                new PresetEntry { Section = "Styles", Key = "panel.client.margin.right", Value = "2" },
                new PresetEntry { Section = "Styles", Key = "panel.client.margin.bottom", Value = "2" }
            ]
        },
        new StylePreset
        {
            Name = "[標準] 高 DPI / 4K 向け（大きめ）",
            Description = "高解像度モニタ向けにアイコン・ボタン・音量バーを視認しやすく拡大します。",
            IsBuiltIn = true,
            Entries =
            [
                new PresetEntry { Section = "Styles", Key = "title-bar.icon.width", Value = "20" },
                new PresetEntry { Section = "Styles", Key = "title-bar.icon.height", Value = "20" },
                new PresetEntry { Section = "Styles", Key = "title-bar.button.icon.width", Value = "16" },
                new PresetEntry { Section = "Styles", Key = "title-bar.button.icon.height", Value = "16" },
                new PresetEntry { Section = "Styles", Key = "title-bar.button.padding.left", Value = "6" },
                new PresetEntry { Section = "Styles", Key = "title-bar.button.padding.right", Value = "6" },
                new PresetEntry { Section = "Styles", Key = "status-bar.item.icon.width", Value = "20" },
                new PresetEntry { Section = "Styles", Key = "status-bar.item.icon.height", Value = "20" },
                new PresetEntry { Section = "Styles", Key = "status-bar.volume.bar.height", Value = "12" },
                new PresetEntry { Section = "Styles", Key = "side-bar.item.icon.width", Value = "20" },
                new PresetEntry { Section = "Styles", Key = "side-bar.item.icon.height", Value = "20" }
            ]
        }
    ];
}
