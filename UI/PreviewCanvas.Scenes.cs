using System.Drawing.Drawing2D;
using TVTestStyleEditor.Models;

namespace TVTestStyleEditor.UI;

public sealed partial class PreviewCanvas
{
    private void DrawPanelScene(Graphics g, StyleMetrics m)
    {
        int w = Math.Min(Math.Max(280, Width - 80), 420);
        int h = Math.Min(Math.Max(260, Height - 80), 420);
        var panelRect = new Rectangle((Width - w) / 2, Math.Max(36, (Height - h) / 2), w, h);

        using (var bg = new SolidBrush(_colors.PanelBack))
            g.FillRectangle(bg, panelRect);
        using (var border = new Pen(_colors.WindowFrame, 1.5f))
            g.DrawRectangle(border, panelRect);

        // Panel Title Bar
        var titlePad = m.GetMargins("panel.title.padding");
        var labelMargin = m.GetMargins("panel.title.label.margin");
        int labelExtra = Math.Clamp(m.GetPx("panel.title.label.extra-height", 4), 0, 24);
        int btnIconW = Math.Clamp(m.GetPx("panel.title.button.icon.width", 12), 6, 32);
        int btnIconH = Math.Clamp(m.GetPx("panel.title.button.icon.height", 12), 6, 32);
        var btnPad = m.GetMargins("panel.title.button.padding");

        int fontPx = Math.Max(11, StyleMetrics.ToPixels(12, "", m.EffectiveDpi));
        int titleH = Math.Clamp(Math.Max(fontPx + labelExtra + labelMargin.Vertical, btnIconH + btnPad.Vertical) + titlePad.Vertical, 22, 64);
        var titleRect = new Rectangle(panelRect.Left, panelRect.Top, panelRect.Width, titleH);
        var titleContent = new Rectangle(titleRect.Left + titlePad.Left, titleRect.Top + titlePad.Top, Math.Max(10, titleRect.Width - titlePad.Horizontal), Math.Max(10, titleRect.Height - titlePad.Vertical));

        using (var tb = new SolidBrush(_colors.PanelTitleBack))
            g.FillRectangle(tb, titleRect);

        using var font = new Font("Yu Gothic UI", Math.Max(8f, fontPx * 0.72f), GraphicsUnit.Point);
        using var textBrush = new SolidBrush(_colors.PanelTitleText);
        using var sf = new StringFormat { LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter };

        g.DrawString("パネル - 番組表 / チャンネル", font, textBrush, new Rectangle(titleContent.Left + labelMargin.Left, titleContent.Top, Math.Max(10, titleContent.Width - 40), titleContent.Height), sf);

        int btnW = btnIconW + btnPad.Horizontal;
        int btnH = btnIconH + btnPad.Vertical;
        var btnRect = new Rectangle(titleContent.Right - btnW, titleContent.Top + (titleContent.Height - btnH) / 2, btnW, btnH);
        DrawTitleBarGlyph(g, new Rectangle(btnRect.Left + btnPad.Left, btnRect.Top + btnPad.Top, btnIconW, btnIconH), 2, _colors.PanelTitleText);

        _elements.Add(new DesignElement
        {
            Id = "panel.title",
            DisplayName = "パネル タイトルバー",
            Category = "パネル",
            Depth = 1,
            MarginRect = titleRect,
            Bounds = titleRect,
            ContentRect = titleContent,
            RelatedKeys =
            [
                "panel.title.padding.left", "panel.title.padding.top", "panel.title.padding.right", "panel.title.padding.bottom",
                "panel.title.label.margin.left", "panel.title.label.margin.top", "panel.title.label.margin.right", "panel.title.label.margin.bottom",
                "panel.title.label.extra-height",
                "panel.title.button.icon.width", "panel.title.button.icon.height",
                "panel.title.button.padding.left", "panel.title.button.padding.top", "panel.title.button.padding.right", "panel.title.button.padding.bottom"
            ],
            DragBinding = new ElementDragBinding
            {
                LeftKey = "panel.title.padding.left",
                TopKey = "panel.title.padding.top",
                BottomKey = "panel.title.label.extra-height",
                MinValue = 0,
                MaxValue = 32
            }
        });

        // Panel Tabs
        var tabPad = m.GetMargins("panel.tab.padding");
        int tabIconW = Math.Clamp(m.GetPx("panel.tab.icon.width", 16), 8, 36);
        int tabIconH = Math.Clamp(m.GetPx("panel.tab.icon.height", 16), 8, 36);
        int tabGap = Math.Clamp(m.GetPx("panel.tab.icon-label-margin", 4), 0, 24);
        int tabH = Math.Clamp(Math.Max(tabIconH, fontPx) + tabPad.Vertical + 2, 22, 56);
        var tabBarRect = new Rectangle(panelRect.Left, titleRect.Bottom, panelRect.Width, tabH);

        string[] tabs = ["番組表", "チャンネル", "操作", "情報"];
        int tx = tabBarRect.Left;
        for (int i = 0; i < tabs.Length; i++)
        {
            int tw = tabIconW + tabGap + 56 + tabPad.Horizontal;
            var tRect = new Rectangle(tx, tabBarRect.Top, Math.Min(tw, tabBarRect.Right - tx), tabH);
            if (tRect.Width <= 8) break;

            using var tBrush = new SolidBrush(i == 0 ? _colors.PanelCurTabBack : _colors.PanelTabBack);
            g.FillRectangle(tBrush, tRect);
            using var tPen = new Pen(_colors.WindowFrame, 1);
            g.DrawRectangle(tPen, tRect);

            var iRect = new Rectangle(tRect.Left + tabPad.Left, tRect.Top + (tRect.Height - tabIconH) / 2, tabIconW, tabIconH);
            using (var icPen = new Pen(i == 0 ? _colors.PanelCurTabText : _colors.PanelText, 1.2f))
                g.DrawRectangle(icPen, iRect);

            var lblRect = new Rectangle(iRect.Right + tabGap, tRect.Top + tabPad.Top, Math.Max(4, tRect.Right - iRect.Right - tabGap - tabPad.Right), Math.Max(4, tRect.Height - tabPad.Vertical));
            using (var tb = new SolidBrush(i == 0 ? _colors.PanelCurTabText : _colors.PanelText))
                g.DrawString(tabs[i], font, tb, lblRect, sf);

            if (i == 0)
            {
                _elements.Add(new DesignElement
                {
                    Id = "panel.tab",
                    DisplayName = "パネル タブ",
                    Category = "パネル",
                    Depth = 2,
                    MarginRect = tRect,
                    Bounds = tRect,
                    ContentRect = new Rectangle(tRect.Left + tabPad.Left, tRect.Top + tabPad.Top, Math.Max(4, tRect.Width - tabPad.Horizontal), Math.Max(4, tRect.Height - tabPad.Vertical)),
                    RelatedKeys =
                    [
                        "panel.tab.padding.left", "panel.tab.padding.top", "panel.tab.padding.right", "panel.tab.padding.bottom",
                        "panel.tab.icon.width", "panel.tab.icon.height", "panel.tab.icon-label-margin"
                    ],
                    DragBinding = new ElementDragBinding
                    {
                        WidthKey = "panel.tab.icon.width",
                        HeightKey = "panel.tab.icon.height",
                        MinValue = 8,
                        MaxValue = 36
                    }
                });
            }
            tx += tRect.Width;
        }

        // Panel Client Area
        var clientMargin = m.GetMargins("panel.client.margin");
        var clientOuter = new Rectangle(panelRect.Left, tabBarRect.Bottom, panelRect.Width, Math.Max(40, panelRect.Bottom - tabBarRect.Bottom));
        var clientInner = new Rectangle(
            clientOuter.Left + clientMargin.Left,
            clientOuter.Top + clientMargin.Top,
            Math.Max(20, clientOuter.Width - clientMargin.Horizontal),
            Math.Max(20, clientOuter.Height - clientMargin.Vertical));

        _elements.Add(new DesignElement
        {
            Id = "panel.client",
            DisplayName = "パネル クライアント余白",
            Category = "パネル",
            Depth = 1,
            MarginRect = clientOuter,
            Bounds = clientOuter,
            ContentRect = clientInner,
            RelatedKeys =
            [
                "panel.client.margin.left", "panel.client.margin.top", "panel.client.margin.right", "panel.client.margin.bottom"
            ],
            DragBinding = new ElementDragBinding
            {
                LeftKey = "panel.client.margin.left",
                TopKey = "panel.client.margin.top",
                RightKey = "panel.client.margin.right",
                BottomKey = "panel.client.margin.bottom",
                InvertRight = true,
                InvertBottom = true,
                MinValue = 0,
                MaxValue = 32
            }
        });

        // Sample Channel Panel / Control Panel items inside client
        var ctrlPad = m.GetMargins("control-panel.item.padding");
        int ctrlVolH = Math.Clamp(m.GetPx("control-panel.volume.bar.height", 8), 2, 28);
        int rowY = clientInner.Top;

        var chRowRect = new Rectangle(clientInner.Left, rowY, clientInner.Width, 42);
        using (var itemBg = new SolidBrush(Color.FromArgb(40, 255, 255, 255)))
            g.FillRectangle(itemBg, chRowRect);
        using (var tb = new SolidBrush(_colors.PanelText))
            g.DrawString("101 NHK BS\n  12:00 ニュース", font, tb, Rectangle.Inflate(chRowRect, -6, -4));

        _elements.Add(new DesignElement
        {
            Id = "channel-list-panel",
            DisplayName = "チャンネルパネル 項目",
            Category = "チャンネルパネル",
            Depth = 2,
            MarginRect = chRowRect,
            Bounds = chRowRect,
            ContentRect = Rectangle.Inflate(chRowRect, -4, -4),
            RelatedKeys =
            [
                "channel-list-panel.channel-name.margin.left", "channel-list-panel.channel-name.margin.top",
                "channel-list-panel.event-name.margin.left", "channel-list-panel.event-name.margin.top"
            ]
        });

        rowY += 50;
        var ctrlRect = new Rectangle(clientInner.Left, rowY, clientInner.Width, Math.Max(28, ctrlVolH + ctrlPad.Vertical + 12));
        using (var itemBg = new SolidBrush(Color.FromArgb(30, 255, 255, 255)))
            g.FillRectangle(itemBg, ctrlRect);
        var volRect = new Rectangle(ctrlRect.Left + ctrlPad.Left + 4, ctrlRect.Top + (ctrlRect.Height - ctrlVolH) / 2, Math.Max(40, ctrlRect.Width - ctrlPad.Horizontal - 8), ctrlVolH);
        using (var vb = new SolidBrush(_colors.StatusHighlight))
            g.FillRectangle(vb, new Rectangle(volRect.Left, volRect.Top, volRect.Width * 70 / 100, volRect.Height));
        using (var vp = new Pen(_colors.PanelText, 1))
            g.DrawRectangle(vp, volRect);

        _elements.Add(new DesignElement
        {
            Id = "control-panel",
            DisplayName = "操作パネル 音量バー",
            Category = "操作パネル",
            Depth = 2,
            MarginRect = ctrlRect,
            Bounds = volRect,
            ContentRect = volRect,
            RelatedKeys =
            [
                "control-panel.volume.bar.height",
                "control-panel.item.padding.left", "control-panel.item.padding.top",
                "control-panel.item.padding.right", "control-panel.item.padding.bottom"
            ],
            DragBinding = new ElementDragBinding
            {
                HeightKey = "control-panel.volume.bar.height",
                MinValue = 2,
                MaxValue = 28
            }
        });
    }

