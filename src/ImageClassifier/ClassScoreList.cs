using ImageClassifier.Core;

namespace ImageClassifier;

internal sealed class ClassScoreList : Panel
{
    private readonly Panel viewport = new();
    private readonly Panel content = new();
    private readonly ScoreScrollBar scrollBar;
    private readonly TableLayoutPanel rows = new()
    {
        Dock = DockStyle.Top,
        AutoSize = true,
        AutoSizeMode = AutoSizeMode.GrowAndShrink,
        ColumnCount = 2,
        Margin = Padding.Empty
    };

    private readonly Color textColor;
    private readonly Color mutedColor;
    private readonly Color accentColor;
    private readonly Color trackColor;
    private bool compact;

    internal ClassScoreList(Color textColor, Color mutedColor, Color accentColor, Color trackColor)
    {
        this.textColor = textColor;
        this.mutedColor = mutedColor;
        this.accentColor = accentColor;
        this.trackColor = trackColor;
        Dock = DockStyle.Fill;
        Margin = Padding.Empty;
        SetStyle(ControlStyles.Selectable, true);
        AccessibleName = "Model scores";
        TabStop = false;
        scrollBar = new ScoreScrollBar(trackColor, Color.FromArgb(124, 107, 184), accentColor);
        scrollBar.OffsetChanged += (_, _) => content.Top = -scrollBar.Offset;
        scrollBar.MouseDown += (_, _) => Focus();
        SizeChanged += (_, _) => UpdateScrollRange();
        rows.SizeChanged += (_, _) => UpdateScrollRange();
        rows.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 68));
        rows.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32));
        content.Controls.Add(rows);
        viewport.Controls.Add(content);
        Controls.Add(viewport);
        Controls.Add(scrollBar);
    }

    internal void SetCompact(bool value)
    {
        if (compact == value) return;
        compact = value;
        rows.SuspendLayout();
        try
        {
            scrollBar.SetOffset(0);
            for (int index = 0; index < rows.RowStyles.Count; index++)
                rows.RowStyles[index].Height = RowHeight(index);
            foreach (ScoreTrack track in rows.Controls.OfType<ScoreTrack>())
                track.Margin = new Padding(0, 0, 0, compact ? 2 : 9);
        }
        finally
        {
            rows.ResumeLayout();
            UpdateScrollRange();
        }
    }

    private int RowHeight(int index) => index == 0 ? (compact ? 27 : 32)
        : index % 2 == 1 ? (compact ? 22 : 25) : (compact ? 5 : 13);

    internal void SetScores(IReadOnlyList<ClassScore> scores, string predictedLabel)
    {
        scrollBar.SetOffset(0);
        rows.SuspendLayout();
        try
        {
            while (rows.Controls.Count > 0) rows.Controls[0].Dispose();
            rows.RowStyles.Clear();
            rows.RowCount = scores.Count == 0 ? 0 : 1 + scores.Count * 2;
            if (scores.Count == 0) return;

            rows.RowStyles.Add(new RowStyle(SizeType.Absolute, RowHeight(0)));
            Label heading = ScoreLabel("Model scores", mutedColor, ContentAlignment.MiddleLeft);
            rows.Controls.Add(heading, 0, 0);
            rows.SetColumnSpan(heading, 2);
            int row = 1;

            foreach (ClassScore score in scores)
            {
                Color color = score.Label == predictedLabel ? accentColor : textColor;
                rows.RowStyles.Add(new RowStyle(SizeType.Absolute, RowHeight(row)));
                rows.RowStyles.Add(new RowStyle(SizeType.Absolute, RowHeight(row + 1)));
                rows.Controls.Add(ScoreLabel(score.Label, color, ContentAlignment.MiddleLeft), 0, row);
                string percent = score.Value is > 0 and < 0.001f ? "<0.1%" : FormattableString.Invariant($"{score.Value * 100:0.#}%");
                rows.Controls.Add(ScoreLabel(percent, color, ContentAlignment.MiddleRight), 1, row);
                var track = new ScoreTrack(trackColor, color) { Margin = new Padding(0, 0, 0, compact ? 2 : 9) };
                track.SetScore(score.Value);
                rows.Controls.Add(track, 0, row + 1);
                rows.SetColumnSpan(track, 2);
                row += 2;
            }
        }
        finally
        {
            rows.ResumeLayout();
            UpdateScrollRange();
        }
    }

    private void UpdateScrollRange()
    {
        int contentHeight = rows.Height;
        Size size = ClientSize;
        scrollBar.SetRange(contentHeight, size.Height);
        bool overflow = scrollBar.MaximumOffset > 0;
        int width = Math.Max(0, size.Width - (overflow ? scrollBar.Width : 0));
        viewport.SetBounds(0, 0, width, size.Height);
        content.SetBounds(0, -scrollBar.Offset, width, contentHeight);
        scrollBar.SetBounds(width, 0, scrollBar.Width, size.Height);
        scrollBar.Visible = overflow;
        TabStop = overflow;
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if (scrollBar.MaximumOffset == 0) return;

        int lines = SystemInformation.MouseWheelScrollLines;
        int step = lines < 0 ? viewport.ClientSize.Height : lines * RowHeight(1);
        scrollBar.SetOffset(scrollBar.Offset - e.Delta * step / SystemInformation.MouseWheelScrollDelta);
        if (e is HandledMouseEventArgs handled) handled.Handled = true;
    }

    protected override bool IsInputKey(Keys keyData) =>
        (keyData & Keys.KeyCode) is Keys.Up or Keys.Down or Keys.PageUp or Keys.PageDown or Keys.Home or Keys.End
        || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (scrollBar.MaximumOffset == 0) return;

        int target = e.KeyCode switch
        {
            Keys.Up => scrollBar.Offset - RowHeight(1),
            Keys.Down => scrollBar.Offset + RowHeight(1),
            Keys.PageUp => scrollBar.Offset - viewport.ClientSize.Height,
            Keys.PageDown => scrollBar.Offset + viewport.ClientSize.Height,
            Keys.Home => 0,
            Keys.End => scrollBar.MaximumOffset,
            _ => scrollBar.Offset
        };
        scrollBar.SetOffset(target);
        e.Handled = e.KeyCode is Keys.Up or Keys.Down or Keys.PageUp or Keys.PageDown or Keys.Home or Keys.End;
    }

    private static Label ScoreLabel(string text, Color color, ContentAlignment alignment) => new()
    {
        Text = text,
        TextAlign = alignment,
        ForeColor = color,
        AutoEllipsis = true,
        Dock = DockStyle.Fill,
        Margin = Padding.Empty
    };
}

internal sealed class ScoreTrack : Control
{
    private readonly Color trackColor;
    private readonly Color fillColor;
    private float? score;

    internal ScoreTrack(Color trackColor, Color fillColor)
    {
        this.trackColor = trackColor;
        this.fillColor = fillColor;
        DoubleBuffered = true;
        Dock = DockStyle.Fill;
        Margin = Padding.Empty;
    }

    internal void SetScore(float? value)
    {
        score = value;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var track = new SolidBrush(trackColor);
        e.Graphics.FillRectangle(track, ClientRectangle);
        if (score is not float value) return;
        using var fill = new SolidBrush(fillColor);
        e.Graphics.FillRectangle(fill, 0, 0, (int)Math.Round(Width * value), Height);
    }
}
