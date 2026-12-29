using TVTestStyleEditor.Models;

namespace TVTestStyleEditor.UI;

public sealed class DiffSyncDialog : Form
{
    private readonly AppConfig _config;
    private readonly string? _protectedPath;
    private readonly ComboBox _leftCombo;
    private readonly ComboBox _rightCombo;
    private readonly CheckBox _onlyDiffCheck;
    private readonly DataGridView _grid;
    private readonly Label _summaryLabel;

    private StyleIniDocument? _leftDoc;
    private StyleIniDocument? _rightDoc;

    public HashSet<string> ModifiedFilePaths { get; } = new(StringComparer.OrdinalIgnoreCase);

    private sealed class DiffRow
    {
        public bool Selected { get; set; }
        public required string Section { get; init; }
        public required string Key { get; init; }
        public required IniEntryState Left { get; init; }
        public required IniEntryState Right { get; init; }
        public required string Status { get; init; }
    }

    private List<DiffRow> _rows = [];

    public DiffSyncDialog(AppConfig config, string? initialLeftPath = null, string? protectedPath = null)
    {
        _config = config;
        _protectedPath = protectedPath is null ? null : Path.GetFullPath(protectedPath);

        Text = "2つの TVTest.style.ini を比較・同期";
        Size = new Size(1020, 620);
        MinimumSize = new Size(760, 440);
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;

        var topPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 3,
            RowCount = 3,
            Padding = new Padding(10, 8, 10, 4)
        };
        topPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 80));
        topPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        topPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 96));

        _leftCombo = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDown };
        _rightCombo = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDown };

        foreach (var p in _config.Profiles)
        {
            _leftCombo.Items.Add(p.FilePath);
            _rightCombo.Items.Add(p.FilePath);
        }

        if (!string.IsNullOrEmpty(initialLeftPath))
            _leftCombo.Text = initialLeftPath;
        else if (_config.Profiles.Count > 0)
            _leftCombo.Text = _config.Profiles[0].FilePath;

        if (_config.Profiles.Count > 1)
        {
            var other = _config.Profiles.FirstOrDefault(p =>
                !string.Equals(p.FilePath, _leftCombo.Text, StringComparison.OrdinalIgnoreCase));
            if (other is not null)
                _rightCombo.Text = other.FilePath;
        }

        var leftBrowse = new Button { Text = "参照...", Dock = DockStyle.Fill };
        leftBrowse.Click += (_, _) => BrowseForCombo(_leftCombo);

        var rightBrowse = new Button { Text = "参照...", Dock = DockStyle.Fill };
        rightBrowse.Click += (_, _) => BrowseForCombo(_rightCombo);

        _onlyDiffCheck = new CheckBox
        {
            Text = "差分がある項目のみ表示（有効化状態または値が異なる項目）",
            Checked = true,
            AutoSize = true,
            Anchor = AnchorStyles.Left
        };
        _onlyDiffCheck.CheckedChanged += (_, _) => CompareFiles();

        var compareBtn = new Button { Text = "比較実行", Dock = DockStyle.Fill };
        compareBtn.Click += (_, _) => CompareFiles();

        topPanel.Controls.Add(new Label { Text = "左ファイル:", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
        topPanel.Controls.Add(_leftCombo, 1, 0);
        topPanel.Controls.Add(leftBrowse, 2, 0);

        topPanel.Controls.Add(new Label { Text = "右ファイル:", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 1);
        topPanel.Controls.Add(_rightCombo, 1, 1);
        topPanel.Controls.Add(rightBrowse, 2, 1);

        topPanel.Controls.Add(_onlyDiffCheck, 1, 2);
        topPanel.Controls.Add(compareBtn, 2, 2);

        _grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
        };

        _grid.Columns.Add(new DataGridViewCheckBoxColumn { Name = "Select", HeaderText = "選択", FillWeight = 8 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Section", HeaderText = "セクション", ReadOnly = true, FillWeight = 12 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Key", HeaderText = "キー", ReadOnly = true, FillWeight = 32 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "LeftVal", HeaderText = "左 (状態 / 値)", ReadOnly = true, FillWeight = 18 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "RightVal", HeaderText = "右 (状態 / 値)", ReadOnly = true, FillWeight = 18 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Status", HeaderText = "差分", ReadOnly = true, FillWeight = 12 });

        var bottomPanel = new Panel { Dock = DockStyle.Bottom, Height = 52, Padding = new Padding(10, 8, 10, 8) };

        _summaryLabel = new Label
        {
            Dock = DockStyle.Fill,
            AutoEllipsis = true,
            TextAlign = ContentAlignment.MiddleLeft,
            Text = "2つのファイルを選択して「比較実行」を押してください。"
        };

        _leftCombo.TextChanged += (_, _) => InvalidateComparison();
        _rightCombo.TextChanged += (_, _) => InvalidateComparison();

        var actions = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            AutoSize = true,
            // A docked auto-sizing panel would otherwise wrap and hide the copy buttons
            WrapContents = false,
            FlowDirection = FlowDirection.LeftToRight
        };

        var selectAllBtn = new Button { Text = "全選択", Width = 72, Height = 30 };
        selectAllBtn.Click += (_, _) => SetAllSelection(true);

        var clearAllBtn = new Button { Text = "全解除", Width = 72, Height = 30 };
        clearAllBtn.Click += (_, _) => SetAllSelection(false);

        var copyLtoR = new Button { Text = "選択を 左 → 右 へコピー", Width = 170, Height = 30 };
        copyLtoR.Click += (_, _) => CopySelected(leftToRight: true);

        var copyRtoL = new Button { Text = "選択を 右 → 左 へコピー", Width = 170, Height = 30 };
        copyRtoL.Click += (_, _) => CopySelected(leftToRight: false);

        var closeBtn = new Button { Text = "閉じる", DialogResult = DialogResult.OK, Width = 80, Height = 30 };

        actions.Controls.AddRange([selectAllBtn, clearAllBtn, copyLtoR, copyRtoL, closeBtn]);
        bottomPanel.Controls.Add(_summaryLabel);
        bottomPanel.Controls.Add(actions);

        CancelButton = closeBtn;

        Controls.Add(_grid);
        Controls.Add(topPanel);
        Controls.Add(bottomPanel);
        DialogScaling.Apply(this);

        Shown += (_, _) =>
        {
            if (File.Exists(_leftCombo.Text) && File.Exists(_rightCombo.Text))
                CompareFiles();
        };
    }

    private void BrowseForCombo(ComboBox combo)
    {
        using var dlg = new OpenFileDialog
        {
            Title = "TVTest.style.ini を選択",
            Filter = "TVTest Style INI (*.style.ini;*.ini)|*.style.ini;*.ini|すべてのファイル (*.*)|*.*"
        };
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            combo.Text = dlg.FileName;
            if (File.Exists(_leftCombo.Text) && File.Exists(_rightCombo.Text))
                CompareFiles();
        }
    }

    private void InvalidateComparison()
    {
        _leftDoc = null;
        _rightDoc = null;
        _rows.Clear();
        _grid.Rows.Clear();
        _summaryLabel.Text = "2つのファイルを選択して「比較実行」を押してください。";
    }

    private void CompareFiles()
    {
        InvalidateComparison();
        var leftPath = _leftCombo.Text.Trim();
        var rightPath = _rightCombo.Text.Trim();

        if (!File.Exists(leftPath) || !File.Exists(rightPath))
        {
            MessageBox.Show(this, "左右両方の有効なファイルを指定してください。", "エラー", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        try
        {
            var leftDoc = StyleIniDocument.Load(Path.GetFullPath(leftPath));
            var rightDoc = StyleIniDocument.Load(Path.GetFullPath(rightPath));
            _leftDoc = leftDoc;
            _rightDoc = rightDoc;
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"ファイルの読み込みに失敗しました。\n{ex.Message}", "エラー", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        var keys = new List<(string Section, string Key)>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void AddKey(string s, string k)
        {
            if (seen.Add($"{s}|{k}"))
                keys.Add((s, k));
        }

        foreach (var def in StyleSchema.Definitions)
            AddKey(def.Section, def.Key);
        foreach (var e in _leftDoc.EnumerateAllEntries())
            AddKey(e.Section, e.Key);
        foreach (var e in _rightDoc.EnumerateAllEntries())
            AddKey(e.Section, e.Key);

        _rows = [];
        foreach (var (section, key) in keys)
        {
            var leftState = _leftDoc.GetEntry(section, key);
            var rightState = _rightDoc.GetEntry(section, key);

            string status;
            bool isDiff;

            if (leftState.IsEnabled && !rightState.IsEnabled)
            {
                status = "左のみ有効";
                isDiff = true;
            }
            else if (!leftState.IsEnabled && rightState.IsEnabled)
            {
                status = "右のみ有効";
                isDiff = true;
            }
            else if (leftState.IsEnabled && rightState.IsEnabled)
            {
                if (!string.Equals(leftState.Value, rightState.Value, StringComparison.Ordinal))
                {
                    status = "値が異なる";
                    isDiff = true;
                }
                else
                {
                    status = "一致 (有効)";
                    isDiff = false;
                }
            }
            else
            {
                status = "一致 (デフォルト)";
                isDiff = false;
            }

            if (_onlyDiffCheck.Checked && !isDiff)
                continue;

            _rows.Add(new DiffRow
            {
                Selected = isDiff,
                Section = section,
                Key = key,
                Left = leftState,
                Right = rightState,
                Status = status
            });
        }

        _grid.Rows.Clear();
        foreach (var r in _rows)
        {
            int rowIdx = _grid.Rows.Add(
                r.Selected,
                $"[{r.Section}]",
                r.Key,
                FormatState(r.Left),
                FormatState(r.Right),
                r.Status);
            _grid.Rows[rowIdx].Tag = r;
        }

        _summaryLabel.Text = $"表示項目: {_rows.Count} 件";
    }

    private static string FormatState(IniEntryState state)
    {
        if (state.IsEnabled)
            return $"有効: {state.Value}";
        if (state.IsPresent)
            return $"(デフォルト: {state.Value})";
        return "(未記載)";
    }

    private void SetAllSelection(bool selected)
    {
        _grid.EndEdit();
        foreach (DataGridViewRow row in _grid.Rows)
            row.Cells[0].Value = selected;
    }

    private void CopySelected(bool leftToRight)
    {
        if (_leftDoc is null || _rightDoc is null)
            return;

        _grid.EndEdit();
        var targetDoc = leftToRight ? _rightDoc : _leftDoc;
        var targetPath = targetDoc.FilePath!;

        if (string.Equals(Path.GetFullPath(targetPath), _protectedPath, StringComparison.OrdinalIgnoreCase))
        {
            MessageBox.Show(this, "保存されていない変更があるため、現在のファイルには同期できません。エディターで保存してから再試行してください。", "同期の中断", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var selectedItems = new List<DiffRow>();
        foreach (DataGridViewRow gridRow in _grid.Rows)
        {
            if (gridRow.Cells[0].Value is true && gridRow.Tag is DiffRow item)
                selectedItems.Add(item);
        }

        if (selectedItems.Count == 0)
        {
            MessageBox.Show(this, "コピーする項目を選択してください。", "情報", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var dirLabel = leftToRight ? "左 → 右" : "右 → 左";
        var confirm = MessageBox.Show(
            this,
            $"{selectedItems.Count} 件の設定を {dirLabel} へコピーして保存しますか？\n\n保存先: {targetPath}",
            "同期の確認",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question);

        if (confirm != DialogResult.Yes)
            return;

        try
        {
            foreach (var item in selectedItems)
            {
                var srcState = leftToRight ? item.Left : item.Right;
                var def = StyleSchema.Find(item.Section, item.Key);
                var valueToWrite = srcState.IsPresent
                    ? srcState.Value
                    : (def?.DefaultRawValue ?? string.Empty);

                targetDoc.SetEntry(
                    item.Section,
                    item.Key,
                    enabled: srcState.IsEnabled,
                    value: valueToWrite,
                    commentAbove: def?.Description);
            }

            targetDoc.Save(targetPath, _config.CreateBackupOnSave);
            ModifiedFilePaths.Add(targetPath);
            CompareFiles();
            MessageBox.Show(this, $"{selectedItems.Count} 件を同期して保存しました。", "完了", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            // Reload files so in-memory documents don't retain unsaved mutations on failure
            CompareFiles();
            MessageBox.Show(this, $"保存に失敗しました。\n{ex.Message}", "エラー", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
