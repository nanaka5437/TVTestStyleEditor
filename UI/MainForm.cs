using System.Reflection;
using TVTestStyleEditor.Models;

namespace TVTestStyleEditor.UI;

public sealed class MainForm : Form
{
    private const string AllCategoryTag = "__ALL__";
    private const string CustomCategoryTag = "__CUSTOM__";

    private const int ColEnabled = 0;
    private const int ColCategory = 1;
    private const int ColKey = 2;
    private const int ColValue = 3;
    private const int ColUnit = 4;
    private const int ColDefault = 5;
    private const int ColReset = 6;

    private readonly AppConfig _config;
    private readonly UndoManager _undoManager = new();
    private StyleIniDocument _doc;
    private TVTestColorScheme _companionColors = TVTestColorScheme.CreateDefault();
    private bool _suppressEvents;

    private readonly ToolStripComboBox _profileCombo;
    private readonly ToolStripButton _undoToolButton;
    private readonly ToolStripButton _redoToolButton;
    private readonly ToolStripButton _previewToggleButton;
    private readonly TextBox _searchBox;
    private readonly CheckBox _onlyEnabledCheck;
    private readonly TreeView _categoryTree;
    private readonly SplitContainer _designerSplit;
    private readonly PreviewCanvas _previewCanvas;
    private readonly ComboBox _sceneCombo;
    private readonly ComboBox _zoomCombo;
    private readonly CheckBox _useCompanionColorsCheck;
    private readonly DataGridView _grid;
    private readonly Label _categoryHeaderLabel;
    private readonly Label _descriptionLabel;
    private readonly ToolStripStatusLabel _statusFileLabel;
    private readonly ToolStripStatusLabel _statusCountLabel;
    private readonly ToolStripStatusLabel _statusEncodingLabel;

    private readonly Font _boldCellFont;
    private readonly Font _regularCellFont;
    private readonly Font _headerFont;
    private ContextMenuStrip? _gridContextMenu;

    private ToolStripMenuItem _undoMenuItem = null!;
    private ToolStripMenuItem _redoMenuItem = null!;
    private ToolStripMenuItem _themeSystemItem = null!;
    private ToolStripMenuItem _themeDarkItem = null!;
    private ToolStripMenuItem _themeLightItem = null!;
    private ToolStripMenuItem _backupMenuItem = null!;
    private ToolStripMenuItem _previewMenuItem = null!;

    private string _selectedCategory = "メインウィンドウ";
    private DesignElement? _selectedDesignElement;
    private List<StyleFieldDefinition> _visibleFields = [];

    public MainForm(AppConfig config, string? initialFile)
    {
        _config = config;
        _doc = StyleIniDocument.CreateFromTemplate(StyleSchema.TemplateText);

        Text = "TVTest Style Editor";
        Size = new Size(1420, 820);
        MinimumSize = new Size(960, 580);
        StartPosition = FormStartPosition.CenterScreen;
        AllowDrop = true;
        KeyPreview = true;

        _regularCellFont = new Font(Font, FontStyle.Regular);
        _boldCellFont = new Font(Font, FontStyle.Bold);
        _headerFont = new Font(Font.FontFamily, 10.5f, FontStyle.Bold);

        var menuStrip = BuildMenuStrip();
        var toolStrip = BuildToolStrip(out _profileCombo, out _undoToolButton, out _redoToolButton, out _previewToggleButton);

        // Search & filter bar
        var filterPanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 36,
            Padding = new Padding(8, 5, 8, 5)
        };

        var searchLabel = new Label
        {
            Text = "検索:",
            AutoSize = true,
            Location = new Point(8, 9)
        };

        _searchBox = new TextBox
        {
            Location = new Point(48, 6),
            Width = 300,
            PlaceholderText = "キー名・説明・カテゴリで絞り込み..."
        };
        _searchBox.TextChanged += (_, _) =>
        {
            _selectedDesignElement = null;
            RebuildGridRows();
        };

        _onlyEnabledCheck = new CheckBox
        {
            Text = "有効（上書き中）のみ表示",
            AutoSize = true,
            Location = new Point(362, 8)
        };
        _onlyEnabledCheck.CheckedChanged += (_, _) => RebuildGridRows();

        filterPanel.Controls.AddRange([searchLabel, _searchBox, _onlyEnabledCheck]);

        // Outer SplitContainer: Left Tree | Right (Preview + Property Grid)
        var outerSplit = new SplitContainer
        {
            Dock = DockStyle.Fill,
            FixedPanel = FixedPanel.Panel1
        };

        _categoryTree = new TreeView
        {
            Dock = DockStyle.Fill,
            HideSelection = false,
            FullRowSelect = true,
            ShowLines = false,
            ShowPlusMinus = false,
            ItemHeight = 24
        };
        _categoryTree.AfterSelect += (_, e) =>
        {
            if (_suppressEvents || e.Node?.Tag is not string tag)
                return;
            _selectedCategory = tag;
            _selectedDesignElement = null;
            RebuildGridRows();
            if (tag is not AllCategoryTag and not CustomCategoryTag)
                _previewCanvas?.HighlightByCategory(tag);
        };
        outerSplit.Panel1.Controls.Add(_categoryTree);