    private void DrawOsdScene(Graphics g, StyleMetrics m)
    {
        int w = Math.Min(Math.Max(360, Width - 60), 640);
        int h = Math.Min(Math.Max(240, Height - 70), 380);
        var screenRect = new Rectangle((Width - w) / 2, Math.Max(34, (Height - h) / 2), w, h);

        using (var bg = new LinearGradientBrush(screenRect, Color.FromArgb(18, 28, 44), Color.FromArgb(10, 14, 22), LinearGradientMode.ForwardDiagonal))
            g.FillRectangle(bg, screenRect);
        using (var pen = new Pen(_colors.WindowFrame, 1.5f))
            g.DrawRectangle(pen, screenRect);

        // 1. Channel OSD (Top-Left)
        int osdML = Math.Clamp(m.GetPx("osd.margin.left", 8), 0, 120);
        int osdMT = Math.Clamp(m.GetPx("osd.margin.top", 8), 0, 120);
        int logoW = Math.Clamp(m.GetPx("channel-osd.logo.width", 64), 16, 160);
        int logoH = Math.Clamp(m.GetPx("channel-osd.logo.height", 36), 12, 120);
        int ratio = Math.Clamp(m.GetInt("osd.text-size-ratio", 28), 8, 80);
        int minSz = Math.Clamp(m.GetPx("osd.text-size-min", 12), 8, 60);
        int maxSz = Math.Clamp(m.GetPx("osd.text-size-max", 100), minSz, 120);
        int chFontPx = Math.Clamp(screenRect.Width / ratio, minSz, maxSz);

        var chOsdRect = new Rectangle(screenRect.Left + osdML, screenRect.Top + osdMT, Math.Min(screenRect.Width - osdML - 12, logoW + 190), Math.Max(logoH + 8, chFontPx + 12));
        using (var chBg = new SolidBrush(Color.FromArgb(150, 0, 0, 0)))
            g.FillRectangle(chBg, chOsdRect);

        var logoRect = new Rectangle(chOsdRect.Left + 4, chOsdRect.Top + (chOsdRect.Height - logoH) / 2, logoW, logoH);
        using (var lb = new SolidBrush(_colors.StatusHighlight))
            g.FillRectangle(lb, logoRect);
        using (var lp = new Pen(Color.White, 1))
            g.DrawRectangle(lp, logoRect);

        using (var chFont = new Font("Yu Gothic UI", Math.Max(9f, chFontPx * 0.72f), FontStyle.Bold, GraphicsUnit.Point))
        using (var fg = new SolidBrush(_colors.OsdTextColor))
        using (var sf = new StringFormat { LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap })
        {
            g.DrawString("101 NHK BS", chFont, fg, new Rectangle(logoRect.Right + 8, chOsdRect.Top, Math.Max(20, chOsdRect.Right - logoRect.Right - 10), chOsdRect.Height), sf);
        }

        _elements.Add(new DesignElement
        {
            Id = "channel-osd.logo",
            DisplayName = "チャンネル OSD (ロゴ & 余白)",
            Category = "OSD",
            Depth = 2,
            MarginRect = new Rectangle(screenRect.Left, screenRect.Top, chOsdRect.Right - screenRect.Left, chOsdRect.Bottom - screenRect.Top),
            Bounds = logoRect,
            ContentRect = logoRect,
            RelatedKeys =
            [
                "osd.margin.left", "osd.margin.top",
                "osd.text-size-ratio", "osd.text-size-min", "osd.text-size-max",
                "channel-osd.logo.width", "channel-osd.logo.height", "channel-osd.logo.effect", "channel-osd.animation"
            ],
            DragBinding = new ElementDragBinding
            {
                WidthKey = "channel-osd.logo.width",
                HeightKey = "channel-osd.logo.height",
                LeftKey = "osd.margin.left",
                TopKey = "osd.margin.top",
                MinValue = 16,
                MaxValue = 160,
                HeightMinValue = 12,
                HeightMaxValue = 120,
                MarginMinValue = 0,
                MarginMaxValue = 120
            }
        });

        // 2. Event Info OSD (Center-Left)
        int evML = Math.Clamp(m.GetPx("event-osd.margin.left", 50), 0, 180);
        int evMT = Math.Clamp(m.GetPx("event-osd.margin.top", 50), 0, 180);
        var evPad = m.GetMargins("event-osd.padding");
        var evRect = new Rectangle(screenRect.Left + evML, screenRect.Top + Math.Max(evMT, chOsdRect.Bottom - screenRect.Top + 14), Math.Min(320, Math.Max(140, screenRect.Width - evML - 20)), 78);
        var evContent = new Rectangle(evRect.Left + evPad.Left, evRect.Top + evPad.Top, Math.Max(20, evRect.Width - evPad.Horizontal), Math.Max(20, evRect.Height - evPad.Vertical));

        using (var evBg = new SolidBrush(Color.FromArgb(170, 0, 0, 0)))
            g.FillRectangle(evBg, evRect);
        using (var evPen = new Pen(Color.FromArgb(120, 255, 255, 255), 1))
            g.DrawRectangle(evPen, evRect);
        using (var evFont = new Font("Yu Gothic UI", 9.5f))
        using (var evFg = new SolidBrush(Color.White))
            g.DrawString("番組情報 OSD\n12:00～12:30 ニュース・天気予報", evFont, evFg, evContent);

        _elements.Add(new DesignElement
        {
            Id = "event-osd",
            DisplayName = "番組情報 OSD",
            Category = "OSD",
            Depth = 2,
            MarginRect = evRect,
            Bounds = evRect,
            ContentRect = evContent,
            RelatedKeys =
            [
                "event-osd.margin.left", "event-osd.margin.top", "event-osd.margin.right", "event-osd.margin.bottom",
                "event-osd.padding.left", "event-osd.padding.top", "event-osd.padding.right", "event-osd.padding.bottom",
                "event-osd.text-size-ratio", "event-osd.text-size-min", "event-osd.text-size-max",
                "event-osd.text-outline", "event-osd.use-hinting", "event-osd.use-path", "event-osd.logo.show"
            ],
            DragBinding = new ElementDragBinding
            {
                LeftKey = "event-osd.margin.left",
                TopKey = "event-osd.margin.top",
                MinValue = 0,
                MaxValue = 180
            }
        });

        // 3. Volume OSD (Bottom)
        int volML = Math.Clamp(m.GetPx("volume-osd.margin.left", 16), 0, 120);
        int volMR = Math.Clamp(m.GetPx("volume-osd.margin.right", 16), 0, 120);
        int volMB = Math.Clamp(m.GetPx("volume-osd.margin.bottom", 16), 0, 120);
        int steps = Math.Clamp(m.GetInt("volume-osd.steps", 20), 5, 40);
        var fillChar = m.GetString("volume-osd.text.fill", "■");
        var remChar = m.GetString("volume-osd.text.remain", "□");
        if (string.IsNullOrEmpty(fillChar)) fillChar = "■";
        if (string.IsNullOrEmpty(remChar)) remChar = "□";

        int filled = steps * 6 / 10;
        var barText = $"音量 60  {string.Concat(Enumerable.Repeat(fillChar, filled))}{string.Concat(Enumerable.Repeat(remChar, steps - filled))}";
        var volRect = new Rectangle(screenRect.Left + volML, screenRect.Bottom - volMB - 34, Math.Max(100, screenRect.Width - volML - volMR), 34);
        using (var vBg = new SolidBrush(Color.FromArgb(165, 0, 0, 0)))
            g.FillRectangle(vBg, volRect);
        using (var vFont = new Font("Yu Gothic UI", 10.5f, FontStyle.Bold))
        using (var vFg = new SolidBrush(_colors.OsdTextColor))
        using (var sf = new StringFormat { LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter })
            g.DrawString(barText, vFont, vFg, Rectangle.Inflate(volRect, -8, 0), sf);

        _elements.Add(new DesignElement
        {
            Id = "volume-osd",
            DisplayName = "音量 OSD",
            Category = "OSD",
            Depth = 2,
            MarginRect = new Rectangle(screenRect.Left, volRect.Top, screenRect.Width, screenRect.Bottom - volRect.Top),
            Bounds = volRect,
            ContentRect = volRect,
            RelatedKeys =
            [
                "volume-osd.margin.left", "volume-osd.margin.right", "volume-osd.margin.bottom",
                "volume-osd.text-size-min", "volume-osd.text-size-max",
                "volume-osd.horizontal-scale", "volume-osd.steps",
                "volume-osd.text.fill", "volume-osd.text.remain"
            ],
            DragBinding = new ElementDragBinding
            {
                LeftKey = "volume-osd.margin.left",
                BottomKey = "volume-osd.margin.bottom",
                InvertBottom = true,
                MinValue = 0,
                MaxValue = 120
            }
        });
    }

