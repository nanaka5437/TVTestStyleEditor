using System.ComponentModel;
using System.Drawing.Drawing2D;
using TVTestStyleEditor.Models;

namespace TVTestStyleEditor.UI;

public sealed partial class PreviewCanvas : Control
{
    private enum DragHandleKind
    {
        None,
        Right,
        Bottom,
        BottomRight,
        Left,
        Top
    }

    private sealed class ActiveDragSession
    {
        public required DesignElement Element { get; init; }
        public required DragHandleKind Handle { get; init; }
        public required Point StartMouse { get; init; }
        public required int EffectiveDpi { get; init; }
        public required IReadOnlyList<IniLine> InitialLines { get; init; }
        public required Dictionary<string, (bool OldPresent, bool OldEnabled, string OldRaw, int StartVal, string Unit)> InitialKeys { get; init; }
        public string LiveStatusText { get; set; } = string.Empty;
    }

    private StyleIniDocument _doc;
    private TVTestColorScheme _colors = TVTestColorScheme.CreateDefault();
    private List<DesignElement> _elements = [];
    private string? _selectedElementId;
    private string? _hoveredElementId;
    private int _previewDpi = 96;
    private int _zoomPercent = 100;
    private PreviewScene _scene = PreviewScene.MainWindow;
    private bool _showSideBar = true;
    private bool _showNotificationBar = true;
    private bool _showBoxModel = true;

    private ActiveDragSession? _dragSession;
    private DragHandleKind _hoveredHandle = DragHandleKind.None;