        // Inner SplitContainer: Center PreviewCanvas | Right Property DataGridView
        _designerSplit = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Orientation = Orientation.Vertical
        };

        // Preview pane
        var previewHost = new Panel { Dock = DockStyle.Fill };
        var previewBar = BuildPreviewToolbar(out _sceneCombo, out _zoomCombo, out _useCompanionColorsCheck);

        _previewCanvas = new PreviewCanvas(_doc)
        {
            Dock = DockStyle.Fill
        };
        _previewCanvas.ElementSelected += OnPreviewElementSelected;
        _previewCanvas.SceneChanged += (_, scene) =>
        {
            _suppressEvents = true;
            _sceneCombo.SelectedIndex = (int)scene;
            _suppressEvents = false;
        };
        _previewCanvas.ZoomChanged += (_, zoom) =>
        {
            _suppressEvents = true;
            var label = $"{zoom}%";
            int idx = _zoomCombo.FindStringExact(label);
            if (idx >= 0)
                _zoomCombo.SelectedIndex = idx;
            else
                _zoomCombo.Text = label;
            _suppressEvents = false;
        };
        _previewCanvas.LiveValueUpdated += (_, _) =>
        {
            UpdateStatusBar();
        };
        _previewCanvas.DragEditCommitted += (_, action) =>
        {
            _undoManager.Record(action.Description, action.Before, action.After);
            RebuildGridRows();
            UpdateCategoryTreeCountsInPlace();
            UpdateStatusBar();
            UpdateUndoRedoUi();
        };

        previewHost.Controls.Add(_previewCanvas);
        previewHost.Controls.Add(previewBar);
        _designerSplit.Panel1.Controls.Add(previewHost);

        // Right property grid pane
        var rightContainer = new Panel { Dock = DockStyle.Fill };
        _categoryHeaderLabel = new Label
        {
            Dock = DockStyle.Top,
            Height = 30,
            Padding = new Padding(10, 6, 10, 0),
            Font = _headerFont
        };

        _grid = BuildEditorGrid();

        var descPanel = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 54,
            Padding = new Padding(10, 6, 10, 6),
            BorderStyle = BorderStyle.FixedSingle
        };
        _descriptionLabel = new Label
        {
            Dock = DockStyle.Fill,
            AutoEllipsis = true,
            Text = "プレビューのパーツをクリックするか、右の一覧から項目を選択してください。"
        };
        descPanel.Controls.Add(_descriptionLabel);

        rightContainer.Controls.Add(_grid);
        rightContainer.Controls.Add(_categoryHeaderLabel);
        rightContainer.Controls.Add(descPanel);
        _designerSplit.Panel2.Controls.Add(rightContainer);

        outerSplit.Panel2.Controls.Add(_designerSplit);

        // StatusStrip
        var statusStrip = new StatusStrip();
        _statusFileLabel = new ToolStripStatusLabel { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
        _statusCountLabel = new ToolStripStatusLabel { BorderSides = ToolStripStatusLabelBorderSides.Left };
        _statusEncodingLabel = new ToolStripStatusLabel { BorderSides = ToolStripStatusLabelBorderSides.Left };
        statusStrip.Items.AddRange([_statusFileLabel, _statusCountLabel, _statusEncodingLabel]);

        Controls.Add(outerSplit);
        Controls.Add(filterPanel);
        Controls.Add(toolStrip);
        Controls.Add(menuStrip);
        Controls.Add(statusStrip);
        MainMenuStrip = menuStrip;

        Load += (_, _) =>
        {
            int outerMin1 = Math.Min(170, Math.Max(25, outerSplit.Width / 4));
            outerSplit.Panel1MinSize = outerMin1;
            outerSplit.SplitterDistance = Math.Clamp(220, outerMin1, Math.Max(outerMin1, outerSplit.Width - 200));

            int innerMin1 = Math.Min(260, Math.Max(25, _designerSplit.Width / 3));
            int innerMin2 = Math.Min(300, Math.Max(25, _designerSplit.Width / 3));
            _designerSplit.Panel1MinSize = innerMin1;
            _designerSplit.Panel2MinSize = innerMin2;
            int maxDist = Math.Max(innerMin1, _designerSplit.Width - innerMin2);
            _designerSplit.SplitterDistance = Math.Clamp(_designerSplit.Width * 52 / 100, innerMin1, maxDist);
        };

        DragEnter += (_, e) =>
        {
            if (e.Data?.GetDataPresent(DataFormats.FileDrop) == true)
                e.Effect = DragDropEffects.Copy;
        };
        DragDrop += OnDragDropFile;
        FormClosing += OnFormClosingCheck;

        RefreshProfileCombo();

        var toOpen = initialFile
            ?? (!string.IsNullOrEmpty(_config.LastOpenedPath) && File.Exists(_config.LastOpenedPath)
                ? _config.LastOpenedPath
                : _config.Profiles.FirstOrDefault(p => File.Exists(p.FilePath))?.FilePath);

        if (string.IsNullOrEmpty(toOpen) || !File.Exists(toOpen) || !OpenFile(toOpen, promptIfDirty: false))
        {
            // Nothing was opened: show the blank template instead of an empty window
            RefreshCategoryTree();
            RebuildGridRows();
            UpdateStatusBar();
            _previewCanvas.SetDocument(_doc, _companionColors);
        }
    }

    private FlowLayoutPanel BuildPreviewToolbar(out ComboBox sceneCombo, out ComboBox zoomCombo, out CheckBox useCompanionColorsCheck)
    {
        var bar = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 36,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Padding = new Padding(6, 5, 6, 2)
        };

        var sceneLabel = new Label { Text = "シーン:", AutoSize = true, Margin = new Padding(2, 5, 2, 0) };
        sceneCombo = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = 136,
            Margin = new Padding(0, 1, 6, 0)
        };
        sceneCombo.Items.AddRange(["メインウィンドウ", "パネル", "OSD", "EPG 番組表", "ホーム/チャンネル選択"]);
        sceneCombo.SelectedIndex = 0;
        var sceneRef = sceneCombo;
        sceneRef.SelectedIndexChanged += (_, _) =>
        {
            if (_suppressEvents || sceneRef.SelectedIndex < 0)
                return;
            _selectedDesignElement = null;
            _previewCanvas.Scene = (PreviewScene)sceneRef.SelectedIndex;
            RebuildGridRows();
        };

        var dpiLabel = new Label { Text = "DPI:", AutoSize = true, Margin = new Padding(2, 5, 2, 0) };
        var dpiCombo = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = 96,
            Margin = new Padding(0, 1, 6, 0)
        };
        dpiCombo.Items.AddRange(["100% (96)", "125% (120)", "150% (144)", "200% (192)"]);
        dpiCombo.SelectedIndex = 0;
        dpiCombo.SelectedIndexChanged += (_, _) =>
        {
            int[] dpis = [96, 120, 144, 192];
            if (dpiCombo.SelectedIndex >= 0 && dpiCombo.SelectedIndex < dpis.Length)
                _previewCanvas.PreviewDpi = dpis[dpiCombo.SelectedIndex];
        };

        var zoomLabel = new Label { Text = "ズーム:", AutoSize = true, Margin = new Padding(2, 5, 2, 0) };
        zoomCombo = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = 68,
            Margin = new Padding(0, 1, 6, 0)
        };
        zoomCombo.Items.AddRange(["100%", "125%", "150%", "175%", "200%", "225%", "250%", "275%", "300%"]);
        zoomCombo.SelectedIndex = 0;
        var zoomRef = zoomCombo;
        zoomRef.SelectedIndexChanged += (_, _) =>
        {
            if (_suppressEvents || zoomRef.SelectedItem is not string s)
                return;
            if (int.TryParse(s.TrimEnd('%'), out int z))
                _previewCanvas.ZoomPercent = z;
        };

        var sideBarCheck = new CheckBox { Text = "サイドバー", Checked = true, AutoSize = true, Margin = new Padding(2, 4, 4, 0) };
        sideBarCheck.CheckedChanged += (_, _) => _previewCanvas.ShowSideBar = sideBarCheck.Checked;

        var notifyCheck = new CheckBox { Text = "通知バー", Checked = true, AutoSize = true, Margin = new Padding(2, 4, 4, 0) };
        notifyCheck.CheckedChanged += (_, _) => _previewCanvas.ShowNotificationBar = notifyCheck.Checked;

        var boxModelCheck = new CheckBox { Text = "余白", Checked = true, AutoSize = true, Margin = new Padding(2, 4, 4, 0) };
        boxModelCheck.CheckedChanged += (_, _) => _previewCanvas.ShowBoxModel = boxModelCheck.Checked;

        useCompanionColorsCheck = new CheckBox { Text = "配色", Checked = true, AutoSize = true, Margin = new Padding(2, 4, 4, 0) };
        var colorCheckRef = useCompanionColorsCheck;
        colorCheckRef.CheckedChanged += (_, _) => ApplyPreviewColors();

        var clearSelBtn = new Button { Text = "解除", AutoSize = true, Height = 24, Margin = new Padding(2, 0, 0, 0) };
        clearSelBtn.Click += (_, _) =>
        {
            _selectedDesignElement = null;
            _previewCanvas.SelectElementById(null);
            RebuildGridRows();
        };

        bar.Controls.AddRange([sceneLabel, sceneCombo, dpiLabel, dpiCombo, zoomLabel, zoomCombo, sideBarCheck, notifyCheck, boxModelCheck, useCompanionColorsCheck, clearSelBtn]);
        return bar;
    }

    private void OnPreviewElementSelected(object? sender, DesignElement? element)
    {
        _selectedDesignElement = element;
        if (element is not null)
        {
            _selectedCategory = element.Category;
            SelectCategoryNodeQuietly(element.Category);
        }
        RebuildGridRows();
    }

    private void SelectCategoryNodeQuietly(string category)
    {
        _suppressEvents = true;
        foreach (TreeNode node in _categoryTree.Nodes)
        {
            if (node.Tag is string tag && string.Equals(tag, category, StringComparison.OrdinalIgnoreCase))
            {
                _categoryTree.SelectedNode = node;
                break;
            }
        }
        _suppressEvents = false;
    }

    private void ApplyPreviewColors()
    {
        var scheme = _useCompanionColorsCheck.Checked
            ? _companionColors
            : TVTestColorScheme.CreateDefault();
        _previewCanvas.SetColorScheme(scheme);
    }

    private void SetPreviewVisible(bool visible)
    {
        _designerSplit.Panel1Collapsed = !visible;
        _previewToggleButton.Checked = visible;
        _previewMenuItem.Checked = visible;
    }

    private DataGridView BuildEditorGrid()
    {
        var grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            RowHeadersVisible = false,
            MultiSelect = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            EditMode = DataGridViewEditMode.EditOnEnter,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            ShowCellToolTips = true
        };
        grid.RowTemplate.Height = 28;

        typeof(DataGridView)
            .GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic)
            ?.SetValue(grid, true);

        grid.Columns.Add(new DataGridViewCheckBoxColumn
        {
            Name = "Enabled",
            HeaderText = "有効",
            AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
            Width = 44,
            SortMode = DataGridViewColumnSortMode.NotSortable
        });
        grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "Category",
            HeaderText = "カテゴリ",
            ReadOnly = true,
            FillWeight = 16,
            SortMode = DataGridViewColumnSortMode.NotSortable
        });
        grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "Key",
            HeaderText = "キー",
            ReadOnly = true,
            FillWeight = 36,
            SortMode = DataGridViewColumnSortMode.NotSortable
        });
        grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "Value",
            HeaderText = "値",
            FillWeight = 20,
            SortMode = DataGridViewColumnSortMode.NotSortable
        });
        grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "Unit",
            HeaderText = "単位",
            FillWeight = 16,
            SortMode = DataGridViewColumnSortMode.NotSortable
        });
        grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "Default",
            HeaderText = "既定",
            ReadOnly = true,
            FillWeight = 10,
            SortMode = DataGridViewColumnSortMode.NotSortable
        });
        grid.Columns.Add(new DataGridViewButtonColumn
        {
            Name = "Reset",
            HeaderText = "",
            Text = "戻す",
            UseColumnTextForButtonValue = true,
            AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
            Width = 50,
            SortMode = DataGridViewColumnSortMode.NotSortable
        });

        grid.CurrentCellDirtyStateChanged += (_, _) =>
        {
            if (grid.IsCurrentCellDirty &&
                grid.CurrentCell is DataGridViewCheckBoxCell or DataGridViewComboBoxCell)
            {
                grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
            }
        };

        grid.CellValueChanged += OnGridCellValueChanged;
        grid.CellContentClick += OnGridCellContentClick;
        grid.SelectionChanged += OnGridSelectionChanged;
        grid.DataError += (_, e) => { e.ThrowException = false; };

        var ctxMenu = new ContextMenuStrip();
        var bulkMarginsItem = new ToolStripMenuItem("4方向 (left/top/right/bottom) を一括設定...", null, (_, _) => OpenBulkMarginsForSelectedRow());
        var resetRowItem = new ToolStripMenuItem("この項目をデフォルトに戻す", null, (_, _) => ResetSelectedRow());
        var copyKeyItem = new ToolStripMenuItem("キー名をコピー", null, (_, _) => CopySelectedKeyName());
        ctxMenu.Items.AddRange([bulkMarginsItem, resetRowItem, new ToolStripSeparator(), copyKeyItem]);
        ctxMenu.Opening += (_, e) =>
        {
            if (grid.CurrentRow is null || grid.CurrentRow.Index < 0 || grid.CurrentRow.Index >= _visibleFields.Count)
            {
                e.Cancel = true;
                return;
            }
            var field = _visibleFields[grid.CurrentRow.Index];
            bulkMarginsItem.Enabled = TryGetFourSidePrefix(field.Key, out string _);
        };
        _gridContextMenu = ctxMenu;
        grid.ContextMenuStrip = ctxMenu;
        grid.CellMouseDown += (_, e) =>
        {
            if (e.Button == MouseButtons.Right && e.RowIndex >= 0 && e.RowIndex < grid.Rows.Count)
                grid.CurrentCell = grid.Rows[e.RowIndex].Cells[Math.Max(0, e.ColumnIndex)];
        };

        return grid;
    }

    private MenuStrip BuildMenuStrip()
    {
        var menu = new MenuStrip();

        var fileMenu = new ToolStripMenuItem("ファイル(&F)");
        var openItem = new ToolStripMenuItem("開く(&O)...", null, (_, _) => OpenFileWithDialog()) { ShortcutKeys = Keys.Control | Keys.O };
        var openFolderItem = new ToolStripMenuItem("TVTest フォルダから開く(&D)...", null, (_, _) => OpenFromFolderDialog());
        var newFromTemplateItem = new ToolStripMenuItem("テンプレートから新規作成(&N)", null, (_, _) => NewFromTemplate());
        var saveItem = new ToolStripMenuItem("上書き保存(&S)", null, (_, _) => SaveCurrentFile()) { ShortcutKeys = Keys.Control | Keys.S };
        var saveAsItem = new ToolStripMenuItem("名前を付けて保存(&A)...", null, (_, _) => SaveFileAs());
        var reloadItem = new ToolStripMenuItem("再読み込み(&R)", null, (_, _) => ReloadCurrentFile()) { ShortcutKeys = Keys.F5 };
        var previewDiffItem = new ToolStripMenuItem("未保存の変更差分を確認(&P)...", null, (_, _) => ShowUnsavedDiff());
        var restoreBakItem = new ToolStripMenuItem("バックアップ (.bak) から復元(&B)...", null, (_, _) => RestoreFromBackup());
        var launchTvTestItem = new ToolStripMenuItem("保存して TVTest を起動/再起動(&T)", null, (_, _) => SaveAndRestartTvTest()) { ShortcutKeys = Keys.Control | Keys.Shift | Keys.R };
        var exitItem = new ToolStripMenuItem("終了(&X)", null, (_, _) => Close());

        fileMenu.DropDownItems.AddRange([
            openItem, openFolderItem, newFromTemplateItem,
            new ToolStripSeparator(),
            saveItem, saveAsItem, reloadItem, previewDiffItem, restoreBakItem,
            new ToolStripSeparator(),
            launchTvTestItem,
            new ToolStripSeparator(),
            exitItem
        ]);

        var editMenu = new ToolStripMenuItem("編集(&E)");
        _undoMenuItem = new ToolStripMenuItem("元に戻す(&U)", null, (_, _) => PerformUndo()) { ShortcutKeys = Keys.Control | Keys.Z, Enabled = false };
        _redoMenuItem = new ToolStripMenuItem("やり直し(&R)", null, (_, _) => PerformRedo()) { ShortcutKeys = Keys.Control | Keys.Y, Enabled = false };
        editMenu.DropDownItems.AddRange([_undoMenuItem, _redoMenuItem]);

        var profileMenu = new ToolStripMenuItem("プロファイル(&P)");
        var registerCurrentItem = new ToolStripMenuItem("現在のファイルをプロファイル登録(&A)", null, (_, _) => RegisterCurrentFileAsProfile());
        var manageProfilesItem = new ToolStripMenuItem("プロファイル管理(&M)...", null, (_, _) => OpenProfileManager());
        var diffSyncItem = new ToolStripMenuItem("2つのファイルを比較・同期(&C)...", null, (_, _) => OpenDiffSyncDialog());
        var presetsItem = new ToolStripMenuItem("プリセット適用 / 管理(&S)...", null, (_, _) => OpenPresetManager());

        profileMenu.DropDownItems.AddRange([
            registerCurrentItem, manageProfilesItem,
            new ToolStripSeparator(),
            diffSyncItem, presetsItem
        ]);

        var viewMenu = new ToolStripMenuItem("表示・設定(&V)");
        _previewMenuItem = new ToolStripMenuItem("ライブプレビューを表示(&L)")
        {
            Checked = true,
            CheckOnClick = true
        };
        _previewMenuItem.CheckedChanged += (_, _) => SetPreviewVisible(_previewMenuItem.Checked);

        var themeMenu = new ToolStripMenuItem("配色テーマ(&T)");
        _themeSystemItem = new ToolStripMenuItem("OS設定に追従", null, (_, _) => SetThemeMode("System"));
        _themeDarkItem = new ToolStripMenuItem("ダークモード", null, (_, _) => SetThemeMode("Dark"));
        _themeLightItem = new ToolStripMenuItem("ライトモード", null, (_, _) => SetThemeMode("Light"));
        themeMenu.DropDownItems.AddRange([_themeSystemItem, _themeDarkItem, _themeLightItem]);
        UpdateThemeMenuChecks();

        _backupMenuItem = new ToolStripMenuItem("保存時に .bak バックアップを作成(&B)")
        {
            Checked = _config.CreateBackupOnSave,
            CheckOnClick = true
        };
        _backupMenuItem.CheckedChanged += (_, _) =>
        {
            _config.CreateBackupOnSave = _backupMenuItem.Checked;
            _config.Save();
        };

        var openFolderInExplorerItem = new ToolStripMenuItem("現在のファイルのフォルダを開く(&E)", null, (_, _) => OpenCurrentInExplorer());

        viewMenu.DropDownItems.AddRange([_previewMenuItem, themeMenu, _backupMenuItem, new ToolStripSeparator(), openFolderInExplorerItem]);

        menu.Items.AddRange([fileMenu, editMenu, profileMenu, viewMenu]);
        return menu;
    }

    private ToolStrip BuildToolStrip(
        out ToolStripComboBox profileCombo,
        out ToolStripButton undoButton,
        out ToolStripButton redoButton,
        out ToolStripButton previewToggle)
    {
        var ts = new ToolStrip { GripStyle = ToolStripGripStyle.Hidden };

        ts.Items.Add(new ToolStripLabel("プロファイル:"));

        profileCombo = new ToolStripComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            AutoSize = false,
            Width = 220
        };
        profileCombo.SelectedIndexChanged += (_, _) =>
        {
            if (_suppressEvents)
                return;
            if (_profileCombo.SelectedItem is ProfileEntry entry)
            {
                if (File.Exists(entry.FilePath))
                {
                    OpenFile(entry.FilePath, promptIfDirty: true);
                    if (!string.Equals(_doc.FilePath, entry.FilePath, StringComparison.OrdinalIgnoreCase))
                        RefreshProfileCombo();
                }
                else
                {
                    MessageBox.Show(this, $"ファイルが見つかりません:\n{entry.FilePath}", "エラー", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    RefreshProfileCombo();
                }
            }
        };
        ts.Items.Add(profileCombo);

        ts.Items.Add(new ToolStripButton("登録/管理", null, (_, _) => OpenProfileManager()));
        ts.Items.Add(new ToolStripSeparator());
        ts.Items.Add(new ToolStripButton("開く", null, (_, _) => OpenFileWithDialog()));
        ts.Items.Add(new ToolStripButton("保存", null, (_, _) => SaveCurrentFile()));
        ts.Items.Add(new ToolStripButton("変更差分", null, (_, _) => ShowUnsavedDiff()));
        ts.Items.Add(new ToolStripButton("TVTest 起動/再起動", null, (_, _) => SaveAndRestartTvTest()));
        ts.Items.Add(new ToolStripSeparator());

        undoButton = new ToolStripButton("元に戻す", null, (_, _) => PerformUndo()) { Enabled = false };
        redoButton = new ToolStripButton("やり直し", null, (_, _) => PerformRedo()) { Enabled = false };
        ts.Items.Add(undoButton);
        ts.Items.Add(redoButton);
        ts.Items.Add(new ToolStripSeparator());

        ts.Items.Add(new ToolStripButton("2ファイル比較・同期", null, (_, _) => OpenDiffSyncDialog()));
        ts.Items.Add(new ToolStripButton("プリセット", null, (_, _) => OpenPresetManager()));
        ts.Items.Add(new ToolStripSeparator());

        previewToggle = new ToolStripButton("ライブプレビュー")
        {
            Checked = true,
            CheckOnClick = true
        };
        var toggleRef = previewToggle;
        toggleRef.CheckedChanged += (_, _) => SetPreviewVisible(toggleRef.Checked);
        ts.Items.Add(previewToggle);

        return ts;
    }

    private void UpdateUndoRedoUi()
    {
        _undoMenuItem.Enabled = _undoManager.CanUndo;
        _redoMenuItem.Enabled = _undoManager.CanRedo;
        _undoToolButton.Enabled = _undoManager.CanUndo;
        _redoToolButton.Enabled = _undoManager.CanRedo;
        _undoToolButton.ToolTipText = _undoManager.NextUndoDescription is string u ? $"元に戻す: {u} (Ctrl+Z)" : "元に戻す (Ctrl+Z)";
        _redoToolButton.ToolTipText = _undoManager.NextRedoDescription is string r ? $"やり直し: {r} (Ctrl+Y)" : "やり直し (Ctrl+Y)";
    }

    private void PerformUndo()
    {
        // The active drag restores its own snapshot, which would drop the undone action
        if (_previewCanvas.IsDragging)
            return;

        _grid.EndEdit();
        if (_undoManager.Undo(_doc) is null)
            return;

        RebuildGridRows();
        UpdateCategoryTreeCountsInPlace();
        UpdateStatusBar();
        UpdateUndoRedoUi();
        _previewCanvas.RefreshPreview();
    }

    private void PerformRedo()
    {
        if (_previewCanvas.IsDragging)
            return;

        _grid.EndEdit();
        if (_undoManager.Redo(_doc) is null)
            return;

        RebuildGridRows();
        UpdateCategoryTreeCountsInPlace();
        UpdateStatusBar();
        UpdateUndoRedoUi();
        _previewCanvas.RefreshPreview();
    }

    private void RefreshProfileCombo()
    {
        _suppressEvents = true;
        _profileCombo.Items.Clear();
        foreach (var p in _config.Profiles)
            _profileCombo.Items.Add(p);

        if (!string.IsNullOrEmpty(_doc.FilePath))
        {
            var match = _config.Profiles.FirstOrDefault(p =>
                string.Equals(p.FilePath, _doc.FilePath, StringComparison.OrdinalIgnoreCase));
            if (match is not null)
                _profileCombo.SelectedItem = match;
        }
        _suppressEvents = false;
    }

    private void RefreshCategoryTree()
    {
        _suppressEvents = true;
        _categoryTree.BeginUpdate();
        _categoryTree.Nodes.Clear();

        var customEntries = GetUnknownEntries();
        int totalActive = _doc.CountActiveEntries();

        var allNode = new TreeNode($"すべて ({totalActive})") { Tag = AllCategoryTag };
        _categoryTree.Nodes.Add(allNode);

        var categories = StyleSchema.Definitions
            .Select(d => d.Category)
            .Distinct()
            .ToList();

        TreeNode? nodeToSelect = null;

        foreach (var cat in categories)
        {
            int activeInCat = StyleSchema.Definitions
                .Where(d => d.Category == cat)
                .Count(d => _doc.GetEntry(d.Section, d.Key).IsEnabled);

            var label = activeInCat > 0 ? $"{cat} ({activeInCat})" : cat;
            var node = new TreeNode(label) { Tag = cat };
            if (activeInCat > 0)
                node.NodeFont = _boldCellFont;
            _categoryTree.Nodes.Add(node);

            if (cat == _selectedCategory)
                nodeToSelect = node;
        }

        if (customEntries.Count > 0)
        {
            int activeCustom = customEntries.Count(e => e.IsEnabled);
            var label = activeCustom > 0 ? $"カスタム / 未定義 ({activeCustom})" : "カスタム / 未定義";
            var customNode = new TreeNode(label) { Tag = CustomCategoryTag };
            if (activeCustom > 0)
                customNode.NodeFont = _boldCellFont;
            _categoryTree.Nodes.Add(customNode);
            if (_selectedCategory == CustomCategoryTag)
                nodeToSelect = customNode;
        }

        if (_selectedCategory == AllCategoryTag)
            nodeToSelect = allNode;

        if (nodeToSelect is null)
        {
            _selectedCategory = AllCategoryTag;
            nodeToSelect = allNode;
        }

        _categoryTree.SelectedNode = nodeToSelect;
        _categoryTree.EndUpdate();
        _suppressEvents = false;
    }

    private void UpdateCategoryTreeCountsInPlace()
    {
        int totalActive = _doc.CountActiveEntries();
        var customEntries = GetUnknownEntries();

        _categoryTree.BeginUpdate();
        foreach (TreeNode node in _categoryTree.Nodes)
        {
            if (node.Tag is not string tag)
                continue;

            if (tag == AllCategoryTag)
            {
                node.Text = $"すべて ({totalActive})";
            }
            else if (tag == CustomCategoryTag)
            {
                int activeCustom = customEntries.Count(e => e.IsEnabled);
                node.Text = activeCustom > 0 ? $"カスタム / 未定義 ({activeCustom})" : "カスタム / 未定義";
                node.NodeFont = activeCustom > 0 ? _boldCellFont : _regularCellFont;
            }
            else
            {
                int activeInCat = StyleSchema.Definitions
                    .Where(d => d.Category == tag)
                    .Count(d => _doc.GetEntry(d.Section, d.Key).IsEnabled);
                node.Text = activeInCat > 0 ? $"{tag} ({activeInCat})" : tag;
                node.NodeFont = activeInCat > 0 ? _boldCellFont : _regularCellFont;
            }
        }
        _categoryTree.EndUpdate();
    }

    private List<(string Section, string Key, bool IsEnabled, string Value)> GetUnknownEntries()
    {
        var result = new List<(string Section, string Key, bool IsEnabled, string Value)>();
        foreach (var entry in _doc.EnumerateAllEntries())
        {
            if (StyleSchema.Find(entry.Section, entry.Key) is null)
                result.Add(entry);
        }
        return result;
    }

    private void RebuildGridRows()
    {
        var query = _searchBox.Text.Trim();
        bool onlyEnabled = _onlyEnabledCheck.Checked;
        bool hasQuery = !string.IsNullOrEmpty(query);

        var fields = new List<StyleFieldDefinition>();

        if (_selectedDesignElement is not null && !hasQuery)
        {
            var keySet = new HashSet<string>(_selectedDesignElement.RelatedKeys, StringComparer.OrdinalIgnoreCase);
            fields.AddRange(StyleSchema.Definitions.Where(d => keySet.Contains(d.Key)));
        }
        else if (_selectedCategory == CustomCategoryTag && !hasQuery)
        {
            foreach (var u in GetUnknownEntries())
            {
                fields.Add(new StyleFieldDefinition
                {
                    Section = u.Section,
                    Category = "カスタム / 未定義",
                    Key = u.Key,
                    Kind = StyleValueKind.String,
                    DefaultRawValue = u.Value,
                    Description = $"[{u.Section}] の未定義キー",
                    IsUnknownCustom = true
                });
            }
        }
        else if (_selectedCategory == AllCategoryTag || hasQuery)
        {
            fields.AddRange(StyleSchema.Definitions);
            foreach (var u in GetUnknownEntries())
            {
                fields.Add(new StyleFieldDefinition
                {
                    Section = u.Section,
                    Category = "カスタム / 未定義",
                    Key = u.Key,
                    Kind = StyleValueKind.String,
                    DefaultRawValue = u.Value,
                    Description = $"[{u.Section}] の未定義キー",
                    IsUnknownCustom = true
                });
            }
        }
        else
        {
            fields.AddRange(StyleSchema.Definitions.Where(d => d.Category == _selectedCategory));
        }

        if (hasQuery)
        {
            fields = fields.Where(f =>
                f.Key.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                f.Category.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                f.Description.Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        if (onlyEnabled)
        {
            fields = fields.Where(f => _doc.GetEntry(f.Section, f.Key).IsEnabled).ToList();
        }

        _visibleFields = fields;

        var headerTitle = _selectedDesignElement is not null && !hasQuery
            ? $"選択パーツ: {_selectedDesignElement.DisplayName} ({fields.Count} 件)"
            : hasQuery
                ? $"検索結果: \"{query}\" ({fields.Count} 件)"
                : _selectedCategory switch
                {
                    AllCategoryTag => $"すべての項目 ({fields.Count} 件)",
                    CustomCategoryTag => $"カスタム / 未定義 ({fields.Count} 件)",
                    _ => $"{_selectedCategory} ({fields.Count} 件)"
                };
        _categoryHeaderLabel.Text = headerTitle;

        bool showCategoryCol = _selectedDesignElement is null && (_selectedCategory == AllCategoryTag || hasQuery);

        _suppressEvents = true;
        _grid.SuspendLayout();
        _grid.Rows.Clear();
        _grid.Columns[ColCategory].Visible = showCategoryCol;

        var unitDisplayList = StyleSchema.DimensionUnits.Select(StyleSchema.UnitToDisplay).ToArray();
        var rowsToAdd = new DataGridViewRow[fields.Count];

        for (int i = 0; i < fields.Count; i++)
        {
            var field = fields[i];
            var state = _doc.GetEntry(field.Section, field.Key);
            string currentRaw = state.IsPresent ? state.Value : field.DefaultRawValue;

            var row = new DataGridViewRow();
            row.CreateCells(_grid);
            row.Cells[ColEnabled].Value = state.IsEnabled;
            row.Cells[ColCategory].Value = field.Category;
            row.Cells[ColKey].Value = field.Key;
            row.Cells[ColKey].Style.Font = state.IsEnabled ? _boldCellFont : _regularCellFont;
            row.Cells[ColDefault].Value = field.DefaultRawValue;

            if (!string.IsNullOrEmpty(field.Description))
                row.Cells[ColKey].ToolTipText = field.Description;

            ConfigureValueAndUnitCells(row, field, currentRaw, unitDisplayList);
            rowsToAdd[i] = row;
        }

        if (rowsToAdd.Length > 0)
            _grid.Rows.AddRange(rowsToAdd);

        _grid.ResumeLayout();
        _suppressEvents = false;

        UpdateDescriptionForCurrentRow();
    }

    private static void ConfigureValueAndUnitCells(
        DataGridViewRow row,
        StyleFieldDefinition field,
        string currentRaw,
        string[] unitDisplayList)
    {
        switch (field.Kind)
        {
            case StyleValueKind.Boolean:
            {
                var combo = new DataGridViewComboBoxCell
                {
                    DisplayStyle = DataGridViewComboBoxDisplayStyle.DropDownButton,
                    FlatStyle = FlatStyle.Flat
                };
                combo.Items.Add("true");
                combo.Items.Add("false");
                combo.Value = currentRaw.Trim().Equals("true", StringComparison.OrdinalIgnoreCase) ? "true" : "false";
                row.Cells[ColValue] = combo;

                row.Cells[ColUnit].Value = "";
                row.Cells[ColUnit].ReadOnly = true;
                break;
            }

            case StyleValueKind.Enum:
            {
                var combo = new DataGridViewComboBoxCell
                {
                    DisplayStyle = DataGridViewComboBoxDisplayStyle.DropDownButton,
                    FlatStyle = FlatStyle.Flat
                };
                foreach (var opt in field.EnumOptions)
                    combo.Items.Add(opt.DisplayName);

                var match = field.EnumOptions.FirstOrDefault(o =>
                    string.Equals(o.RawValue, currentRaw.Trim(), StringComparison.OrdinalIgnoreCase));
                if (match is null)
                {
                    var unknownDisplay = $"(未定義) {currentRaw}";
                    combo.Items.Add(unknownDisplay);
                    combo.Tag = currentRaw;
                    combo.Value = unknownDisplay;
                }
                else
                    combo.Value = match.DisplayName;
                row.Cells[ColValue] = combo;

                row.Cells[ColUnit].Value = "";
                row.Cells[ColUnit].ReadOnly = true;
                break;
            }

            case StyleValueKind.Dimension:
            {
                var (val, unit) = StyleSchema.ParseDimension(currentRaw);
                row.Cells[ColValue].Value = val.ToString();

                var unitCombo = new DataGridViewComboBoxCell
                {
                    DisplayStyle = DataGridViewComboBoxDisplayStyle.DropDownButton,
                    FlatStyle = FlatStyle.Flat
                };
                unitCombo.Items.AddRange(unitDisplayList);
                unitCombo.Value = StyleSchema.UnitToDisplay(unit);
                row.Cells[ColUnit] = unitCombo;
                break;
            }

            case StyleValueKind.Integer:
            {
                row.Cells[ColValue].Value = currentRaw.Trim();
                row.Cells[ColUnit].Value = "";
                row.Cells[ColUnit].ReadOnly = true;
                break;
            }

            default:
            {
                bool isQuoted = field.DefaultRawValue.Trim().StartsWith('"') && field.DefaultRawValue.Trim().EndsWith('"');
                row.Cells[ColValue].Value = isQuoted ? StyleSchema.Unquote(currentRaw) : currentRaw;
                row.Cells[ColUnit].Value = "";
                row.Cells[ColUnit].ReadOnly = true;
                break;
            }
        }
    }

    private string ReadRawValueFromRow(DataGridViewRow row, StyleFieldDefinition field)
    {
        var valStr = row.Cells[ColValue].Value?.ToString() ?? string.Empty;

        switch (field.Kind)
        {
            case StyleValueKind.Boolean:
                return valStr.Equals("true", StringComparison.OrdinalIgnoreCase) ? "true" : "false";

            case StyleValueKind.Enum:
            {
                var match = field.EnumOptions.FirstOrDefault(o => o.DisplayName == valStr);
                return match?.RawValue ?? (row.Cells[ColValue].Tag as string) ?? field.DefaultRawValue;
            }

            case StyleValueKind.Dimension:
            {
                var unitDisplay = row.Cells[ColUnit].Value?.ToString() ?? string.Empty;
                var unit = StyleSchema.DimensionUnits.FirstOrDefault(u => StyleSchema.UnitToDisplay(u) == unitDisplay) ?? "";
                if (!int.TryParse(valStr.Trim(), out int parsed))
                    (parsed, _) = StyleSchema.ParseDimension(field.DefaultRawValue);
                return StyleSchema.FormatDimension(parsed, unit);
            }

            case StyleValueKind.Integer:
            {
                if (!int.TryParse(valStr.Trim(), out int parsed))
                    int.TryParse(field.DefaultRawValue.Trim(), out parsed);
                return parsed.ToString();
            }

            default:
            {
                bool isQuoted = field.DefaultRawValue.Trim().StartsWith('"') && field.DefaultRawValue.Trim().EndsWith('"');
                return isQuoted ? StyleSchema.Quote(valStr) : valStr;
            }
        }
    }

    private void OnGridCellValueChanged(object? sender, DataGridViewCellEventArgs e)
    {
        if (_suppressEvents || e.RowIndex < 0 || e.RowIndex >= _visibleFields.Count)
            return;

        var field = _visibleFields[e.RowIndex];
        var row = _grid.Rows[e.RowIndex];

        bool enabled = row.Cells[ColEnabled].Value is true;

        if (e.ColumnIndex == ColValue && !AcceptNumericInput(row, field))
            return;

        if (e.ColumnIndex is ColValue or ColUnit)
        {
            if (!enabled)
            {
                _suppressEvents = true;
                row.Cells[ColEnabled].Value = true;
                enabled = true;
                _suppressEvents = false;
            }
        }

        if (e.ColumnIndex is ColEnabled or ColValue or ColUnit)
        {
            var prev = _doc.GetEntry(field.Section, field.Key);
            var prevVal = prev.IsPresent ? prev.Value : field.DefaultRawValue;
            var rawValue = e.ColumnIndex == ColEnabled ? prevVal : ReadRawValueFromRow(row, field);

            var before = _doc.ToText();
            _doc.SetEntry(field.Section, field.Key, enabled, rawValue, field.Description);
            _undoManager.Record(
                $"{field.Key} の変更",
                before, _doc.ToText());

            _suppressEvents = true;
            row.Cells[ColKey].Style.Font = enabled ? _boldCellFont : _regularCellFont;
            if (field.Kind == StyleValueKind.Dimension)
            {
                var (v, _) = StyleSchema.ParseDimension(rawValue);
                row.Cells[ColValue].Value = v.ToString();
            }
            else if (field.Kind == StyleValueKind.Integer)
            {
                row.Cells[ColValue].Value = rawValue;
            }
            _suppressEvents = false;

            UpdateCategoryTreeCountsInPlace();
            UpdateStatusBar();
            UpdateUndoRedoUi();
            _previewCanvas.RefreshPreview();
            if (!enabled)
                RefreshEnabledFilterAfterEdit();
        }
    }

    /// <summary>
    /// Validates a typed number. Invalid input puts the current value back instead of
    /// replacing it with the default; a unit typed with the number moves to the unit cell.
    /// </summary>
    private bool AcceptNumericInput(DataGridViewRow row, StyleFieldDefinition field)
    {
        if (field.Kind is not (StyleValueKind.Dimension or StyleValueKind.Integer))
            return true;

        var input = row.Cells[ColValue].Value?.ToString()?.Trim() ?? string.Empty;
        var state = _doc.GetEntry(field.Section, field.Key);
        var currentRaw = state.IsPresent ? state.Value : field.DefaultRawValue;
        bool accepted;

        _suppressEvents = true;
        if (field.Kind == StyleValueKind.Dimension)
        {
            accepted = StyleSchema.TryParseDimension(input, out int value, out string unit);
            if (!accepted)
                (value, _) = StyleSchema.ParseDimension(currentRaw);
            else if (unit.Length > 0)
                row.Cells[ColUnit].Value = StyleSchema.UnitToDisplay(unit);
            row.Cells[ColValue].Value = value.ToString();
        }
        else
        {
            accepted = int.TryParse(input, out _);
            if (!accepted)
                row.Cells[ColValue].Value = currentRaw.Trim();
        }
        _suppressEvents = false;
        return accepted;
    }

    private void RefreshEnabledFilterAfterEdit()
    {
        if (_onlyEnabledCheck.Checked && IsHandleCreated)
            BeginInvoke(() =>
            {
                if (!IsDisposed && _onlyEnabledCheck.Checked)
                    RebuildGridRows();
            });
    }

    private void OnGridCellContentClick(object? sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex < 0 || e.RowIndex >= _visibleFields.Count)
            return;

        if (e.ColumnIndex != ColReset)
            return;

        var field = _visibleFields[e.RowIndex];
        var row = _grid.Rows[e.RowIndex];

        _suppressEvents = true;
        _grid.EndEdit();
        row.Cells[ColEnabled].Value = false;
        row.Cells[ColKey].Style.Font = _regularCellFont;
        var unitDisplayList = StyleSchema.DimensionUnits.Select(StyleSchema.UnitToDisplay).ToArray();
        ConfigureValueAndUnitCells(row, field, field.DefaultRawValue, unitDisplayList);
        _suppressEvents = false;

        var before = _doc.ToText();
        _doc.SetEntry(field.Section, field.Key, enabled: false, value: field.DefaultRawValue);
        _undoManager.Record(
            $"{field.Key} をデフォルトに戻す",
            before, _doc.ToText());
        UpdateCategoryTreeCountsInPlace();
        UpdateStatusBar();
        UpdateUndoRedoUi();
        _previewCanvas.RefreshPreview();
        RefreshEnabledFilterAfterEdit();
    }

    private void OnGridSelectionChanged(object? sender, EventArgs e)
    {
        UpdateDescriptionForCurrentRow();
        if (_suppressEvents)
            return;

        if (_grid.CurrentRow is not null && _grid.CurrentRow.Index >= 0 && _grid.CurrentRow.Index < _visibleFields.Count)
        {
            var field = _visibleFields[_grid.CurrentRow.Index];
            _previewCanvas.HighlightByKey(field.Key);
        }
    }

    private static bool TryGetFourSidePrefix(string key, out string prefix)
    {
        string[] suffixes = [".left", ".top", ".right", ".bottom"];
        foreach (var s in suffixes)
        {
            if (key.EndsWith(s, StringComparison.OrdinalIgnoreCase))
            {
                var candidate = key[..^s.Length];
                int matches = suffixes.Count(sf => StyleSchema.Find("Styles", candidate + sf) is not null);
                if (matches >= 2)
                {
                    prefix = candidate;
                    return true;
                }
            }
        }
        prefix = string.Empty;
        return false;
    }

    private void OpenBulkMarginsForSelectedRow()
    {
        if (_grid.CurrentRow is null || _grid.CurrentRow.Index < 0 || _grid.CurrentRow.Index >= _visibleFields.Count)
            return;

        var field = _visibleFields[_grid.CurrentRow.Index];
        if (!TryGetFourSidePrefix(field.Key, out var prefix))
            return;

        _grid.EndEdit();
        using var dlg = new BulkMarginsDialog(prefix, _doc);
        if (dlg.ShowDialog(this) != DialogResult.OK || dlg.ResultValues.Count == 0)
            return;

        var before = _doc.ToText();
        foreach (var kv in dlg.ResultValues)
        {
            var def = StyleSchema.Find("Styles", kv.Key);
            _doc.SetEntry("Styles", kv.Key, enabled: true, value: kv.Value, commentAbove: def?.Description);
        }

        _undoManager.Record($"4方向一括設定: {prefix}", before, _doc.ToText());
        RebuildGridRows();
        UpdateCategoryTreeCountsInPlace();
        UpdateStatusBar();
        UpdateUndoRedoUi();
        _previewCanvas.RefreshPreview();
    }

    private void ResetSelectedRow()
    {
        if (_grid.CurrentRow is null || _grid.CurrentRow.Index < 0 || _grid.CurrentRow.Index >= _visibleFields.Count)
            return;
        OnGridCellContentClick(_grid, new DataGridViewCellEventArgs(ColReset, _grid.CurrentRow.Index));
    }

    private void CopySelectedKeyName()
    {
        if (_grid.CurrentRow is null || _grid.CurrentRow.Index < 0 || _grid.CurrentRow.Index >= _visibleFields.Count)
            return;
        Clipboard.SetText(_visibleFields[_grid.CurrentRow.Index].Key);
    }

    private void UpdateDescriptionForCurrentRow()
    {
        if (_grid.CurrentRow is null || _grid.CurrentRow.Index < 0 || _grid.CurrentRow.Index >= _visibleFields.Count)
        {
            _descriptionLabel.Text = "プレビューのパーツをクリックするか、一覧から項目を選択してください。";
            return;
        }

        var field = _visibleFields[_grid.CurrentRow.Index];
        var desc = string.IsNullOrEmpty(field.Description) ? "（説明なし）" : field.Description.Replace("\r\n", " ").Replace("\n", " ");
        _descriptionLabel.Text = $"[{field.Section}] {field.Key}  (デフォルト: {field.DefaultRawValue})\n{desc}";
    }

    private void UpdateStatusBar()
    {
        var dirtyMark = _doc.IsDirty ? " *" : string.Empty;
        var pathDisplay = _doc.FilePath ?? "(未保存の新規ファイル)";
        Text = $"TVTest Style Editor - {Path.GetFileName(pathDisplay)}{dirtyMark}";
        _statusFileLabel.Text = pathDisplay + dirtyMark;
        _statusCountLabel.Text = $"有効(上書き): {_doc.CountActiveEntries()} 件";
        _statusEncodingLabel.Text = _doc.Encoding.EncodingName;
    }

    private bool ConfirmDiscardIfDirty()
    {
        if (!_grid.EndEdit())
            return false;
        if (!_doc.IsDirty)
            return true;

        var res = MessageBox.Show(
            this,
            "未保存の変更があります。保存しますか？",
            "確認",
            MessageBoxButtons.YesNoCancel,
            MessageBoxIcon.Question);

        if (res == DialogResult.Cancel)
            return false;

        if (res == DialogResult.Yes)
            return SaveCurrentFile();

        return true;
    }

    private bool OpenFile(string path, bool promptIfDirty)
    {
        if (promptIfDirty && !ConfirmDiscardIfDirty())
            return false;

        try
        {
            path = Path.GetFullPath(path);
            _doc = StyleIniDocument.Load(path);
            _undoManager.Clear();
            _companionColors = TVTestColorScheme.LoadFromCompanionIni(path);
            _selectedDesignElement = null;
            _config.LastOpenedPath = path;
            _config.Save();
            RefreshProfileCombo();
            RefreshCategoryTree();
            RebuildGridRows();
            UpdateStatusBar();
            UpdateUndoRedoUi();
            _previewCanvas.SetDocument(_doc, _useCompanionColorsCheck.Checked ? _companionColors : TVTestColorScheme.CreateDefault());
            return true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"ファイルを開けませんでした。\n{ex.Message}", "エラー", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return false;
        }
    }

    private void OpenFileWithDialog()
    {
        using var dlg = new OpenFileDialog
        {
            Title = "TVTest.style.ini を開く",
            Filter = "TVTest Style INI (*.style.ini;*.ini)|*.style.ini;*.ini|すべてのファイル (*.*)|*.*"
        };
        if (dlg.ShowDialog(this) == DialogResult.OK)
            OpenFile(dlg.FileName, promptIfDirty: true);
    }

    private void OpenFromFolderDialog()
    {
        using var dlg = new FolderBrowserDialog
        {
            Description = "TVTest フォルダを選択してください",
            UseDescriptionForTitle = true
        };
        if (dlg.ShowDialog(this) != DialogResult.OK)
            return;

        var iniPath = Path.Combine(dlg.SelectedPath, "TVTest.style.ini");
        if (File.Exists(iniPath))
        {
            OpenFile(iniPath, promptIfDirty: true);
            return;
        }

        var create = MessageBox.Show(
            this,
            $"選択したフォルダに TVTest.style.ini が見つかりません。\nテンプレートから新規作成しますか？\n\n{iniPath}",
            "新規作成",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question);

        if (create == DialogResult.Yes)
        {
            if (!ConfirmDiscardIfDirty())
                return;
            _doc = StyleIniDocument.CreateFromTemplate(StyleSchema.TemplateText, iniPath);
            _undoManager.Clear();
            _companionColors = TVTestColorScheme.LoadFromCompanionIni(iniPath);
            _selectedDesignElement = null;
            RefreshProfileCombo();
            RefreshCategoryTree();
            RebuildGridRows();
            UpdateStatusBar();
            UpdateUndoRedoUi();
            _previewCanvas.SetDocument(_doc, _useCompanionColorsCheck.Checked ? _companionColors : TVTestColorScheme.CreateDefault());
        }
    }

    private void NewFromTemplate()
    {
        if (!ConfirmDiscardIfDirty())
            return;

        _doc = StyleIniDocument.CreateFromTemplate(StyleSchema.TemplateText);
        _undoManager.Clear();
        _companionColors = TVTestColorScheme.CreateDefault();
        _selectedDesignElement = null;
        RefreshProfileCombo();
        RefreshCategoryTree();
        RebuildGridRows();
        UpdateStatusBar();
        UpdateUndoRedoUi();
        _previewCanvas.SetDocument(_doc, _companionColors);
    }

    private bool SaveCurrentFile()
    {
        _grid.EndEdit();

        if (string.IsNullOrEmpty(_doc.FilePath))
            return SaveFileAs();

        try
        {
            _doc.Save(_doc.FilePath, _config.CreateBackupOnSave);
            // A file created from the template first exists on disk here, not in OpenFile
            if (!string.Equals(_config.LastOpenedPath, _doc.FilePath, StringComparison.OrdinalIgnoreCase))
            {
                _config.LastOpenedPath = _doc.FilePath;
                _config.Save();
            }
            UpdateStatusBar();
            return true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"保存に失敗しました。\n{ex.Message}", "エラー", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return false;
        }
    }

    private bool SaveFileAs()
    {
        _grid.EndEdit();

        using var dlg = new SaveFileDialog
        {
            Title = "TVTest.style.ini を保存",
            FileName = "TVTest.style.ini",
            Filter = "TVTest Style INI (*.style.ini;*.ini)|*.style.ini;*.ini|すべてのファイル (*.*)|*.*"
        };
        if (dlg.ShowDialog(this) != DialogResult.OK)
            return false;

        try
        {
            _doc.Save(dlg.FileName, _config.CreateBackupOnSave);
            _companionColors = TVTestColorScheme.LoadFromCompanionIni(dlg.FileName);
            _config.LastOpenedPath = dlg.FileName;
            _config.Save();
            RefreshProfileCombo();
            UpdateStatusBar();
            ApplyPreviewColors();
            return true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"保存に失敗しました。\n{ex.Message}", "エラー", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return false;
        }
    }

    private void ReloadCurrentFile()
    {
        if (string.IsNullOrEmpty(_doc.FilePath) || !File.Exists(_doc.FilePath))
            return;
        OpenFile(_doc.FilePath, promptIfDirty: true);
    }

    private void ShowUnsavedDiff()
    {
        _grid.EndEdit();
        var diffLines = _doc.BuildChangeSummaryLines();
        using var dlg = new TextDiffDialog("未保存の変更差分プレビュー", diffLines, showSaveButton: true);
        if (dlg.ShowDialog(this) == DialogResult.OK)
            SaveCurrentFile();
    }

    private void RestoreFromBackup()
    {
        if (string.IsNullOrEmpty(_doc.FilePath))
        {
            MessageBox.Show(this, "先にファイルを開いてください。", "情報", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var bakPath = _doc.FilePath + ".bak";
        if (!File.Exists(bakPath))
        {
            MessageBox.Show(this, $"バックアップファイルが見つかりません。\n\n{bakPath}", "情報", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        _grid.EndEdit();
        var unsavedWarning = _doc.IsDirty ? "\n\n※ 未保存の変更は破棄されます。" : string.Empty;
        var bakTime = File.GetLastWriteTime(bakPath);
        var res = MessageBox.Show(
            this,
            $"直前のバックアップから復元して現在のファイルを上書きしますか？\n\nバックアップ: {bakPath}\n更新日時: {bakTime:yyyy/MM/dd HH:mm:ss}{unsavedWarning}",
            "バックアップから復元",
            MessageBoxButtons.YesNo,
            _doc.IsDirty ? MessageBoxIcon.Warning : MessageBoxIcon.Question);

        if (res != DialogResult.Yes)
            return;

        try
        {
            File.Copy(bakPath, _doc.FilePath, overwrite: true);
            OpenFile(_doc.FilePath, promptIfDirty: false);
            MessageBox.Show(this, "バックアップから復元しました。", "完了", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"復元に失敗しました。\n{ex.Message}", "エラー", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void RegisterCurrentFileAsProfile()
    {
        if (string.IsNullOrEmpty(_doc.FilePath))
        {
            MessageBox.Show(this, "先にファイルを開くか保存してください。", "情報", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        if (_config.Profiles.Any(p => string.Equals(p.FilePath, _doc.FilePath, StringComparison.OrdinalIgnoreCase)))
        {
            MessageBox.Show(this, "現在のファイルはすでにプロファイル登録されています。", "情報", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var dirName = Path.GetFileName(Path.GetDirectoryName(_doc.FilePath));
        var defaultName = string.IsNullOrEmpty(dirName) ? Path.GetFileName(_doc.FilePath) : dirName;
        _config.Profiles.Add(new ProfileEntry { Name = defaultName, FilePath = _doc.FilePath });
        _config.Save();
        RefreshProfileCombo();
        MessageBox.Show(this, $"プロファイル「{defaultName}」を登録しました。", "登録完了", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void OpenProfileManager()
    {
        using var dlg = new ProfileManagerDialog(_config);
        dlg.ShowDialog(this);
        if (dlg.Changed)
            RefreshProfileCombo();
    }

    private void OpenPresetManager()
    {
        _grid.EndEdit();
        using var dlg = new PresetManagerDialog(_config, _doc);
        if (dlg.ShowDialog(this) != DialogResult.OK || dlg.SelectedPresetToApply is null)
            return;

        var preset = dlg.SelectedPresetToApply;
        var before = _doc.ToText();

        foreach (var e in preset.Entries)
        {
            var def = StyleSchema.Find(e.Section, e.Key);
            _doc.SetEntry(e.Section, e.Key, enabled: true, value: e.Value, commentAbove: def?.Description);
        }

        _undoManager.Record($"プリセット適用: {preset.Name}", before, _doc.ToText());
        RefreshCategoryTree();
        RebuildGridRows();
        UpdateStatusBar();
        UpdateUndoRedoUi();
        _previewCanvas.RefreshPreview();
    }

    private void OpenDiffSyncDialog()
    {
        _grid.EndEdit();
        if (_doc.IsDirty)
        {
            var res = MessageBox.Show(
                this,
                "現在のファイルに未保存の変更があります。比較前に保存しますか？\n\n「いいえ」を選ぶと、比較は保存済みの内容で行われ、現在のファイルへの同期はできません。",
                "確認",
                MessageBoxButtons.YesNoCancel,
                MessageBoxIcon.Question);
            if (res == DialogResult.Cancel)
                return;
            if (res == DialogResult.Yes && !SaveCurrentFile())
                return;
        }

        var protectedPath = _doc.IsDirty ? _doc.FilePath : null;
        using var dlg = new DiffSyncDialog(_config, _doc.FilePath, protectedPath);
        dlg.ShowDialog(this);

        if (!string.IsNullOrEmpty(_doc.FilePath) && dlg.ModifiedFilePaths.Contains(_doc.FilePath))
            OpenFile(_doc.FilePath, promptIfDirty: false);
    }

    private void SetThemeMode(string mode)
    {
        if (_config.ThemeMode == mode)
            return;

        _config.ThemeMode = mode;
        _config.Save();
        UpdateThemeMenuChecks();

        MessageBox.Show(
            this,
            "配色テーマの変更はアプリを再起動すると反映されます。",
            "テーマ設定",
            MessageBoxButtons.OK,
            MessageBoxIcon.Information);
    }

    private void UpdateThemeMenuChecks()
    {
        _themeSystemItem.Checked = _config.ThemeMode == "System";
        _themeDarkItem.Checked = _config.ThemeMode == "Dark";
        _themeLightItem.Checked = _config.ThemeMode == "Light";
    }

    private void OpenCurrentInExplorer()
    {
        if (string.IsNullOrEmpty(_doc.FilePath) || !File.Exists(_doc.FilePath))
            return;
        using var proc = System.Diagnostics.Process.Start("explorer.exe", $"/select,\"{_doc.FilePath}\"");
    }

    private void SaveAndRestartTvTest()
    {
        _grid.EndEdit();

        if (string.IsNullOrEmpty(_doc.FilePath))
        {
            MessageBox.Show(this, "先に TVTest フォルダ内の TVTest.style.ini を開くか保存してください。", "情報", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        if (_doc.IsDirty && !SaveCurrentFile())
            return;

        var dir = Path.GetDirectoryName(_doc.FilePath);
        if (string.IsNullOrEmpty(dir))
            return;

        var tvTestExe = Path.Combine(dir, "TVTest.exe");
        if (!File.Exists(tvTestExe))
        {
            MessageBox.Show(this, $"同じフォルダに TVTest.exe が見つかりませんでした。\n\n{tvTestExe}", "情報", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var matched = new List<System.Diagnostics.Process>();
        try
        {
            var running = System.Diagnostics.Process.GetProcessesByName("TVTest");
            foreach (var proc in running)
            {
                try
                {
                    var exePath = proc.MainModule?.FileName;
                    if (!string.IsNullOrEmpty(exePath) &&
                        string.Equals(exePath, tvTestExe, StringComparison.OrdinalIgnoreCase))
                    {
                        matched.Add(proc);
                    }
                    else
                    {
                        proc.Dispose();
                    }
                }
                catch
                {
                    proc.Dispose();
                }
            }

            if (matched.Count > 0)
            {
                foreach (var proc in matched)
                    proc.CloseMainWindow();

                foreach (var proc in matched)
                {
                    if (!proc.WaitForExit(4000))
                    {
                        MessageBox.Show(
                            this,
                            "起動中の TVTest が終了しませんでした（録画中または確認ダイアログ表示中の可能性があります）。\n手動で終了後に再起動してください。",
                            "再起動の中断",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Warning);
                        return;
                    }
                }
            }

            using var started = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = tvTestExe,
                WorkingDirectory = dir,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"TVTest の起動/再起動に失敗しました。\n{ex.Message}", "エラー", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            foreach (var p in matched)
                p.Dispose();
        }
    }

    private void OnDragDropFile(object? sender, DragEventArgs e)
    {
        if (e.Data?.GetData(DataFormats.FileDrop) is not string[] files || files.Length == 0)
            return;

        var resolved = Program.ResolveStyleIniPath(files[0]);
        if (resolved is not null)
            OpenFile(resolved, promptIfDirty: true);
        else
            MessageBox.Show(this, "ドロップされた項目から TVTest.style.ini が見つかりませんでした。", "情報", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void OnFormClosingCheck(object? sender, FormClosingEventArgs e)
    {
        _grid.EndEdit();
        if (!ConfirmDiscardIfDirty())
            e.Cancel = true;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _regularCellFont.Dispose();
            _boldCellFont.Dispose();
            _headerFont.Dispose();
            _gridContextMenu?.Dispose();
        }
        base.Dispose(disposing);
    }
}