    private void DrawProgramGuideScene(Graphics g, StyleMetrics m)
    {
        int w = Math.Min(Math.Max(360, Width - 60), 660);
        int h = Math.Min(Math.Max(260, Height - 70), 420);
        var guideRect = new Rectangle((Width - w) / 2, Math.Max(34, (Height - h) / 2), w, h);

        using (var bg = new SolidBrush(_colors.ProgramGuideBack))
            g.FillRectangle(bg, guideRect);
        using (var pen = new Pen(_colors.WindowFrame, 1.5f))
            g.DrawRectangle(pen, guideRect);

        var headerPad = m.GetMargins("program-guide.header.padding");
        int headerShadow = Math.Clamp(m.GetPx("program-guide.header.shadow.height", 8), 0, 24);
        int colMargin = Math.Clamp(m.GetPx("program-guide.column.margin", 4), 0, 20);
        var timePad = m.GetMargins("program-guide.time-bar.padding");
        int curLineW = Math.Clamp(m.GetPx("program-guide.cur-time-line.width", 2), 1, 10);
        var hiBorder = m.GetMargins("program-guide.event.highlight-border");

        int timeW = Math.Clamp(34 + timePad.Horizontal, 32, 76);
        int headerH = Math.Clamp(22 + headerPad.Vertical, 24, 56);

        var headerRect = new Rectangle(guideRect.Left + timeW, guideRect.Top, guideRect.Width - timeW, headerH);
        using (var hb = new SolidBrush(_colors.ProgramGuideChannelBack))
            g.FillRectangle(hb, headerRect);

        var timeRect = new Rectangle(guideRect.Left, guideRect.Top + headerH, timeW, guideRect.Height - headerH);
        using (var tb = new SolidBrush(_colors.ProgramGuideTimeBack))
            g.FillRectangle(tb, timeRect);

        using var font = new Font("Yu Gothic UI", 8.5f);
        using var chFg = new SolidBrush(_colors.ProgramGuideChannelText);
        using var tmFg = new SolidBrush(_colors.ProgramGuideTimeText);
        using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };

