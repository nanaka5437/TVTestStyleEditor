using TVTestStyleEditor.Models;

namespace TVTestStyleEditor.UI;

public sealed class PresetManagerDialog : Form
{
    private readonly AppConfig _config;
    private readonly StyleIniDocument _currentDoc;
    private readonly ListBox _listBox;
    private readonly Label _descLabel;
    private readonly DataGridView _entriesGrid;
    private readonly Button _applyBtn;
    private readonly Button _deleteBtn;

    private List<StylePreset> _allPresets = [];

    public StylePreset? SelectedPresetToApply { get; private set; }

    public PresetManagerDialog(AppConfig config, StyleIniDocument currentDoc)
    {
        _config = config;
        _currentDoc = currentDoc;

        Text = "プリセット適用 / 管理";
        Size = new Size(800, 500);
        MinimumSize = new Size(640, 400);
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;

        var split = new SplitContainer
        {
            Dock = DockStyle.Fill,
            FixedPanel = FixedPanel.Panel1
        };
        Load += (_, _) =>
        {
            split.SplitterDistance = Math.Clamp(LogicalToDeviceUnits(260), split.Panel1MinSize, Math.Max(split.Panel1MinSize, split.Width - split.Panel2MinSize));
        };

        _listBox = new ListBox
        {
            Dock = DockStyle.Fill,
            IntegralHeight = false
        };
        _listBox.SelectedIndexChanged += (_, _) => ShowSelectedPreset();
        split.Panel1.Controls.Add(_listBox);

        var rightPanel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(8, 4, 8, 4) };
        _descLabel = new Label
        {
            Dock = DockStyle.Top,
            Height = 44,
            AutoEllipsis = true
        };

        _entriesGrid = new DataGridView
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
        };
        _entriesGrid.Columns.Add("Section", "セクション");
        _entriesGrid.Columns.Add("Key", "キー");
        _entriesGrid.Columns.Add("Value", "値");
        _entriesGrid.Columns[0].FillWeight = 20;
        _entriesGrid.Columns[1].FillWeight = 55;
        _entriesGrid.Columns[2].FillWeight = 25;

        rightPanel.Controls.Add(_entriesGrid);
        rightPanel.Controls.Add(_descLabel);
        split.Panel2.Controls.Add(rightPanel);

        var bottomPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 46,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(8, 6, 8, 6)
        };

        var closeBtn = new Button { Text = "閉じる", DialogResult = DialogResult.Cancel, Width = 86, Height = 30 };
        _applyBtn = new Button { Text = "このプリセットを適用", Width = 156, Height = 30 };
        _applyBtn.Click += (_, _) =>
        {
            if (_listBox.SelectedIndex >= 0 && _listBox.SelectedIndex < _allPresets.Count)
            {
                SelectedPresetToApply = _allPresets[_listBox.SelectedIndex];
                DialogResult = DialogResult.OK;
                Close();
            }
        };

        var saveCurrentBtn = new Button { Text = "現在の有効設定を保存...", Width = 166, Height = 30 };
        saveCurrentBtn.Click += (_, _) => SaveCurrentAsPreset();

        _deleteBtn = new Button { Text = "削除", Width = 76, Height = 30 };
        _deleteBtn.Click += (_, _) => DeleteSelectedCustomPreset();

        bottomPanel.Controls.AddRange([closeBtn, _applyBtn, saveCurrentBtn, _deleteBtn]);
        CancelButton = closeBtn;

        Controls.Add(split);
        Controls.Add(bottomPanel);
        DialogScaling.Apply(this);

        RefreshPresets(0);
    }

    private void RefreshPresets(int selectIndex)
    {
        _allPresets = [.. StylePreset.GetBuiltInPresets(), .. _config.CustomPresets];
        _listBox.Items.Clear();
        foreach (var p in _allPresets)
            _listBox.Items.Add(p.Name);

        if (_allPresets.Count > 0)
            _listBox.SelectedIndex = Math.Clamp(selectIndex, 0, _allPresets.Count - 1);
        else
            ShowSelectedPreset();
    }

    private void ShowSelectedPreset()
    {
        _entriesGrid.Rows.Clear();
        if (_listBox.SelectedIndex < 0 || _listBox.SelectedIndex >= _allPresets.Count)
        {
            _descLabel.Text = string.Empty;
            _applyBtn.Enabled = false;
            _deleteBtn.Enabled = false;
            return;
        }

        var preset = _allPresets[_listBox.SelectedIndex];
        _descLabel.Text = $"{preset.Description}\n（{preset.Entries.Count} 件の設定を有効化・適用します）";
        foreach (var e in preset.Entries)
            _entriesGrid.Rows.Add($"[{e.Section}]", e.Key, e.Value);

        _applyBtn.Enabled = preset.Entries.Count > 0;
        _deleteBtn.Enabled = !preset.IsBuiltIn;
    }

    private void SaveCurrentAsPreset()
    {
        var active = _currentDoc.EnumerateAllEntries()
            .Where(e => e.IsEnabled)
            .Select(e => new PresetEntry { Section = e.Section, Key = e.Key, Value = e.Value })
            .ToList();

        if (active.Count == 0)
        {
            MessageBox.Show(this, "現在有効（上書き中）の設定項目がありません。", "情報", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        using var form = new Form
        {
            Text = "プリセット保存",
            ClientSize = new Size(424, 161),
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            StartPosition = FormStartPosition.CenterParent
        };

        var nameLbl = new Label { Text = "プリセット名:", Left = 12, Top = 14, Width = 400 };
        var nameBox = new TextBox { Left = 12, Top = 36, Width = 400, Text = $"マイプリセット ({DateTime.Now:MM/dd})" };
        var descLbl = new Label { Text = "説明 (任意):", Left = 12, Top = 68, Width = 400 };
        var descBox = new TextBox { Left = 12, Top = 90, Width = 400, Text = $"{active.Count} 件の有効設定を保存" };
        var ok = new Button { Text = "保存", DialogResult = DialogResult.OK, Left = 244, Top = 126, Width = 80 };
        var cancel = new Button { Text = "キャンセル", DialogResult = DialogResult.Cancel, Left = 332, Top = 126, Width = 80 };

        form.Controls.AddRange([nameLbl, nameBox, descLbl, descBox, ok, cancel]);
        form.AcceptButton = ok;
        form.CancelButton = cancel;
        DialogScaling.Apply(form);

        if (form.ShowDialog(this) != DialogResult.OK || string.IsNullOrWhiteSpace(nameBox.Text))
            return;

        _config.CustomPresets.Add(new StylePreset
        {
            Name = nameBox.Text.Trim(),
            Description = descBox.Text.Trim(),
            IsBuiltIn = false,
            Entries = active
        });
        _config.Save();
        RefreshPresets(_allPresets.Count);
    }

    private void DeleteSelectedCustomPreset()
    {
        if (_listBox.SelectedIndex < 0 || _listBox.SelectedIndex >= _allPresets.Count)
            return;

        var preset = _allPresets[_listBox.SelectedIndex];
        if (preset.IsBuiltIn)
            return;

        _config.CustomPresets.Remove(preset);
        _config.Save();
        RefreshPresets(Math.Max(0, _listBox.SelectedIndex - 1));
    }
}
