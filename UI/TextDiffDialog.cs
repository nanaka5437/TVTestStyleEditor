namespace TVTestStyleEditor.UI;

public sealed class TextDiffDialog : Form
{
    private readonly Font _monoFont;

    public TextDiffDialog(string title, IReadOnlyList<string> diffLines, bool showSaveButton = true)
    {
        Text = title;
        Size = new Size(760, 520);
        MinimumSize = new Size(520, 360);
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;

        var infoLabel = new Label
        {
            Dock = DockStyle.Top,
            Height = 28,
            Padding = new Padding(8, 6, 8, 0),
            Text = diffLines.Count == 0
                ? "変更点はありません。"
                : $"変更行: {diffLines.Count} 行（- 変更前 / + 変更後）"
        };

        _monoFont = new Font("Consolas", 10f);
        var richText = new RichTextBox
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            WordWrap = false,
            Font = _monoFont,
            ScrollBars = RichTextBoxScrollBars.Both
        };

        foreach (var line in diffLines)
        {
            int start = richText.TextLength;
            richText.AppendText(line + Environment.NewLine);
            richText.Select(start, line.Length);
            if (line.StartsWith("+ ", StringComparison.Ordinal))
                richText.SelectionColor = Color.FromArgb(46, 160, 67);
            else if (line.StartsWith("- ", StringComparison.Ordinal))
                richText.SelectionColor = Color.FromArgb(220, 76, 70);
        }
        richText.Select(0, 0);

        var buttonPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            FlowDirection = FlowDirection.RightToLeft,
            Height = 44,
            Padding = new Padding(8, 6, 8, 6)
        };

        var closeBtn = new Button
        {
            Text = "閉じる",
            DialogResult = DialogResult.Cancel,
            Width = 96,
            Height = 30
        };
        buttonPanel.Controls.Add(closeBtn);
        CancelButton = closeBtn;

        if (showSaveButton && diffLines.Count > 0)
        {
            var saveBtn = new Button
            {
                Text = "このまま保存",
                DialogResult = DialogResult.OK,
                Width = 120,
                Height = 30
            };
            buttonPanel.Controls.Add(saveBtn);
            AcceptButton = saveBtn;
        }

        Controls.Add(richText);
        Controls.Add(infoLabel);
        Controls.Add(buttonPanel);
        DialogScaling.Apply(this);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _monoFont.Dispose();
        base.Dispose(disposing);
    }
}