        // Channel columns
        string[] chNames = ["NHK総合", "Eテレ", "日テレ"];
        int colW = Math.Max(60, (headerRect.Width - colMargin * 2) / 3);
        Color[] evColors = [_colors.EpgNews, _colors.EpgDrama, _colors.EpgAnime];

        for (int i = 0; i < 3; i++)
        {
            int cx = headerRect.Left + i * (colW + colMargin);
            var hCell = new Rectangle(cx, headerRect.Top, colW, headerH);
            g.DrawString(chNames[i], font, chFg, hCell, sf);

            var evCell = new Rectangle(cx, headerRect.Bottom + 8, colW, 110);
            using (var eb = new SolidBrush(evColors[i]))
                g.FillRectangle(eb, evCell);
            using (var eFg = new SolidBrush(Color.Black))
                g.DrawString("12:00 番組タイトル\n番組の詳細説明テキスト...", font, eFg, Rectangle.Inflate(evCell, -4, -4));

            if (i == 1)
            {
                using var hiPen = new Pen(_colors.ProgramGuideHighlightBorder, Math.Max(1, hiBorder.Left));
                g.DrawRectangle(hiPen, evCell);

                var evContentRect = new Rectangle(
                    evCell.Left + hiBorder.Left,
                    evCell.Top + hiBorder.Top,
                    Math.Max(0, evCell.Width - hiBorder.Horizontal),
                    Math.Max(0, evCell.Height - hiBorder.Vertical));

                _elements.Add(new DesignElement
                {
                    Id = "program-guide.event",
                    DisplayName = "EPG 番組枠",
                    Category = "EPG 番組表",
                    Depth = 2,
                    MarginRect = evCell,
                    Bounds = evCell,
                    ContentRect = evContentRect,
                    RelatedKeys =
                    [
                        "program-guide.column.margin",
                        "program-guide.event.leading", "program-guide.event.line-spacing",
                        "program-guide.event.justify", "program-guide.event.padding.right",
                        "program-guide.event.highlight-border.left", "program-guide.event.highlight-border.top",
                        "program-guide.event.highlight-border.right", "program-guide.event.highlight-border.bottom"
                    ]
                });
            }
        }