    public event EventHandler<DesignElement?>? ElementSelected;
    public event EventHandler<PreviewScene>? SceneChanged;
    public event EventHandler<int>? ZoomChanged;
    public event EventHandler<UndoAction>? DragEditCommitted;
    public event EventHandler? LiveValueUpdated;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int PreviewDpi
    {
        get => _previewDpi;
        set { _previewDpi = Math.Max(72, value); Invalidate(); }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int ZoomPercent
    {
        get => _zoomPercent;
        set
        {
            int clamped = Math.Clamp(value, 100, 300);
            if (_zoomPercent == clamped)
                return;
            _zoomPercent = clamped;
            Invalidate();
            ZoomChanged?.Invoke(this, _zoomPercent);
        }
    }

    private float ZoomScale => _zoomPercent / 100f;

    private Point ClientToLogical(Point pt)
    {
        if (_zoomPercent == 100)
            return pt;

        float cx = Width / 2f;
        float cy = (Height + 22) / 2f;
        float s = ZoomScale;
        return new Point(
            (int)Math.Round((pt.X - cx) / s + cx),
            (int)Math.Round((pt.Y - cy) / s + cy));
    }

    private Point LogicalToClient(Point pt)
    {
        if (_zoomPercent == 100)
            return pt;

        float cx = Width / 2f;
        float cy = (Height + 22) / 2f;
        float s = ZoomScale;
        return new Point(
            (int)Math.Round((pt.X - cx) * s + cx),
            (int)Math.Round((pt.Y - cy) * s + cy));
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public PreviewScene Scene
    {
        get => _scene;
        set
        {
            if (_scene == value)
                return;
            CancelOrCommitActiveDrag(commit: false);
            _scene = value;
            _selectedElementId = null;
            _hoveredElementId = null;
            Invalidate();
            SceneChanged?.Invoke(this, _scene);
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool ShowSideBar
    {
        get => _showSideBar;
        set { _showSideBar = value; Invalidate(); }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool ShowNotificationBar
    {
        get => _showNotificationBar;
        set { _showNotificationBar = value; Invalidate(); }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool ShowBoxModel
    {
        get => _showBoxModel;
        set { _showBoxModel = value; Invalidate(); }
    }

    public string? SelectedElementId => _selectedElementId;

    public PreviewCanvas(StyleIniDocument doc)
    {
        _doc = doc;
        SetStyle(
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw |
            ControlStyles.UserPaint,
            true);
        Cursor = Cursors.Default;
    }

    public void SetDocument(StyleIniDocument doc, TVTestColorScheme colors)
    {
        CancelOrCommitActiveDrag(commit: false);
        _doc = doc;
        _colors = colors;
        Invalidate();
    }

    public void SetColorScheme(TVTestColorScheme colors)
    {
        _colors = colors;
        Invalidate();
    }

    public void RefreshPreview() => Invalidate();

    public void SelectElementById(string? elementId, bool raiseEvent = false)
    {
        if (_selectedElementId == elementId)
            return;
        _selectedElementId = elementId;
        Invalidate();
        if (raiseEvent)
            ElementSelected?.Invoke(this, _elements.FirstOrDefault(e => e.Id == elementId));
    }

    public static PreviewScene? SceneForCategory(string category) => category switch
    {
        "タイトルバー" or "ステータスバー" or "サイドバー" or "通知バー" or "画面" or "メインウィンドウ" => PreviewScene.MainWindow,
        "パネル" or "情報パネル" or "番組表パネル" or "チャンネルパネル" or "操作パネル" => PreviewScene.Panel,
        "OSD" => PreviewScene.Osd,
        "EPG 番組表" => PreviewScene.ProgramGuide,
        "ホーム/チャンネル選択画面" => PreviewScene.HomeDisplay,
        _ => null
    };

    public void HighlightByKey(string? key)
    {
        if (string.IsNullOrEmpty(key))
            return;

        var def = StyleSchema.Find("Styles", key);
        if (def is not null)
        {
            var targetScene = SceneForCategory(def.Category);
            if (targetScene.HasValue && targetScene.Value != _scene)
            {
                _scene = targetScene.Value;
                SceneChanged?.Invoke(this, _scene);
                Invalidate();
                Update(); // rebuild _elements for new scene
            }
        }

        var match = _elements
            .Where(e => e.MatchesKey(key))
            .OrderByDescending(e => e.Depth)
            .FirstOrDefault();

        if (match is not null && match.Id != _selectedElementId)
        {
            _selectedElementId = match.Id;
            Invalidate();
        }
    }

    public void HighlightByCategory(string category)
    {
        var targetScene = SceneForCategory(category);
        if (targetScene.HasValue && targetScene.Value != _scene)
        {
            _scene = targetScene.Value;
            SceneChanged?.Invoke(this, _scene);
            Invalidate();
            Update();
        }

        var match = _elements
            .Where(e => string.Equals(e.Category, category, StringComparison.OrdinalIgnoreCase))
            .OrderBy(e => e.Depth)
            .FirstOrDefault();

        if (match is not null)
        {
            _selectedElementId = match.Id;
            Invalidate();
        }
    }

    private IEnumerable<(DragHandleKind Kind, Rectangle Rect)> GetHandlesForElement(DesignElement el)
    {
        var b = el.DragBinding;
        if (b is null || !b.HasAnyHandle)
            yield break;

        var r = el.Bounds;
        const int hs = 8;

        // Yield BottomRight first so diagonal resize is reachable on small elements
        if ((b.WidthKey is not null || b.RightKey is not null) && (b.HeightKey is not null || b.BottomKey is not null))
            yield return (DragHandleKind.BottomRight, new Rectangle(r.Right - hs / 2, r.Bottom - hs / 2, hs, hs));

        if (b.WidthKey is not null || b.RightKey is not null)
            yield return (DragHandleKind.Right, new Rectangle(r.Right - hs / 2, r.Top + r.Height / 2 - hs / 2, hs, hs));

        if (b.HeightKey is not null || b.BottomKey is not null)
            yield return (DragHandleKind.Bottom, new Rectangle(r.Left + r.Width / 2 - hs / 2, r.Bottom - hs / 2, hs, hs));

        if (b.LeftKey is not null)
            yield return (DragHandleKind.Left, new Rectangle(r.Left - hs / 2, r.Top + r.Height / 2 - hs / 2, hs, hs));

        if (b.TopKey is not null)
            yield return (DragHandleKind.Top, new Rectangle(r.Left + r.Width / 2 - hs / 2, r.Top - hs / 2, hs, hs));
    }

    private DragHandleKind HitTestSelectedHandle(Point pt)
    {
        var selected = _elements.FirstOrDefault(e => e.Id == _selectedElementId);
        if (selected is null)
            return DragHandleKind.None;

        foreach (var (kind, rect) in GetHandlesForElement(selected))
        {
            if (Rectangle.Inflate(rect, 3, 3).Contains(pt))
                return kind;
        }
        return DragHandleKind.None;
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if ((ModifierKeys & Keys.Control) != 0)
        {
            int step = e.Delta > 0 ? 25 : -25;
            ZoomPercent = Math.Clamp(_zoomPercent + step, 100, 300);
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var pt = ClientToLogical(e.Location);

        if (_dragSession is not null)
        {
            UpdateActiveDrag(pt);
            return;
        }

        var handle = HitTestSelectedHandle(pt);
        if (handle != DragHandleKind.None)
        {
            _hoveredHandle = handle;
            Cursor = handle switch
            {
                DragHandleKind.Left or DragHandleKind.Right => Cursors.SizeWE,
                DragHandleKind.Top or DragHandleKind.Bottom => Cursors.SizeNS,
                DragHandleKind.BottomRight => Cursors.SizeNWSE,
                _ => Cursors.Default
            };
            return;
        }

        bool wasOverHandle = _hoveredHandle != DragHandleKind.None;
        _hoveredHandle = DragHandleKind.None;
        var hit = HitTest(pt);
        var nextId = hit?.Id;
        if (wasOverHandle || nextId != _hoveredElementId)
        {
            _hoveredElementId = nextId;
            Cursor = hit is not null ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (_dragSession is not null)
            return;

        if (_hoveredElementId is not null || _hoveredHandle != DragHandleKind.None)
        {
            _hoveredElementId = null;
            _hoveredHandle = DragHandleKind.None;
            Cursor = Cursors.Default;
            Invalidate();
        }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        if (e.Button != MouseButtons.Left)
            return;

        var pt = ClientToLogical(e.Location);
        var handle = HitTestSelectedHandle(pt);
        var selected = _elements.FirstOrDefault(el => el.Id == _selectedElementId);
        if (handle != DragHandleKind.None && selected?.DragBinding is not null)
        {
            StartDrag(selected, handle, pt);
            return;
        }

        var hit = HitTest(pt);
        _selectedElementId = hit?.Id;
        Invalidate();
        ElementSelected?.Invoke(this, hit);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button != MouseButtons.Left || _dragSession is null)
            return;

        CancelOrCommitActiveDrag(commit: true);
    }

    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        if (!Capture && _dragSession is not null)
            CancelOrCommitActiveDrag(commit: true);
    }

    private void CancelOrCommitActiveDrag(bool commit)
    {
        if (_dragSession is null)
            return;

        var session = _dragSession;
        _dragSession = null;
        if (Capture)
            Capture = false;

        if (!commit)
        {
            _doc.RestoreLines(session.InitialLines);
            LiveValueUpdated?.Invoke(this, EventArgs.Empty);
            Invalidate();
            return;
        }

        var changes = new List<StyleKeyChange>();
        foreach (var kv in session.InitialKeys)
        {
            var cur = _doc.GetEntry("Styles", kv.Key);
            var def = StyleSchema.Find("Styles", kv.Key);
            changes.Add(new StyleKeyChange(
                "Styles",
                kv.Key,
                kv.Value.OldEnabled,
                kv.Value.OldRaw,
                cur.IsEnabled,
                cur.IsPresent ? cur.Value : (def?.DefaultRawValue ?? ""),
                def?.Description,
                kv.Value.OldPresent));
        }

        var effective = changes
            .Where(c => c.OldEnabled != c.NewEnabled || !string.Equals(c.OldValue, c.NewValue, StringComparison.Ordinal))
            .ToList();

        if (effective.Count > 0)
            DragEditCommitted?.Invoke(this, new UndoAction($"ドラッグ調整: {session.Element.DisplayName}", effective));

        Invalidate();
    }

    private void StartDrag(DesignElement element, DragHandleKind handle, Point startMouse)
    {
        var b = element.DragBinding!;
        var keys = new List<string>();

        if (handle is DragHandleKind.Right or DragHandleKind.BottomRight)
        {
            if (b.WidthKey is not null) keys.Add(b.WidthKey);
            else if (b.RightKey is not null) keys.Add(b.RightKey);
        }
        if (handle is DragHandleKind.Bottom or DragHandleKind.BottomRight)
        {
            if (b.HeightKey is not null) keys.Add(b.HeightKey);
            else if (b.BottomKey is not null) keys.Add(b.BottomKey);
        }
        if (handle == DragHandleKind.Left && b.LeftKey is not null)
            keys.Add(b.LeftKey);
        if (handle == DragHandleKind.Top && b.TopKey is not null)
            keys.Add(b.TopKey);

        if (keys.Count == 0)
            return;

        var metrics = new StyleMetrics(_doc, _previewDpi);
        var initial = new Dictionary<string, (bool OldPresent, bool OldEnabled, string OldRaw, int StartVal, string Unit)>(StringComparer.OrdinalIgnoreCase);

        foreach (var key in keys)
        {
            var entry = _doc.GetEntry("Styles", key);
            var def = StyleSchema.Find("Styles", key);
            var oldRaw = entry.IsPresent ? entry.Value : (def?.DefaultRawValue ?? "0");
            // Parse starting value from the currently rendered effective value
            var effectiveRaw = entry.IsEnabled ? entry.Value : (def?.DefaultRawValue ?? oldRaw);
            var (val, unit) = StyleSchema.ParseDimension(effectiveRaw);
            initial[key] = (entry.IsPresent, entry.IsEnabled, oldRaw, val, unit);
        }

        _dragSession = new ActiveDragSession
        {
            Element = element,
            Handle = handle,
            StartMouse = startMouse,
            EffectiveDpi = metrics.EffectiveDpi,
            InitialLines = _doc.CaptureLines(),
            InitialKeys = initial
        };
        Capture = true;
    }

    private void UpdateActiveDrag(Point currentMouse)
    {
        var s = _dragSession!;
        var b = s.Element.DragBinding!;
        int dx = currentMouse.X - s.StartMouse.X;
        int dy = currentMouse.Y - s.StartMouse.Y;
        bool snap4 = (ModifierKeys & Keys.Shift) != 0;

        var statusParts = new List<string>();
        _doc.RestoreLines(s.InitialLines);

        void ApplyDelta(string key, int pixelDelta, bool isMarginKey)
        {
            if (!s.InitialKeys.TryGetValue(key, out var init))
                return;

            bool isHeight = key == b.HeightKey;
            int minPx = isMarginKey ? (b.MarginMinValue ?? b.MinValue) : isHeight ? (b.HeightMinValue ?? b.MinValue) : b.MinValue;
            int maxPx = isMarginKey ? (b.MarginMaxValue ?? b.MaxValue) : isHeight ? (b.HeightMaxValue ?? b.MaxValue) : b.MaxValue;

            // Scene limits are rendered pixels; constrain the stored value in its own unit.
            int minVal = StyleMetrics.FromPixels(minPx, init.Unit, s.EffectiveDpi);
            int maxVal = StyleMetrics.FromPixels(maxPx, init.Unit, s.EffectiveDpi);
            if (StyleMetrics.ToPixels(minVal, init.Unit, s.EffectiveDpi) < minPx)
                minVal++;
            if (StyleMetrics.ToPixels(maxVal, init.Unit, s.EffectiveDpi) > maxPx)
                maxVal--;
            maxVal = Math.Max(minVal, maxVal);

            int unitDelta = StyleMetrics.FromPixels(pixelDelta, init.Unit, s.EffectiveDpi);
            if (unitDelta == 0)
                return;
            int rawNext = init.StartVal + unitDelta;
            if (snap4)
                rawNext = (int)Math.Round(rawNext / 4.0) * 4;
            int nextVal = Math.Clamp(rawNext, minVal, maxVal);
            if (nextVal == init.StartVal)
                return;

            var formatted = StyleSchema.FormatDimension(nextVal, init.Unit);
            var def = StyleSchema.Find("Styles", key);
            _doc.SetEntry("Styles", key, enabled: true, value: formatted, commentAbove: def?.Description);
            statusParts.Add($"{key} = {formatted}");
        }

        if (s.Handle is DragHandleKind.Right or DragHandleKind.BottomRight)
        {
            if (b.WidthKey is not null) ApplyDelta(b.WidthKey, dx, isMarginKey: false);
            else if (b.RightKey is not null) ApplyDelta(b.RightKey, b.InvertRight ? -dx : dx, isMarginKey: true);
        }
        if (s.Handle is DragHandleKind.Bottom or DragHandleKind.BottomRight)
        {
            if (b.HeightKey is not null) ApplyDelta(b.HeightKey, dy, isMarginKey: false);
            else if (b.BottomKey is not null) ApplyDelta(b.BottomKey, b.InvertBottom ? -dy : dy, isMarginKey: true);
        }
        if (s.Handle == DragHandleKind.Left && b.LeftKey is not null)
            ApplyDelta(b.LeftKey, dx, isMarginKey: true);
        if (s.Handle == DragHandleKind.Top && b.TopKey is not null)
            ApplyDelta(b.TopKey, dy, isMarginKey: true);

        s.LiveStatusText = string.Join("  |  ", statusParts);
        Invalidate();
        LiveValueUpdated?.Invoke(this, EventArgs.Empty);
    }

    private DesignElement? HitTest(Point pt)
    {
        DesignElement? best = null;
        foreach (var el in _elements)
        {
            if (el.Bounds.Contains(pt) || el.MarginRect.Contains(pt))
            {
                if (best is null || el.Depth >= best.Depth)
                    best = el;
            }
        }
        return best;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        DrawCanvasBackground(g);

        var metrics = new StyleMetrics(_doc, _previewDpi);
        _elements = [];

        var state = g.Save();
        if (_zoomPercent != 100)
        {
            float cx = Width / 2f;
            float cy = (Height + 22) / 2f;
            g.TranslateTransform(cx, cy);
            g.ScaleTransform(ZoomScale, ZoomScale);
            g.TranslateTransform(-cx, -cy);
        }

        switch (_scene)
        {
            case PreviewScene.MainWindow:
                DrawMainWindowScene(g, metrics);
                break;
            case PreviewScene.Panel:
                DrawPanelScene(g, metrics);
                break;
            case PreviewScene.Osd:
                DrawOsdScene(g, metrics);
                break;
            case PreviewScene.ProgramGuide:
                DrawProgramGuideScene(g, metrics);
                break;
            case PreviewScene.HomeDisplay:
                DrawHomeDisplayScene(g, metrics);
                break;
        }

        DrawOverlays(g);
        g.Restore(state);
        DrawSelectionTag(g);
        DrawHudInfo(g, metrics);
    }

    private void DrawMainWindowScene(Graphics g, StyleMetrics metrics)
    {
        int pad = 28;
        int availW = Math.Max(320, Width - pad * 2);
        int availH = Math.Max(220, Height - pad * 2 - 24);
        int winW = Math.Min(availW, 660);
        int winH = Math.Min(availH, 420);
        int winX = (Width - winW) / 2;
        int winY = Math.Max(pad + 12, (Height - winH) / 2);

        var winRect = new Rectangle(winX, winY, winW, winH);
        var resizeMargin = metrics.GetMargins("main-window.resizing-margin");
        var cornerStyle = metrics.GetString("main-window.corner.style", "");
        int cornerRadius = cornerStyle.ToLowerInvariant() switch
        {
            "round" => 10,
            "small-round" => 5,
            _ => 0
        };

        var winInnerRect = new Rectangle(
            winRect.Left + Math.Min(resizeMargin.Left, 24),
            winRect.Top + Math.Min(resizeMargin.Top, 24),
            Math.Max(100, winRect.Width - Math.Min(resizeMargin.Horizontal, 48)),
            Math.Max(100, winRect.Height - Math.Min(resizeMargin.Vertical, 48)));

        _elements.Add(new DesignElement
        {
            Id = "main-window",
            DisplayName = "メインウィンドウ枠 / 角丸",
            Category = "メインウィンドウ",
            Depth = 0,
            MarginRect = winRect,
            Bounds = winRect,
            ContentRect = winInnerRect,
            RelatedKeys =
            [
                "main-window.corner.style",
                "main-window.allow-dark-mode",
                "main-window.resizing-margin.left",
                "main-window.resizing-margin.top",
                "main-window.resizing-margin.right",
                "main-window.resizing-margin.bottom"
            ],
            DragBinding = new ElementDragBinding
            {
                LeftKey = "main-window.resizing-margin.left",
                TopKey = "main-window.resizing-margin.top",
                RightKey = "main-window.resizing-margin.right",
                BottomKey = "main-window.resizing-margin.bottom",
                InvertRight = true,
                InvertBottom = true,
                MinValue = 0,
                MaxValue = 32
            }
        });

        using (var shadowPath = CreateRoundedRectPath(new Rectangle(winRect.X + 4, winRect.Y + 6, winRect.Width, winRect.Height), cornerRadius))
        using (var shadowBrush = new SolidBrush(Color.FromArgb(90, 0, 0, 0)))
            g.FillPath(shadowBrush, shadowPath);

        using (var winPath = CreateRoundedRectPath(winRect, cornerRadius))
        {
            using var prevClip = g.Clip;
            g.SetClip(winPath, CombineMode.Intersect);

            using (var baseBrush = new SolidBrush(Color.FromArgb(0x12, 0x12, 0x16)))
                g.FillRectangle(baseBrush, winRect);

            var titleBarRect = DrawTitleBar(g, winRect, metrics);
            var statusBarRect = DrawStatusBar(g, winRect, metrics);

            int midTop = titleBarRect.Bottom;
            int midHeight = Math.Max(40, statusBarRect.Top - midTop);
            int videoLeft = winRect.Left;

            if (_showSideBar)
            {
                var sideBarRect = DrawSideBar(g, new Rectangle(winRect.Left, midTop, 0, midHeight), metrics);
                videoLeft = sideBarRect.Right;
            }

            var screenOuter = new Rectangle(videoLeft, midTop, Math.Max(40, winRect.Right - videoLeft), midHeight);
            DrawScreenAndNotification(g, screenOuter, metrics);

            g.Clip = prevClip;

            using var framePen = new Pen(_colors.WindowFrame, 1.5f);
            g.DrawPath(framePen, winPath);
        }
    }

    private Rectangle DrawTitleBar(Graphics g, Rectangle winRect, StyleMetrics m)
    {
        var tbPad = m.GetMargins("title-bar.padding");
        var iconMargin = m.GetMargins("title-bar.icon.margin");
        int iconW = Math.Clamp(m.GetPx("title-bar.icon.width", 16), 8, 48);
        int iconH = Math.Clamp(m.GetPx("title-bar.icon.height", 16), 8, 48);

        var labelMargin = m.GetMargins("title-bar.label.margin");
        int labelExtraH = Math.Clamp(m.GetPx("title-bar.label.extra-height", 4), 0, 32);

        int btnIconW = Math.Clamp(m.GetPx("title-bar.button.icon.width", 12), 6, 36);
        int btnIconH = Math.Clamp(m.GetPx("title-bar.button.icon.height", 12), 6, 36);
        var btnPad = m.GetMargins("title-bar.button.padding");

        int fontPx = Math.Max(11, StyleMetrics.ToPixels(12, "", m.EffectiveDpi));
        int labelH = fontPx + labelExtraH;
        int btnW = btnIconW + btnPad.Horizontal;
        int btnH = btnIconH + btnPad.Vertical;

        int contentH = Math.Max(
            Math.Max(iconH + iconMargin.Vertical, labelH + labelMargin.Vertical),
            btnH);
        int tbHeight = Math.Clamp(contentH + tbPad.Vertical, 20, 96);

        var tbRect = new Rectangle(winRect.Left, winRect.Top, winRect.Width, tbHeight);
        var tbContent = new Rectangle(
            tbRect.Left + tbPad.Left,
            tbRect.Top + tbPad.Top,
            Math.Max(10, tbRect.Width - tbPad.Horizontal),
            Math.Max(10, tbRect.Height - tbPad.Vertical));

        using (var brush = new LinearGradientBrush(tbRect, _colors.TitleBarBack1, _colors.TitleBarBack2, LinearGradientMode.Vertical))
            g.FillRectangle(brush, tbRect);

        using (var borderPen = new Pen(_colors.TitleBarBorder, 1))
            g.DrawLine(borderPen, tbRect.Left, tbRect.Bottom - 1, tbRect.Right, tbRect.Bottom - 1);

        _elements.Add(new DesignElement
        {
            Id = "title-bar",
            DisplayName = "タイトルバー",
            Category = "タイトルバー",
            Depth = 1,
            MarginRect = tbRect,
            Bounds = tbRect,
            ContentRect = tbContent,
            RelatedKeys =
            [
                "title-bar.padding.left",
                "title-bar.padding.top",
                "title-bar.padding.right",
                "title-bar.padding.bottom"
            ],
            DragBinding = new ElementDragBinding
            {
                LeftKey = "title-bar.padding.left",
                TopKey = "title-bar.padding.top",
                RightKey = "title-bar.padding.right",
                BottomKey = "title-bar.padding.bottom",
                InvertRight = true,
                InvertBottom = true,
                MinValue = 0,
                MaxValue = 32
            }
        });

        int iconOuterX = tbContent.Left;
        int iconOuterY = tbContent.Top + (tbContent.Height - (iconH + iconMargin.Vertical)) / 2;
        var iconMarginRect = new Rectangle(iconOuterX, iconOuterY, iconW + iconMargin.Horizontal, iconH + iconMargin.Vertical);
        var iconRect = new Rectangle(iconOuterX + iconMargin.Left, iconOuterY + iconMargin.Top, iconW, iconH);

        using (var iconBrush = new SolidBrush(_colors.StatusHighlight))
            g.FillRectangle(iconBrush, iconRect);
        using (var iconPen = new Pen(_colors.TitleBarIcon, 1))
            g.DrawRectangle(iconPen, iconRect);

        _elements.Add(new DesignElement
        {
            Id = "title-bar.icon",
            DisplayName = "タイトルバー アイコン",
            Category = "タイトルバー",
            Depth = 2,
            MarginRect = iconMarginRect,
            Bounds = iconRect,
            ContentRect = iconRect,
            RelatedKeys =
            [
                "title-bar.icon.width",
                "title-bar.icon.height",
                "title-bar.icon.margin.left",
                "title-bar.icon.margin.top",
                "title-bar.icon.margin.right",
                "title-bar.icon.margin.bottom"
            ],
            DragBinding = new ElementDragBinding
            {
                WidthKey = "title-bar.icon.width",
                HeightKey = "title-bar.icon.height",
                LeftKey = "title-bar.icon.margin.left",
                TopKey = "title-bar.icon.margin.top",
                MinValue = 8,
                MaxValue = 48,
                MarginMinValue = 0,
                MarginMaxValue = 32
            }
        });

        int totalBtnsW = btnW * 3;
        int btnsStartX = Math.Max(iconMarginRect.Right + 8, tbContent.Right - totalBtnsW);
        int btnY = tbContent.Top + (tbContent.Height - btnH) / 2;

        var allBtnsRect = new Rectangle(btnsStartX, btnY, totalBtnsW, btnH);
        var firstBtnContent = new Rectangle(btnsStartX + btnPad.Left, btnY + btnPad.Top, btnIconW, btnIconH);

        for (int i = 0; i < 3; i++)
        {
            var bRect = new Rectangle(btnsStartX + i * btnW, btnY, btnW, btnH);
            var bGlyph = new Rectangle(bRect.Left + btnPad.Left, bRect.Top + btnPad.Top, btnIconW, btnIconH);
            DrawTitleBarGlyph(g, bGlyph, i, _colors.TitleBarIcon);
        }

        _elements.Add(new DesignElement
        {
            Id = "title-bar.button",
            DisplayName = "タイトルバー ボタン",
            Category = "タイトルバー",
            Depth = 2,
            MarginRect = allBtnsRect,
            Bounds = allBtnsRect,
            ContentRect = firstBtnContent,
            RelatedKeys =
            [
                "title-bar.button.icon.width",
                "title-bar.button.icon.height",
                "title-bar.button.padding.left",
                "title-bar.button.padding.top",
                "title-bar.button.padding.right",
                "title-bar.button.padding.bottom"
            ],
            DragBinding = new ElementDragBinding
            {
                WidthKey = "title-bar.button.icon.width",
                HeightKey = "title-bar.button.icon.height",
                MinValue = 6,
                MaxValue = 36
            }
        });

        int labelX = iconMarginRect.Right;
        int labelW = Math.Max(20, btnsStartX - labelX);
        int labelOuterY = tbContent.Top + (tbContent.Height - (labelH + labelMargin.Vertical)) / 2;
        var labelMarginRect = new Rectangle(labelX, labelOuterY, labelW, labelH + labelMargin.Vertical);
        var labelRect = new Rectangle(
            labelX + labelMargin.Left,
            labelOuterY + labelMargin.Top,
            Math.Max(10, labelW - labelMargin.Horizontal),
            labelH);

        using (var font = new Font("Yu Gothic UI", Math.Max(8f, fontPx * 0.72f), GraphicsUnit.Point))
        using (var textBrush = new SolidBrush(_colors.TitleBarText))
        using (var sf = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
        {
            g.DrawString("101: NHK BS / 12:00～12:30 ニュース - TVTest", font, textBrush, labelRect, sf);
        }

        _elements.Add(new DesignElement
        {
            Id = "title-bar.label",
            DisplayName = "タイトルバー ラベル",
            Category = "タイトルバー",
            Depth = 2,
            MarginRect = labelMarginRect,
            Bounds = labelRect,
            ContentRect = labelRect,
            RelatedKeys =
            [
                "title-bar.label.margin.left",
                "title-bar.label.margin.top",
                "title-bar.label.margin.right",
                "title-bar.label.margin.bottom",
                "title-bar.label.extra-height"
            ],
            DragBinding = new ElementDragBinding
            {
                LeftKey = "title-bar.label.margin.left",
                TopKey = "title-bar.label.margin.top",
                BottomKey = "title-bar.label.extra-height",
                MinValue = 0,
                MaxValue = 32
            }
        });

        return tbRect;
    }

    private static void DrawTitleBarGlyph(Graphics g, Rectangle r, int index, Color color)
    {
        using var pen = new Pen(color, 1.4f);
        int pad = Math.Max(1, r.Width / 6);
        var gr = Rectangle.Inflate(r, -pad, -pad);
        if (gr.Width < 4 || gr.Height < 4)
            gr = r;

        switch (index)
        {
            case 0:
                g.DrawLine(pen, gr.Left, gr.Bottom - 2, gr.Right, gr.Bottom - 2);
                break;
            case 1:
                g.DrawRectangle(pen, gr);
                break;
            case 2:
                g.DrawLine(pen, gr.Left, gr.Top, gr.Right, gr.Bottom);
                g.DrawLine(pen, gr.Right, gr.Top, gr.Left, gr.Bottom);
                break;
        }
    }

    private Rectangle DrawSideBar(Graphics g, Rectangle area, StyleMetrics m)
    {
        int iconW = Math.Clamp(m.GetPx("side-bar.item.icon.width", 16), 8, 48);
        int iconH = Math.Clamp(m.GetPx("side-bar.item.icon.height", 16), 8, 48);
        var itemPad = m.GetMargins("side-bar.item.padding");
        int sepW = Math.Clamp(m.GetPx("side-bar.separator.width", 8), 2, 32);

        int itemW = iconW + itemPad.Horizontal;
        int itemH = iconH + itemPad.Vertical;
        int barW = Math.Clamp(itemW + 2, 18, 80);

        var barRect = new Rectangle(area.Left, area.Top, barW, area.Height);
        using (var brush = new LinearGradientBrush(barRect, _colors.SideBarBack1, _colors.SideBarBack2, LinearGradientMode.Horizontal))
            g.FillRectangle(brush, barRect);

        using (var borderPen = new Pen(_colors.SideBarBorder, 1))
            g.DrawLine(borderPen, barRect.Right - 1, barRect.Top, barRect.Right - 1, barRect.Bottom);

        _elements.Add(new DesignElement
        {
            Id = "side-bar",
            DisplayName = "サイドバー",
            Category = "サイドバー",
            Depth = 1,
            MarginRect = barRect,
            Bounds = barRect,
            ContentRect = barRect,
            RelatedKeys =
            [
                "side-bar.item.icon.width",
                "side-bar.item.icon.height",
                "side-bar.item.padding.left",
                "side-bar.item.padding.top",
                "side-bar.item.padding.right",
                "side-bar.item.padding.bottom",
                "side-bar.separator.width"
            ]
        });

        int y = barRect.Top + 4;
        for (int i = 0; i < 4; i++)
        {
            if (i == 2)
            {
                var sepRect = new Rectangle(barRect.Left + 2, y, barRect.Width - 4, sepW);
                using var sepPen = new Pen(_colors.SideBarBorder, 1);
                g.DrawLine(sepPen, sepRect.Left + 2, sepRect.Top + sepRect.Height / 2, sepRect.Right - 2, sepRect.Top + sepRect.Height / 2);

                _elements.Add(new DesignElement
                {
                    Id = "side-bar.separator",
                    DisplayName = "サイドバー 区切り線",
                    Category = "サイドバー",
                    Depth = 2,
                    MarginRect = sepRect,
                    Bounds = sepRect,
                    ContentRect = sepRect,
                    RelatedKeys = ["side-bar.separator.width"],
                    DragBinding = new ElementDragBinding
                    {
                        HeightKey = "side-bar.separator.width",
                        MinValue = 2,
                        MaxValue = 32
                    }
                });
                y += sepW;
            }

            if (y + itemH > barRect.Bottom)
                break;

            int clampedItemW = Math.Min(itemW, barRect.Width - 2);
            var itemRect = new Rectangle(barRect.Left + 1, y, clampedItemW, itemH);
            int clampedIconW = Math.Max(4, Math.Min(iconW, clampedItemW - itemPad.Left - 1));
            var iconRect = new Rectangle(itemRect.Left + itemPad.Left, itemRect.Top + itemPad.Top, clampedIconW, iconH);
            using (var pen = new Pen(_colors.SideBarIcon, 1.3f))
                g.DrawRectangle(pen, iconRect);

            if (i == 0)
            {
                _elements.Add(new DesignElement
                {
                    Id = "side-bar.item",
                    DisplayName = "サイドバー アイコン項目",
                    Category = "サイドバー",
                    Depth = 2,
                    MarginRect = itemRect,
                    Bounds = itemRect,
                    ContentRect = iconRect,
                    RelatedKeys =
                    [
                        "side-bar.item.icon.width",
                        "side-bar.item.icon.height",
                        "side-bar.item.padding.left",
                        "side-bar.item.padding.top",
                        "side-bar.item.padding.right",
                        "side-bar.item.padding.bottom"
                    ],
                    DragBinding = new ElementDragBinding
                    {
                        WidthKey = "side-bar.item.icon.width",
                        HeightKey = "side-bar.item.icon.height",
                        MinValue = 8,
                        MaxValue = 48
                    }
                });
            }

            y += itemH + 2;
        }

        return barRect;
    }

    private Rectangle DrawStatusBar(Graphics g, Rectangle winRect, StyleMetrics m)
    {
        var itemPad = m.GetMargins("status-bar.item.padding");
        int textExtraH = Math.Clamp(m.GetPx("status-bar.item.text.extra-height", 4), 0, 32);
        int iconH = Math.Clamp(m.GetPx("status-bar.item.icon.height", 16), 8, 48);

        int volBarH = Math.Clamp(m.GetPx("status-bar.volume.bar.height", 8), 2, 32);
        var volPad = m.GetMargins("status-bar.volume.bar.padding");
        int volBorder = Math.Clamp(m.GetPx("status-bar.volume.bar.border.width", 1), 0, 8);

        int fontPx = Math.Max(11, StyleMetrics.ToPixels(12, "", m.EffectiveDpi));
        int textH = fontPx + textExtraH;
        int itemH = Math.Max(Math.Max(textH, iconH), volBarH + volPad.Vertical + volBorder * 2) + itemPad.Vertical;
        int barH = Math.Clamp(itemH, 20, 84);

        var barRect = new Rectangle(winRect.Left, winRect.Bottom - barH, winRect.Width, barH);
        using (var brush = new LinearGradientBrush(barRect, _colors.StatusBack1, _colors.StatusBack2, LinearGradientMode.Vertical))
            g.FillRectangle(brush, barRect);
        using (var borderPen = new Pen(_colors.StatusBorder, 1))
            g.DrawLine(borderPen, barRect.Left, barRect.Top, barRect.Right, barRect.Top);

        _elements.Add(new DesignElement
        {
            Id = "status-bar",
            DisplayName = "ステータスバー",
            Category = "ステータスバー",
            Depth = 1,
            MarginRect = barRect,
            Bounds = barRect,
            ContentRect = barRect,
            RelatedKeys =
            [
                "status-bar.item.padding.left",
                "status-bar.item.padding.top",
                "status-bar.item.padding.right",
                "status-bar.item.padding.bottom",
                "status-bar.item.text.extra-height",
                "status-bar.item.icon.width",
                "status-bar.item.icon.height"
            ]
        });

        using var font = new Font("Yu Gothic UI", Math.Max(8f, fontPx * 0.72f), GraphicsUnit.Point);
        using var textBrush = new SolidBrush(_colors.StatusText);
        using var sepPen = new Pen(_colors.StatusBorder, 1);
        using var sf = new StringFormat { LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter };

        int x = barRect.Left;
        int chW = 140;
        var chRect = new Rectangle(x, barRect.Top, chW, barRect.Height);
        var chContent = new Rectangle(chRect.Left + itemPad.Left, chRect.Top + itemPad.Top, Math.Max(10, chRect.Width - itemPad.Horizontal), Math.Max(10, chRect.Height - itemPad.Vertical));
        g.DrawString("101: NHK BS", font, textBrush, chContent, sf);
        g.DrawLine(sepPen, chRect.Right, barRect.Top + 2, chRect.Right, barRect.Bottom - 2);

        _elements.Add(new DesignElement
        {
            Id = "status-bar.item",
            DisplayName = "ステータスバー 項目",
            Category = "ステータスバー",
            Depth = 2,
            MarginRect = chRect,
            Bounds = chRect,
            ContentRect = chContent,
            RelatedKeys =
            [
                "status-bar.item.padding.left",
                "status-bar.item.padding.top",
                "status-bar.item.padding.right",
                "status-bar.item.padding.bottom",
                "status-bar.item.text.extra-height",
                "status-bar.item.icon.width",
                "status-bar.item.icon.height"
            ],
            DragBinding = new ElementDragBinding
            {
                LeftKey = "status-bar.item.padding.left",
                TopKey = "status-bar.item.padding.top",
                BottomKey = "status-bar.item.text.extra-height",
                MinValue = 0,
                MaxValue = 32
            }
        });
        x += chW;

        int volW = 110;
        var volItemRect = new Rectangle(x, barRect.Top, volW, barRect.Height);
        int totalBarH = volBarH + volPad.Vertical + volBorder * 2;
        var volOuter = new Rectangle(
            volItemRect.Left + itemPad.Left,
            volItemRect.Top + (volItemRect.Height - totalBarH) / 2,
            Math.Max(16, volItemRect.Width - itemPad.Horizontal),
            totalBarH);
        var volInner = new Rectangle(
            volOuter.Left + volBorder + volPad.Left,
            volOuter.Top + volBorder + volPad.Top,
            Math.Max(6, volOuter.Width - (volBorder * 2 + volPad.Horizontal)),
            Math.Max(2, volBarH));

        if (volBorder > 0)
        {
            using var vbPen = new Pen(_colors.StatusText, volBorder);
            g.DrawRectangle(vbPen, volOuter);
        }
        using (var fillBrush = new SolidBrush(_colors.StatusHighlight))
            g.FillRectangle(fillBrush, new Rectangle(volInner.Left, volInner.Top, volInner.Width * 65 / 100, volInner.Height));

        g.DrawLine(sepPen, volItemRect.Right, barRect.Top + 2, volItemRect.Right, barRect.Bottom - 2);

        _elements.Add(new DesignElement
        {
            Id = "status-bar.volume",
            DisplayName = "ステータスバー 音量バー",
            Category = "ステータスバー",
            Depth = 2,
            MarginRect = volItemRect,
            Bounds = volOuter,
            ContentRect = volInner,
            RelatedKeys =
            [
                "status-bar.volume.bar.height",
                "status-bar.volume.bar.padding.left",
                "status-bar.volume.bar.padding.top",
                "status-bar.volume.bar.padding.right",
                "status-bar.volume.bar.padding.bottom",
                "status-bar.volume.bar.border.width"
            ],
            DragBinding = new ElementDragBinding
            {
                HeightKey = "status-bar.volume.bar.height",
                MinValue = 2,
                MaxValue = 32
            }
        });
        x += volW;

        var restRect = new Rectangle(x + itemPad.Left, barRect.Top + itemPad.Top, Math.Max(10, barRect.Right - x - itemPad.Horizontal), Math.Max(10, barRect.Height - itemPad.Vertical));
        g.DrawString("Stereo   |   1920 x 1080 (50%)   |   12:00:00", font, textBrush, restRect, sf);

        return barRect;
    }

    private void DrawScreenAndNotification(Graphics g, Rectangle screenOuter, StyleMetrics m)
    {
        var screenMargin = m.GetMargins("screen.margin");
        var videoRect = new Rectangle(
            screenOuter.Left + Math.Min(screenMargin.Left, 48),
            screenOuter.Top + Math.Min(screenMargin.Top, 48),
            Math.Max(20, screenOuter.Width - Math.Min(screenMargin.Horizontal, 96)),
            Math.Max(20, screenOuter.Height - Math.Min(screenMargin.Vertical, 96)));

        using (var borderBrush = new SolidBrush(_colors.ScreenBorder))
            g.FillRectangle(borderBrush, screenOuter);

        using (var bgBrush = new LinearGradientBrush(videoRect, Color.FromArgb(24, 34, 52), Color.FromArgb(14, 18, 28), LinearGradientMode.ForwardDiagonal))
            g.FillRectangle(bgBrush, videoRect);

        using (var font = new Font("Yu Gothic UI", 11f, FontStyle.Regular))
        using (var textBrush = new SolidBrush(Color.FromArgb(110, 220, 230, 245)))
        using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
        {
            g.DrawString("TV 映像表示エリア (プレビュー)", font, textBrush, videoRect, sf);
        }

        _elements.Add(new DesignElement
        {
            Id = "screen",
            DisplayName = "画面 (映像エリア余白)",
            Category = "画面",
            Depth = 1,
            MarginRect = screenOuter,
            Bounds = screenOuter,
            ContentRect = videoRect,
            RelatedKeys =
            [
                "screen.margin.left",
                "screen.margin.top",
                "screen.margin.right",
                "screen.margin.bottom"
            ],
            DragBinding = new ElementDragBinding
            {
                LeftKey = "screen.margin.left",
                TopKey = "screen.margin.top",
                RightKey = "screen.margin.right",
                BottomKey = "screen.margin.bottom",
                InvertRight = true,
                InvertBottom = true,
                MinValue = 0,
                MaxValue = 48
            }
        });

        if (!_showNotificationBar)
            return;

        var nbPad = m.GetMargins("notification-bar.padding");
        int nbIconW = Math.Clamp(m.GetPx("notification-bar.icon.width", 16), 8, 48);
        int nbIconH = Math.Clamp(m.GetPx("notification-bar.icon.height", 16), 8, 48);
        var nbIconMargin = m.GetMargins("notification-bar.icon.margin");
        var nbTextMargin = m.GetMargins("notification-bar.text.margin");
        int nbExtraH = Math.Clamp(m.GetPx("notification-bar.text.extra-height", 4), 0, 32);

        int fontPx = Math.Max(11, StyleMetrics.ToPixels(13, "", m.EffectiveDpi));
        int nbContentH = Math.Max(nbIconH + nbIconMargin.Vertical, fontPx + nbExtraH + nbTextMargin.Vertical);
        int nbH = Math.Clamp(nbContentH + nbPad.Vertical, 20, 72);

        var nbRect = new Rectangle(videoRect.Left, videoRect.Top, videoRect.Width, nbH);
        var nbContent = new Rectangle(
            nbRect.Left + nbPad.Left,
            nbRect.Top + nbPad.Top,
            Math.Max(10, nbRect.Width - nbPad.Horizontal),
            Math.Max(10, nbRect.Height - nbPad.Vertical));

        using (var nbBrush = new SolidBrush(Color.FromArgb(215, _colors.NotificationBarBack1)))
            g.FillRectangle(nbBrush, nbRect);

        var nbIconRect = new Rectangle(
            nbContent.Left + nbIconMargin.Left,
            nbContent.Top + (nbContent.Height - nbIconH) / 2,
            nbIconW,
            nbIconH);
        using (var iconBrush = new SolidBrush(_colors.StatusHighlight))
            g.FillEllipse(iconBrush, nbIconRect);

        var nbTextRect = new Rectangle(
            nbIconRect.Right + nbIconMargin.Right + nbTextMargin.Left,
            nbContent.Top + nbTextMargin.Top,
            Math.Max(10, nbContent.Right - (nbIconRect.Right + nbIconMargin.Right + nbTextMargin.Left) - nbTextMargin.Right),
            Math.Max(10, nbContent.Height - nbTextMargin.Vertical));

        using (var nbFont = new Font("Yu Gothic UI", Math.Max(8f, fontPx * 0.72f), GraphicsUnit.Point))
        using (var nbTextBrush = new SolidBrush(_colors.NotificationBarText))
        using (var sf = new StringFormat { LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter })
        {
            g.DrawString("通知バー: 番組が切り替わりました - ニュース", nbFont, nbTextBrush, nbTextRect, sf);
        }

        _elements.Add(new DesignElement
        {
            Id = "notification-bar",
            DisplayName = "通知バー",
            Category = "通知バー",
            Depth = 2,
            MarginRect = nbRect,
            Bounds = nbRect,
            ContentRect = nbContent,
            RelatedKeys =
            [
                "notification-bar.padding.left",
                "notification-bar.padding.top",
                "notification-bar.padding.right",
                "notification-bar.padding.bottom",
                "notification-bar.icon.width",
                "notification-bar.icon.height",
                "notification-bar.icon.margin.left",
                "notification-bar.icon.margin.top",
                "notification-bar.icon.margin.right",
                "notification-bar.icon.margin.bottom",
                "notification-bar.text.margin.left",
                "notification-bar.text.margin.top",
                "notification-bar.text.margin.right",
                "notification-bar.text.margin.bottom",
                "notification-bar.text.extra-height"
            ],
            DragBinding = new ElementDragBinding
            {
                LeftKey = "notification-bar.padding.left",
                TopKey = "notification-bar.padding.top",
                BottomKey = "notification-bar.text.extra-height",
                MinValue = 0,
                MaxValue = 32
            }
        });
    }

    private void DrawOverlays(Graphics g)
    {
        var hovered = _elements.FirstOrDefault(e => e.Id == _hoveredElementId);
        var selected = _elements.FirstOrDefault(e => e.Id == _selectedElementId);

        if (hovered is not null && hovered.Id != _selectedElementId)
        {
            using var hoverPen = new Pen(Color.FromArgb(180, 120, 200, 255), 1.5f) { DashStyle = DashStyle.Dash };
            g.DrawRectangle(hoverPen, hovered.Bounds);
        }

        if (selected is null)
            return;

        if (_showBoxModel)
        {
            if (selected.MarginRect != selected.Bounds)
            {
                using var marginRegion = new Region(selected.MarginRect);
                marginRegion.Exclude(selected.Bounds);
                using var marginBrush = new SolidBrush(Color.FromArgb(85, 255, 160, 40));
                g.FillRegion(marginBrush, marginRegion);
            }

            if (selected.Bounds != selected.ContentRect && selected.ContentRect.Width > 0 && selected.ContentRect.Height > 0)
            {
                using var padRegion = new Region(selected.Bounds);
                padRegion.Exclude(selected.ContentRect);
                using var padBrush = new SolidBrush(Color.FromArgb(85, 75, 210, 120));
                g.FillRegion(padBrush, padRegion);
            }
        }

        using (var selPen = new Pen(Color.FromArgb(0x00, 0xBC, 0xF2), 2f))
            g.DrawRectangle(selPen, selected.Bounds);

        // Draw interactive drag handles (highlighted in gold/white if draggable)
        using (var handleBrush = new SolidBrush(Color.FromArgb(0xFF, 0xD8, 0x4D)))
        using (var handlePen = new Pen(Color.FromArgb(0x00, 0x5A, 0x9E), 1.2f))
        {
            foreach (var (_, rect) in GetHandlesForElement(selected))
            {
                g.FillRectangle(handleBrush, rect);
                g.DrawRectangle(handlePen, rect);
            }
        }
    }

    private void DrawSelectionTag(Graphics g)
    {
        var selected = _elements.FirstOrDefault(e => e.Id == _selectedElementId);
        if (selected is null)
            return;

        var tagText = _dragSession is not null && !string.IsNullOrEmpty(_dragSession.LiveStatusText)
            ? $"ドラッグ中: {_dragSession.LiveStatusText}  (Shift: 4刻み)"
            : $"{selected.DisplayName}  ({selected.Bounds.Width} × {selected.Bounds.Height} px)" +
              (selected.DragBinding?.HasAnyHandle == true ? "  [黄ハンドルでドラッグ調整可]" : "");

        var clientTopLeft = LogicalToClient(new Point(selected.Bounds.Left, selected.Bounds.Top));
        var clientBottomLeft = LogicalToClient(new Point(selected.Bounds.Left, selected.Bounds.Bottom));

        using var tagFont = new Font("Yu Gothic UI", 8.5f, FontStyle.Bold);
        var textSize = g.MeasureString(tagText, tagFont);
        int tagX = Math.Clamp(clientTopLeft.X, 8, Math.Max(8, Width - (int)textSize.Width - 16));
        int tagY = clientTopLeft.Y - (int)textSize.Height - 8;
        if (tagY < 24)
            tagY = Math.Clamp(clientBottomLeft.Y + 6, 24, Math.Max(24, Height - (int)textSize.Height - 8));

        var tagRect = new Rectangle(tagX, tagY, (int)textSize.Width + 10, (int)textSize.Height + 4);
        using (var tagBg = new SolidBrush(_dragSession is not null ? Color.FromArgb(235, 195, 120, 0) : Color.FromArgb(220, 0, 110, 185)))
            g.FillRectangle(tagBg, tagRect);
        using (var tagFg = new SolidBrush(Color.White))
            g.DrawString(tagText, tagFont, tagFg, tagRect.Left + 5, tagRect.Top + 2);
    }

    private void DrawHudInfo(Graphics g, StyleMetrics m)
    {
        var forcedDpi = m.GetForcedDpiFromSettings();
        var dpiNote = forcedDpi.HasValue
            ? $"DPI: {forcedDpi.Value} ([Settings] 固定)"
            : $"DPI: {_previewDpi} ({_previewDpi * 100 / 96}%)";

        var sceneName = _scene switch
        {
            PreviewScene.MainWindow => "メインウィンドウ",
            PreviewScene.Panel => "パネル",
            PreviewScene.Osd => "OSD",
            PreviewScene.ProgramGuide => "EPG 番組表",
            PreviewScene.HomeDisplay => "ホーム/チャンネル選択画面",
            _ => ""
        };

        var info = $"[{sceneName}]  {dpiNote}  |  ズーム: {_zoomPercent}% (Ctrl+ホイール)  |  配色: {_colors.SourceName}";

        using var font = new Font("Yu Gothic UI", 8.5f);
        using var bg = new SolidBrush(Color.FromArgb(175, 20, 20, 24));
        using var fg = new SolidBrush(Color.FromArgb(215, 225, 235));
        g.FillRectangle(bg, 0, 0, Width, 22);
        g.DrawString(info, font, fg, 8, 3);
    }

    private void DrawCanvasBackground(Graphics g)
    {
        using var bg = new SolidBrush(Color.FromArgb(30, 30, 34));
        g.FillRectangle(bg, ClientRectangle);

        using var gridPen = new Pen(Color.FromArgb(42, 42, 48), 1);
        const int step = 16;
        for (int x = 0; x < Width; x += step)
            g.DrawLine(gridPen, x, 0, x, Height);
        for (int y = 0; y < Height; y += step)
            g.DrawLine(gridPen, 0, y, Width, y);
    }

    private static GraphicsPath CreateRoundedRectPath(Rectangle rect, int radius)
    {
        var path = new GraphicsPath();
        if (radius <= 0)
        {
            path.AddRectangle(rect);
            return path;
        }

        int d = radius * 2;
        path.AddArc(rect.X, rect.Y, d, d, 180, 90);
        path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
        path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
        path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}
