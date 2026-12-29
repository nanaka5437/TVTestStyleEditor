using System.ComponentModel;
using System.Drawing.Drawing2D;
using TVTestStyleEditor.Models;

namespace TVTestStyleEditor.UI;

public sealed class PreviewCanvas : Control
{
    private StyleIniDocument _doc;
    private TVTestColorScheme _colors = TVTestColorScheme.CreateDefault();
    private List<DesignElement> _elements = [];
    private string? _selectedElementId;
    private string? _hoveredElementId;
    private int _previewDpi = 96;
    private bool _showSideBar = true;
    private bool _showNotificationBar = true;
    private bool _showBoxModel = true;

    public event EventHandler<DesignElement?>? ElementSelected;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int PreviewDpi
    {
        get => _previewDpi;
        set { _previewDpi = Math.Max(72, value); Invalidate(); }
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
        _doc = doc;
        _colors = colors;
        Invalidate();
    }

    public void SetColorScheme(TVTestColorScheme colors)
    {
        _colors = colors;
        Invalidate();
    }

    public void RefreshPreview()
    {
        Invalidate();
    }

    public void SelectElementById(string? elementId, bool raiseEvent = false)
    {
        if (_selectedElementId == elementId)
            return;
        _selectedElementId = elementId;
        Invalidate();
        if (raiseEvent)
            ElementSelected?.Invoke(this, _elements.FirstOrDefault(e => e.Id == elementId));
    }