        // Header shadow
        if (headerShadow > 0)
        {
            var shRect = new Rectangle(headerRect.Left, headerRect.Bottom, headerRect.Width, headerShadow);
            using var shBrush = new LinearGradientBrush(shRect, Color.FromArgb(100, 0, 0, 0), Color.FromArgb(0, 0, 0, 0), LinearGradientMode.Vertical);
            g.FillRectangle(shBrush, shRect);
        }

        // Time labels + current time line
        for (int hIdx = 0; hIdx < 4; hIdx++)
        {
            int ty = timeRect.Top + 10 + hIdx * 65;
            if (ty + 20 > timeRect.Bottom)
                break;
            g.DrawString($"{12 + hIdx}:00", font, tmFg, new Rectangle(timeRect.Left + timePad.Left, ty, Math.Max(10, timeRect.Width - timePad.Horizontal), 20));
        }

        int curY = timeRect.Top + 72;
        using (var curPen = new Pen(_colors.ProgramGuideCurTimeLine, curLineW))
            g.DrawLine(curPen, guideRect.Left, curY, guideRect.Right, curY);

        _elements.Add(new DesignElement
        {
            Id = "program-guide.header",
            DisplayName = "EPG ヘッダ / 影",
            Category = "EPG 番組表",
            Depth = 2,
            MarginRect = headerRect,
            Bounds = headerRect,
            ContentRect = new Rectangle(headerRect.Left + headerPad.Left, headerRect.Top + headerPad.Top, Math.Max(10, headerRect.Width - headerPad.Horizontal), Math.Max(10, headerRect.Height - headerPad.Vertical)),
            RelatedKeys =
            [
                "program-guide.header.padding.left", "program-guide.header.padding.top",
                "program-guide.header.padding.right", "program-guide.header.padding.bottom",
                "program-guide.header.shadow.height"
            ],
            DragBinding = new ElementDragBinding
            {
                TopKey = "program-guide.header.padding.top",
                BottomKey = "program-guide.header.shadow.height",
                MinValue = 0,
                MaxValue = 24
            }
        });

