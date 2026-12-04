namespace ImageClassifier;

internal sealed class ScoreScrollBar : Control
{
    private readonly Color trackColor;
    private readonly Color thumbColor;
    private readonly Color activeColor;
    private int contentHeight;
    private int pageHeight;
    private int? grabOffset;
    private bool hovered;

    internal ScoreScrollBar(Color trackColor, Color thumbColor, Color activeColor)
    {
        this.trackColor = trackColor;
        this.thumbColor = thumbColor;
        this.activeColor = activeColor;
        Width = 14;
        Visible = false;
        DoubleBuffered = true;
        AccessibleRole = AccessibleRole.ScrollBar;
        AccessibleName = "Model scores scroll bar";
    }

    internal event EventHandler? OffsetChanged;
    internal int Offset { get; private set; }
    internal int MaximumOffset => Math.Max(0, contentHeight - pageHeight);

    internal void SetRange(int content, int page)
    {
        contentHeight = content;
        pageHeight = page;
        SetOffset(Offset);
        Invalidate();
    }

    internal void SetOffset(int offset)
    {
        int next = Math.Clamp(offset, 0, MaximumOffset);
        if (next == Offset) return;

        Offset = next;
        OffsetChanged?.Invoke(this, EventArgs.Empty);
        Invalidate();
    }

    private Rectangle ThumbBounds()
    {
        if (MaximumOffset == 0 || Height == 0) return Rectangle.Empty;

        int thumbHeight = Math.Clamp((int)Math.Round((double)Height * pageHeight / contentHeight),
            Math.Min(24, Height), Height);
        int top = (int)Math.Round((double)(Height - thumbHeight) * Offset / MaximumOffset);
        return new Rectangle(Width - 6, top, 6, thumbHeight);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var track = new SolidBrush(trackColor);
        using var thumb = new SolidBrush(hovered || grabOffset.HasValue ? activeColor : thumbColor);
        e.Graphics.FillRectangle(track, Width - 6, 0, 6, Height);
        e.Graphics.FillRectangle(thumb, ThumbBounds());
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left || MaximumOffset == 0) return;

        Rectangle thumb = ThumbBounds();
        grabOffset = e.Y >= thumb.Top && e.Y < thumb.Bottom ? e.Y - thumb.Top : thumb.Height / 2;
        Capture = true;
        MoveThumb(e.Y);
        Invalidate();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (grabOffset.HasValue) MoveThumb(e.Y);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button == MouseButtons.Left) Capture = false;
    }

    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        if (Capture) return;

        grabOffset = null;
        Invalidate();
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        hovered = true;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        hovered = false;
        Invalidate();
    }

    private void MoveThumb(int y)
    {
        int travel = Height - ThumbBounds().Height;
        if (grabOffset is int grab && travel > 0)
            SetOffset((int)Math.Round((double)(y - grab) * MaximumOffset / travel));
    }
}