    public void HighlightByKey(string? key)
    {
        if (string.IsNullOrEmpty(key))
            return;

        // Prefer deepest matching element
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

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var hit = HitTest(e.Location);
        var nextId = hit?.Id;
        if (nextId != _hoveredElementId)
        {
            _hoveredElementId = nextId;
            Cursor = hit is not null ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (_hoveredElementId is not null)
        {
            _hoveredElementId = null;
            Cursor = Cursors.Default;
            Invalidate();
        }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left)
            return;

        var hit = HitTest(e.Location);
        _selectedElementId = hit?.Id;
        Invalidate();
        ElementSelected?.Invoke(this, hit);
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

        // Compute simulated TVTest main window rect centered in canvas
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
            ]
        });

        // Drop shadow behind simulated window
        using (var shadowPath = CreateRoundedRectPath(new Rectangle(winRect.X + 4, winRect.Y + 6, winRect.Width, winRect.Height), cornerRadius))
        using (var shadowBrush = new SolidBrush(Color.FromArgb(90, 0, 0, 0)))
        {
            g.FillPath(shadowBrush, shadowPath);
        }

        // Clip entire window to corner radius
        using (var winPath = CreateRoundedRectPath(winRect, cornerRadius))
        {
            var prevClip = g.Clip;
            g.SetClip(winPath, CombineMode.Intersect);

            // Fill window base
            using (var baseBrush = new SolidBrush(Color.FromArgb(0x12, 0x12, 0x16)))
                g.FillRectangle(baseBrush, winRect);

            // 1. Title Bar
            var titleBarRect = DrawTitleBar(g, winRect, metrics);

            // 2. Status Bar (at bottom)
            var statusBarRect = DrawStatusBar(g, winRect, metrics);

            // Middle area (SideBar + Video Screen)
            int midTop = titleBarRect.Bottom;
            int midHeight = Math.Max(40, statusBarRect.Top - midTop);
            int videoLeft = winRect.Left;

            // 3. Side Bar (optional)
            if (_showSideBar)
            {
                var sideBarRect = DrawSideBar(g, new Rectangle(winRect.Left, midTop, 0, midHeight), metrics);
                videoLeft = sideBarRect.Right;
            }

            // 4. Video Screen + Notification Bar
            var screenOuter = new Rectangle(videoLeft, midTop, Math.Max(40, winRect.Right - videoLeft), midHeight);
            DrawScreenAndNotification(g, screenOuter, metrics);

            g.Clip = prevClip;

            // Window outer frame border
            using var framePen = new Pen(_colors.WindowFrame, 1.5f);
            g.DrawPath(framePen, winPath);
        }

        // Draw hover & selection Box Model overlays on top
        DrawOverlays(g);

        // Draw top HUD bar info
        DrawHudInfo(g, metrics);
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
            ]
        });

        // Icon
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
            ]
        });

        // Buttons (Minimize, Maximize, Close) on right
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
            ]
        });

        // Label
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
            ]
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
            case 0: // Minimize
                g.DrawLine(pen, gr.Left, gr.Bottom - 2, gr.Right, gr.Bottom - 2);
                break;
            case 1: // Maximize
                g.DrawRectangle(pen, gr);
                break;
            case 2: // Close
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
                    RelatedKeys = ["side-bar.separator.width"]
                });
                y += sepW;
            }

            if (y + itemH > barRect.Bottom)
                break;

            var itemRect = new Rectangle(barRect.Left + 1, y, itemW, itemH);
            var iconRect = new Rectangle(itemRect.Left + itemPad.Left, itemRect.Top + itemPad.Top, iconW, iconH);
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
                    ]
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
        int iconW = Math.Clamp(m.GetPx("status-bar.item.icon.width", 16), 8, 48);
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

        // Item 1: Channel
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
            ]
        });
        x += chW;

        // Item 2: Volume Bar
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
            ]
        });
        x += volW;

        // Item 3: Sample Rec/Resolution/Clock text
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

        // Subtle broadcast placeholder text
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
            ]
        });

        if (!_showNotificationBar)
            return;

        // Notification Bar at top of video area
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
            ]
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
            // Margin area (orange translucent)
            if (selected.MarginRect != selected.Bounds)
            {
                using var marginRegion = new Region(selected.MarginRect);
                marginRegion.Exclude(selected.Bounds);
                using var marginBrush = new SolidBrush(Color.FromArgb(85, 255, 160, 40));
                g.FillRegion(marginBrush, marginRegion);
            }

            // Padding area (green translucent)
            if (selected.Bounds != selected.ContentRect && selected.ContentRect.Width > 0 && selected.ContentRect.Height > 0)
            {
                using var padRegion = new Region(selected.Bounds);
                padRegion.Exclude(selected.ContentRect);
                using var padBrush = new SolidBrush(Color.FromArgb(85, 75, 210, 120));
                g.FillRegion(padBrush, padRegion);
            }
        }

        // Cyan selection outline + corner handles
        using (var selPen = new Pen(Color.FromArgb(0x00, 0xBC, 0xF2), 2f))
            g.DrawRectangle(selPen, selected.Bounds);

        using (var handleBrush = new SolidBrush(Color.White))
        using (var handlePen = new Pen(Color.FromArgb(0x00, 0x78, 0xD7), 1f))
        {
            var b = selected.Bounds;
            Point[] corners = [new(b.Left, b.Top), new(b.Right, b.Top), new(b.Left, b.Bottom), new(b.Right, b.Bottom)];
            foreach (var pt in corners)
            {
                var hr = new Rectangle(pt.X - 3, pt.Y - 3, 6, 6);
                g.FillRectangle(handleBrush, hr);
                g.DrawRectangle(handlePen, hr);
            }
        }

        // Floating dimension badge
        var tagText = $"{selected.DisplayName}  ({selected.Bounds.Width} × {selected.Bounds.Height} px)";
        using var tagFont = new Font("Yu Gothic UI", 8.5f, FontStyle.Bold);
        var textSize = g.MeasureString(tagText, tagFont);
        int tagX = Math.Clamp(selected.Bounds.Left, 8, Math.Max(8, Width - (int)textSize.Width - 16));
        int tagY = selected.Bounds.Top - (int)textSize.Height - 8;
        if (tagY < 24)
            tagY = Math.Min(Height - (int)textSize.Height - 8, selected.Bounds.Bottom + 6);

        var tagRect = new Rectangle(tagX, tagY, (int)textSize.Width + 10, (int)textSize.Height + 4);
        using (var tagBg = new SolidBrush(Color.FromArgb(220, 0, 110, 185)))
            g.FillRectangle(tagBg, tagRect);
        using (var tagFg = new SolidBrush(Color.White))
            g.DrawString(tagText, tagFont, tagFg, tagRect.Left + 5, tagRect.Top + 2);
    }

    private void DrawHudInfo(Graphics g, StyleMetrics m)
    {
        var forcedDpi = m.GetForcedDpiFromSettings();
        var dpiNote = forcedDpi.HasValue
            ? $"DPI: {forcedDpi.Value} ([Settings] DPI 固定)"
            : $"プレビュー DPI: {_previewDpi} ({_previewDpi * 100 / 96}%)";

        var info = $"{dpiNote}  |  配色: {_colors.SourceName}  |  パーツをクリックで選択・右ペイン連動";

        using var font = new Font("Yu Gothic UI", 8.5f);
        using var bg = new SolidBrush(Color.FromArgb(165, 20, 20, 24));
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
