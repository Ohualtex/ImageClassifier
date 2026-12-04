using ImageClassifier.Core;

namespace ImageClassifier;

internal sealed class ClassScoreList : Panel
{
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
        AutoScroll = true;
        rows.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 68));
        rows.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32));
        Controls.Add(rows);
    }

    internal void SetCompact(bool value)
    {
        if (compact == value) return;
        compact = value;
        rows.SuspendLayout();
        try
        {
            AutoScrollPosition = Point.Empty;
            for (int index = 0; index < rows.RowStyles.Count; index++)
                rows.RowStyles[index].Height = RowHeight(index);
            foreach (ScoreTrack track in rows.Controls.OfType<ScoreTrack>())
                track.Margin = new Padding(0, 0, 0, compact ? 2 : 9);
        }
        finally
        {
            rows.ResumeLayout();
        }
    }

    private int RowHeight(int index) => index == 0 ? (compact ? 27 : 32)
        : index % 2 == 1 ? (compact ? 22 : 25) : (compact ? 5 : 13);

    internal void SetScores(IReadOnlyList<ClassScore> scores, string predictedLabel)
    {
        AutoScrollPosition = Point.Empty;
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
        }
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
