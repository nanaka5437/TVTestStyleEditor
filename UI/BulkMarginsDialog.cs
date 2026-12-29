using TVTestStyleEditor.Models;

namespace TVTestStyleEditor.UI;

public sealed class BulkMarginsDialog : Form
{
    private static readonly string[] SideSuffixes = ["left", "top", "right", "bottom"];
    private static readonly string[] SideLabels = ["左 (left)", "上 (top)", "右 (right)", "下 (bottom)"];

    private readonly Dictionary<string, (NumericUpDown Num, ComboBox Unit)> _controls = new(StringComparer.OrdinalIgnoreCase);

    public Dictionary<string, string> ResultValues { get; } = new(StringComparer.OrdinalIgnoreCase);

    public BulkMarginsDialog(string prefix, StyleIniDocument doc)
    {
        Text = $"4方向一括設定: {prefix}";
        ClientSize = new Size(404, 271);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;

        var unitDisplays = StyleSchema.DimensionUnits.Select(StyleSchema.UnitToDisplay).ToArray();

        // Uniform quick-apply bar
        var quickGroup = new GroupBox
        {
            Text = "4方向まとめて同じ値にする",
            Location = new Point(12, 10),
            Size = new Size(380, 62)
        };

        var quickNum = new NumericUpDown
        {
            Location = new Point(12, 24),
            Width = 84,
            Minimum = int.MinValue,
            Maximum = int.MaxValue
        };
        var quickUnit = new ComboBox
        {
            Location = new Point(104, 24),
            Width = 128,
            DropDownStyle = ComboBoxStyle.DropDownList
        };
        quickUnit.Items.AddRange(unitDisplays);
        quickUnit.SelectedIndex = 0;

        var applyAllBtn = new Button
        {
            Text = "すべてに反映",
            Location = new Point(242, 22),
            Width = 124,
            Height = 26
        };
        applyAllBtn.Click += (_, _) =>
        {
            foreach (var pair in _controls.Values)
            {
                pair.Num.Value = quickNum.Value;
                pair.Unit.SelectedIndex = quickUnit.SelectedIndex;
            }
        };

        quickGroup.Controls.AddRange([quickNum, quickUnit, applyAllBtn]);

        // Individual 4 sides
        var sidesGroup = new GroupBox
        {
            Text = "個別設定",
            Location = new Point(12, 80),
            Size = new Size(380, 140)
        };

        for (int i = 0; i < SideSuffixes.Length; i++)
        {
            var suffix = SideSuffixes[i];
            var fullKey = $"{prefix}.{suffix}";
            var def = StyleSchema.Find("Styles", fullKey);
            var entry = doc.GetEntry("Styles", fullKey);
            var raw = entry.IsPresent ? entry.Value : (def?.DefaultRawValue ?? "0");
            var (val, unit) = StyleSchema.ParseDimension(raw);

            int y = 24 + i * 28;
            var lbl = new Label
            {
                Text = SideLabels[i],
                Location = new Point(12, y + 3),
                Width = 96
            };
            var num = new NumericUpDown
            {
                Location = new Point(114, y),
                Width = 90,
                Minimum = int.MinValue,
                Maximum = int.MaxValue,
                Value = val,
                Enabled = def is not null
            };
            var unitCombo = new ComboBox
            {
                Location = new Point(214, y),
                Width = 148,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Enabled = def is not null
            };
            unitCombo.Items.AddRange(unitDisplays);
            int uIdx = Array.IndexOf(StyleSchema.DimensionUnits, unit);
            unitCombo.SelectedIndex = uIdx >= 0 ? uIdx : 0;

            sidesGroup.Controls.AddRange([lbl, num, unitCombo]);
            if (def is not null)
                _controls[fullKey] = (num, unitCombo);
        }

        var okBtn = new Button
        {
            Text = "適用",
            DialogResult = DialogResult.OK,
            Location = new Point(218, 232),
            Width = 84,
            Height = 28
        };
        okBtn.Click += (_, _) =>
        {
            foreach (var kv in _controls)
            {
                var unit = kv.Value.Unit.SelectedIndex >= 0
                    ? StyleSchema.DimensionUnits[kv.Value.Unit.SelectedIndex]
                    : "";
                ResultValues[kv.Key] = StyleSchema.FormatDimension((int)kv.Value.Num.Value, unit);
            }
        };

        var cancelBtn = new Button
        {
            Text = "キャンセル",
            DialogResult = DialogResult.Cancel,
            Location = new Point(308, 232),
            Width = 84,
            Height = 28
        };

        AcceptButton = okBtn;
        CancelButton = cancelBtn;

        Controls.AddRange([quickGroup, sidesGroup, okBtn, cancelBtn]);
        DialogScaling.Apply(this);
    }
}