        _elements.Add(new DesignElement
        {
            Id = "program-guide.time-bar",
            DisplayName = "EPG 時間軸 / 現在時刻線",
            Category = "EPG 番組表",
            Depth = 2,
            MarginRect = timeRect,
            Bounds = timeRect,
            ContentRect = new Rectangle(timeRect.Left + timePad.Left, timeRect.Top + timePad.Top, Math.Max(10, timeRect.Width - timePad.Horizontal), Math.Max(10, timeRect.Height - timePad.Vertical)),
            RelatedKeys =
            [
                "program-guide.time-bar.padding.left", "program-guide.time-bar.padding.top",
                "program-guide.time-bar.padding.right", "program-guide.time-bar.padding.bottom",
                "program-guide.time-bar.shadow.width", "program-guide.cur-time-line.width"
            ]
        });
    }

    private void DrawHomeDisplayScene(Graphics g, StyleMetrics m)
    {
        int w = Math.Min(Math.Max(360, Width - 60), 640);
        int h = Math.Min(Math.Max(260, Height - 70), 380);
        var dispRect = new Rectangle((Width - w) / 2, Math.Max(34, (Height - h) / 2), w, h);

        using (var bg = new LinearGradientBrush(dispRect, Color.FromArgb(26, 32, 46), Color.FromArgb(14, 18, 26), LinearGradientMode.Vertical))
            g.FillRectangle(bg, dispRect);
        using (var pen = new Pen(_colors.WindowFrame, 1.5f))
            g.DrawRectangle(pen, dispRect);

        var contentMargin = m.GetMargins("display.content.margin");
        var catMargin = m.GetMargins("display.categories.margin");
        int closeW = Math.Clamp(m.GetPx("display.close-button.width", 14), 8, 36);
        int closeH = Math.Clamp(m.GetPx("display.close-button.height", 14), 8, 36);
        int closeMT = Math.Clamp(m.GetPx("display.close-button.margin.top", 2), 0, 24);
        int closeMR = Math.Clamp(m.GetPx("display.close-button.margin.right", 2), 0, 24);

        var contentRect = new Rectangle(
            dispRect.Left + contentMargin.Left,
            dispRect.Top + contentMargin.Top,
            Math.Max(60, dispRect.Width - contentMargin.Horizontal),
            Math.Max(60, dispRect.Height - contentMargin.Vertical));

        _elements.Add(new DesignElement
        {
            Id = "display.content",
            DisplayName = "ホーム画面 コンテンツ余白",
            Category = "ホーム/チャンネル選択画面",
            Depth = 1,
            MarginRect = dispRect,
            Bounds = dispRect,
            ContentRect = contentRect,
            RelatedKeys =
            [
                "display.content.margin.left", "display.content.margin.top",
                "display.content.margin.right", "display.content.margin.bottom",
                "display.text-size-ratio.horz", "display.text-size-ratio.vert", "display.text-size-scale-base"
            ],
            DragBinding = new ElementDragBinding
            {
                LeftKey = "display.content.margin.left",
                TopKey = "display.content.margin.top",
                RightKey = "display.content.margin.right",
                BottomKey = "display.content.margin.bottom",
                InvertRight = true,
                InvertBottom = true,
                MinValue = 0,
                MaxValue = 64
            }
        });

        // Close button
        var closeRect = new Rectangle(dispRect.Right - closeMR - closeW, dispRect.Top + closeMT, closeW, closeH);
        DrawTitleBarGlyph(g, closeRect, 2, Color.LightGray);
        _elements.Add(new DesignElement
        {
            Id = "display.close-button",
            DisplayName = "ホーム画面 閉じるボタン",
            Category = "ホーム/チャンネル選択画面",
            Depth = 2,
            MarginRect = closeRect,
            Bounds = closeRect,
            ContentRect = closeRect,
            RelatedKeys =
            [
                "display.close-button.width", "display.close-button.height",
                "display.close-button.margin.top", "display.close-button.margin.right"
            ],
            DragBinding = new ElementDragBinding
            {
                WidthKey = "display.close-button.width",
                HeightKey = "display.close-button.height",
                MinValue = 8,
                MaxValue = 36
            }
        });

        // Tuner list item
        var tunerPad = m.GetMargins("channel-display.tuner.padding");
        int tunerIconW = Math.Clamp(m.GetPx("channel-display.tuner.icon.width", 32), 12, 64);
        int tunerIconH = Math.Clamp(m.GetPx("channel-display.tuner.icon.height", 32), 12, 64);
        int tunerGap = Math.Clamp(m.GetPx("channel-display.tuner.icon-text-margin", 4), 0, 24);

        var tunerRect = new Rectangle(contentRect.Left + catMargin.Left, contentRect.Top + Math.Min(catMargin.Top, 48), 210, tunerIconH + tunerPad.Vertical);
        using (var tb = new SolidBrush(_colors.StatusHighlight))
            g.FillRectangle(tb, tunerRect);
        var tiRect = new Rectangle(tunerRect.Left + tunerPad.Left, tunerRect.Top + tunerPad.Top, tunerIconW, tunerIconH);
        using (var ip = new Pen(Color.White, 1.3f))
            g.DrawRectangle(ip, tiRect);
        using var font = new Font("Yu Gothic UI", 9.5f, FontStyle.Bold);
        using var whiteBrush = new SolidBrush(Color.White);
        using var sf = new StringFormat { LineAlignment = StringAlignment.Center };
        g.DrawString("地上デジタル (PT3)", font, whiteBrush, new Rectangle(tiRect.Right + tunerGap, tunerRect.Top, Math.Max(20, tunerRect.Right - tiRect.Right - tunerGap), tunerRect.Height), sf);

        _elements.Add(new DesignElement
        {
            Id = "channel-display.tuner",
            DisplayName = "チューナー項目",
            Category = "ホーム/チャンネル選択画面",
            Depth = 2,
            MarginRect = tunerRect,
            Bounds = tunerRect,
            ContentRect = tiRect,
            RelatedKeys =
            [
                "channel-display.tuner.padding.left", "channel-display.tuner.padding.top",
                "channel-display.tuner.padding.right", "channel-display.tuner.padding.bottom",
                "channel-display.tuner.icon.width", "channel-display.tuner.icon.height",
                "channel-display.tuner.icon-text-margin"
            ],
            DragBinding = new ElementDragBinding
            {
                WidthKey = "channel-display.tuner.icon.width",
                HeightKey = "channel-display.tuner.icon.height",
                MinValue = 12,
                MaxValue = 64
            }
        });

        // Clock (bottom-right)
        var clkMargin = m.GetMargins("channel-display.clock.margin");
        var clkPad = m.GetMargins("channel-display.clock.padding");
        var clkRect = new Rectangle(dispRect.Right - clkMargin.Right - 96, dispRect.Bottom - clkMargin.Bottom - 28, 96, 28);
        using (var cb = new SolidBrush(Color.FromArgb(140, 0, 0, 0)))
            g.FillRectangle(cb, clkRect);
        g.DrawString("12:30:45", font, whiteBrush, new Rectangle(clkRect.Left + clkPad.Left, clkRect.Top + clkPad.Top, Math.Max(10, clkRect.Width - clkPad.Horizontal), Math.Max(10, clkRect.Height - clkPad.Vertical)), sf);

        var clkMarginRect = new Rectangle(
            clkRect.Left - clkMargin.Left,
            clkRect.Top - clkMargin.Top,
            clkRect.Width + clkMargin.Horizontal,
            clkRect.Height + clkMargin.Vertical);
        var clkContentRect = new Rectangle(
            clkRect.Left + clkPad.Left,
            clkRect.Top + clkPad.Top,
            Math.Max(0, clkRect.Width - clkPad.Horizontal),
            Math.Max(0, clkRect.Height - clkPad.Vertical));

        _elements.Add(new DesignElement
        {
            Id = "channel-display.clock",
            DisplayName = "時計表示",
            Category = "ホーム/チャンネル選択画面",
            Depth = 2,
            MarginRect = clkMarginRect,
            Bounds = clkRect,
            ContentRect = clkContentRect,
            RelatedKeys =
            [
                "channel-display.clock.padding.left", "channel-display.clock.padding.top",
                "channel-display.clock.padding.right", "channel-display.clock.padding.bottom",
                "channel-display.clock.margin.left", "channel-display.clock.margin.top",
                "channel-display.clock.margin.right", "channel-display.clock.margin.bottom"
            ]
        });
    }
}
