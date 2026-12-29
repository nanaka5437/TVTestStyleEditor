using TVTestStyleEditor.Models;

namespace TVTestStyleEditor.UI;

public sealed class ProfileManagerDialog : Form
{
    private readonly AppConfig _config;
    private readonly ListView _listView;

    public bool Changed { get; private set; }

    public ProfileManagerDialog(AppConfig config)
    {
        _config = config;

        Text = "プロファイル管理（TVTest フォルダ登録）";
        Size = new Size(740, 440);
        MinimumSize = new Size(560, 340);
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;

        _listView = new ListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            MultiSelect = false,
            HideSelection = false
        };
        _listView.Columns.Add("表示名", 200);
        _listView.Columns.Add("TVTest.style.ini パス", 480);

        var rightPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            Width = 136,
            FlowDirection = FlowDirection.TopDown,
            Padding = new Padding(6)
        };

        var addFolderBtn = CreateButton("フォルダ追加...");
        addFolderBtn.Click += (_, _) => AddByFolder();

        var addFileBtn = CreateButton("ファイル追加...");
        addFileBtn.Click += (_, _) => AddByFile();

        var renameBtn = CreateButton("名前変更...");
        renameBtn.Click += (_, _) => RenameSelected();

        var upBtn = CreateButton("上へ");
        upBtn.Click += (_, _) => MoveSelected(-1);

        var downBtn = CreateButton("下へ");
        downBtn.Click += (_, _) => MoveSelected(1);

        var deleteBtn = CreateButton("削除");
        deleteBtn.Click += (_, _) => DeleteSelected();

        rightPanel.Controls.AddRange([addFolderBtn, addFileBtn, renameBtn, upBtn, downBtn, deleteBtn]);

        var bottomPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 44,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(8, 6, 8, 6)
        };

        var closeBtn = new Button
        {
            Text = "閉じる",
            DialogResult = DialogResult.OK,
            Width = 96,
            Height = 30
        };
        bottomPanel.Controls.Add(closeBtn);
        AcceptButton = closeBtn;
        CancelButton = closeBtn;

        Controls.Add(_listView);
        Controls.Add(rightPanel);
        Controls.Add(bottomPanel);
        DialogScaling.Apply(this);

        RefreshList();
    }

    private static Button CreateButton(string text) => new()
    {
        Text = text,
        Width = 118,
        Height = 30,
        Margin = new Padding(2, 4, 2, 4)
    };

    private void RefreshList(int selectIndex = -1)
    {
        _listView.BeginUpdate();
        _listView.Items.Clear();
        foreach (var p in _config.Profiles)
        {
            var item = new ListViewItem(p.Name);
            item.SubItems.Add(p.FilePath);
            _listView.Items.Add(item);
        }
        if (selectIndex >= 0 && selectIndex < _listView.Items.Count)
        {
            _listView.Items[selectIndex].Selected = true;
            _listView.Items[selectIndex].Focused = true;
        }
        _listView.EndUpdate();
    }

    private void AddByFolder()
    {
        using var dlg = new FolderBrowserDialog
        {
            Description = "TVTest.style.ini がある TVTest フォルダを選択してください",
            UseDescriptionForTitle = true
        };
        if (dlg.ShowDialog(this) != DialogResult.OK)
            return;

        var iniPath = Path.Combine(dlg.SelectedPath, "TVTest.style.ini");
        bool needsCreate = !File.Exists(iniPath);
        if (needsCreate)
        {
            var create = MessageBox.Show(
                this,
                $"選択したフォルダに TVTest.style.ini が見つかりません。\n新規テンプレートを作成して登録しますか？\n\n{iniPath}",
                "新規作成の確認",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);
            if (create != DialogResult.Yes)
                return;
        }

        if (_config.Profiles.Any(p => string.Equals(p.FilePath, iniPath, StringComparison.OrdinalIgnoreCase)))
        {
            MessageBox.Show(this, "このファイルはすでに登録されています。", "情報", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var dirName = new DirectoryInfo(dlg.SelectedPath).Name;
        var defaultName = string.IsNullOrEmpty(dirName) ? iniPath : dirName;
        var name = PromptInput("プロファイル名", "表示名を入力してください:", defaultName);
        if (string.IsNullOrWhiteSpace(name))
            return;

        if (needsCreate)
        {
            try
            {
                var doc = StyleIniDocument.CreateFromTemplate(StyleSchema.TemplateText, iniPath);
                doc.Save(iniPath, createBackup: false);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"TVTest.style.ini の作成に失敗しました。\n{ex.Message}", "エラー", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
        }

        _config.Profiles.Add(new ProfileEntry { Name = name.Trim(), FilePath = iniPath });
        _config.Save();
        Changed = true;
        RefreshList(_config.Profiles.Count - 1);
    }

    private void AddByFile()
    {
        using var dlg = new OpenFileDialog
        {
            Title = "TVTest.style.ini を選択",
            Filter = "TVTest Style INI (*.style.ini;*.ini)|*.style.ini;*.ini|すべてのファイル (*.*)|*.*"
        };
        if (dlg.ShowDialog(this) != DialogResult.OK)
            return;

        var dirName = Path.GetFileName(Path.GetDirectoryName(dlg.FileName));
        var defaultName = string.IsNullOrEmpty(dirName) ? Path.GetFileName(dlg.FileName) : dirName;
        AddProfile(defaultName, dlg.FileName);
    }

    private void AddProfile(string defaultName, string filePath)
    {
        if (_config.Profiles.Any(p => string.Equals(p.FilePath, filePath, StringComparison.OrdinalIgnoreCase)))
        {
            MessageBox.Show(this, "このファイルはすでに登録されています。", "情報", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var name = PromptInput("プロファイル名", "表示名を入力してください:", defaultName);
        if (string.IsNullOrWhiteSpace(name))
            return;

        _config.Profiles.Add(new ProfileEntry { Name = name.Trim(), FilePath = filePath });
        _config.Save();
        Changed = true;
        RefreshList(_config.Profiles.Count - 1);
    }

    private void RenameSelected()
    {
        if (_listView.SelectedIndices.Count == 0)
            return;

        int idx = _listView.SelectedIndices[0];
        var profile = _config.Profiles[idx];
        var name = PromptInput("名前変更", "新しい表示名を入力してください:", profile.Name);
        if (string.IsNullOrWhiteSpace(name))
            return;

        profile.Name = name.Trim();
        _config.Save();
        Changed = true;
        RefreshList(idx);
    }

    private void MoveSelected(int delta)
    {
        if (_listView.SelectedIndices.Count == 0)
            return;

        int idx = _listView.SelectedIndices[0];
        int next = idx + delta;
        if (next < 0 || next >= _config.Profiles.Count)
            return;

        (_config.Profiles[idx], _config.Profiles[next]) = (_config.Profiles[next], _config.Profiles[idx]);
        _config.Save();
        Changed = true;
        RefreshList(next);
    }

    private void DeleteSelected()
    {
        if (_listView.SelectedIndices.Count == 0)
            return;

        int idx = _listView.SelectedIndices[0];
        _config.Profiles.RemoveAt(idx);
        _config.Save();
        Changed = true;
        RefreshList(Math.Min(idx, _config.Profiles.Count - 1));
    }

    private string? PromptInput(string title, string prompt, string initialValue)
    {
        using var form = new Form
        {
            Text = title,
            ClientSize = new Size(404, 111),
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            StartPosition = FormStartPosition.CenterParent
        };

        var lbl = new Label { Text = prompt, Left = 12, Top = 12, Width = 380 };
        var tb = new TextBox { Text = initialValue, Left = 12, Top = 36, Width = 380 };
        var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Left = 228, Top = 72, Width = 78 };
        var cancel = new Button { Text = "キャンセル", DialogResult = DialogResult.Cancel, Left = 314, Top = 72, Width = 78 };

        form.Controls.AddRange([lbl, tb, ok, cancel]);
        form.AcceptButton = ok;
        form.CancelButton = cancel;
        DialogScaling.Apply(form);

        return form.ShowDialog(this) == DialogResult.OK ? tb.Text : null;
    }
}
