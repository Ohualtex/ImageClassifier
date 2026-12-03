using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using ImageClassifier.Core;

namespace ImageClassifier;

internal sealed class ClassifierForm : Form
{
    private static readonly Color Workspace = Color.FromArgb(18, 18, 26);
    private static readonly Color Surface = Color.FromArgb(26, 26, 38);
    private static readonly Color Edge = Color.FromArgb(46, 45, 62);
    private static readonly Color Ink = Color.FromArgb(245, 243, 252);
    private static readonly Color MutedInk = Color.FromArgb(181, 176, 196);
    private static readonly Color Accent = Color.FromArgb(180, 161, 254);
    private static readonly Color ErrorInk = Color.FromArgb(255, 170, 176);
    private static readonly string[] ImageExtensions = [".jpg", ".jpeg", ".png", ".bmp"];

    private readonly string modelPath;
    private readonly TableLayoutPanel workspace = new() { Dock = DockStyle.Fill, Margin = Padding.Empty, ColumnCount = 2, RowCount = 2 };
    private readonly Panel previewPane = new() { Dock = DockStyle.Fill, Margin = Padding.Empty, Padding = new Padding(18) };
    private readonly PictureBox photo = new() { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom, AccessibleName = "Image preview" };
    private readonly Label empty = LabelAt("Open or drop an image", ContentAlignment.MiddleCenter);
    private readonly Label fileName = LabelAt("", ContentAlignment.MiddleLeft);
    private readonly Label prediction = LabelAt("—", ContentAlignment.MiddleLeft);
    private readonly Label scoreCaption = LabelAt("Model score", ContentAlignment.MiddleLeft);
    private readonly Label scoreText = LabelAt("—", ContentAlignment.MiddleRight);
    private readonly Label status = LabelAt("", ContentAlignment.TopLeft);
    private readonly Button openImage = new() { Text = "Open image", AccessibleName = "Open image", Width = 154, Height = 36 };
    private readonly ScoreTrack scoreTrack = new();
    private readonly Bitmap folderIcon = CreateFolderIcon();
    private readonly TableLayoutPanel results = new() { ColumnCount = 1, RowCount = 6, Dock = DockStyle.Fill, Margin = Padding.Empty };
    private readonly Font predictionFont = new("Segoe UI", 28, FontStyle.Regular);
    private bool stacked;
    private bool busy;
    private bool dropHighlighted;
    private Font? fittedPredictionFont;

    internal ClassifierForm(string modelPath)
    {
        this.modelPath = modelPath;
        Text = "ImageClassifier";
        BackColor = Workspace;
        ForeColor = Ink;
        Font = new Font("Segoe UI", 10);
        MinimumSize = new Size(620, 540);
        ClientSize = new Size(1024, 678);
        StartPosition = FormStartPosition.CenterScreen;
        DoubleBuffered = true;
        BuildLayout();
        openImage.Click += async (_, _) => await ChooseImageAsync();
        workspace.SizeChanged += (_, _) => UpdateWorkspaceLayout();
        UpdateWorkspaceLayout();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int enabled = 1;
        DwmSetWindowAttribute(Handle, 20, ref enabled, sizeof(int));
    }

    private void BuildLayout()
    {
        var root = new TableLayoutPanel { ColumnCount = 1, RowCount = 2, Dock = DockStyle.Fill, Margin = Padding.Empty };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 61));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var toolbar = new TableLayoutPanel
        {
            ColumnCount = 2,
            RowCount = 1,
            Dock = DockStyle.Fill,
            Margin = Padding.Empty,
            Padding = new Padding(18, 0, 18, 0),
            BackColor = Surface
        };
        toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 172));
        toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        openImage.Anchor = AnchorStyles.Left;
        openImage.Margin = Padding.Empty;
        openImage.FlatStyle = FlatStyle.Flat;
        openImage.FlatAppearance.BorderSize = 0;
        openImage.FlatAppearance.MouseOverBackColor = Color.FromArgb(200, 185, 255);
        openImage.FlatAppearance.MouseDownBackColor = Color.FromArgb(157, 135, 240);
        openImage.BackColor = Accent;
        openImage.ForeColor = Workspace;
        openImage.UseVisualStyleBackColor = false;
        openImage.Image = folderIcon;
        openImage.TextImageRelation = TextImageRelation.ImageBeforeText;
        fileName.AutoEllipsis = true;
        toolbar.Controls.Add(openImage, 0, 0);
        toolbar.Controls.Add(fileName, 1, 0);

        photo.BackColor = Workspace;
        empty.BackColor = Workspace;
        previewPane.Controls.Add(photo);
        previewPane.Controls.Add(empty);
        empty.BringToFront();
        foreach (Control target in new Control[] { previewPane, photo, empty })
        {
            target.AllowDrop = true;
            target.DragEnter += OnPreviewDragEnter;
            target.DragLeave += (_, _) => HighlightDrop(false);
            target.DragDrop += OnPreviewDropAsync;
        }
        previewPane.Paint += (_, e) =>
        {
            if (!dropHighlighted) return;
            Rectangle outline = Rectangle.Inflate(previewPane.ClientRectangle, -8, -8);
            if (outline.Width <= 0 || outline.Height <= 0) return;
            using var pen = new Pen(Accent, 2);
            e.Graphics.DrawRectangle(pen, outline);
        };

        results.BackColor = Surface;
        results.Padding = new Padding(24, 20, 24, 14);
        results.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        results.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
        results.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
        results.RowStyles.Add(new RowStyle(SizeType.Absolute, 1));
        results.RowStyles.Add(new RowStyle(SizeType.Absolute, 31));
        results.RowStyles.Add(new RowStyle(SizeType.Absolute, 8));
        results.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        prediction.Font = predictionFont;
        prediction.TextChanged += (_, _) => FitPredictionText();
        prediction.SizeChanged += (_, _) => FitPredictionText();
        prediction.ForeColor = Ink;
        prediction.AutoEllipsis = true;
        scoreText.ForeColor = Ink;
        status.Padding = new Padding(0, 10, 0, 0);
        var scoreRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
        scoreRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 65));
        scoreRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 35));
        scoreRow.Controls.Add(scoreCaption, 0, 0);
        scoreRow.Controls.Add(scoreText, 1, 0);

        results.Controls.Add(LabelAt("Prediction", ContentAlignment.MiddleLeft), 0, 0);
        results.Controls.Add(prediction, 0, 1);
        results.Controls.Add(new Panel { BackColor = Edge, Dock = DockStyle.Fill, Margin = Padding.Empty }, 0, 2);
        results.Controls.Add(scoreRow, 0, 3);
        results.Controls.Add(scoreTrack, 0, 4);
        results.Controls.Add(status, 0, 5);

        workspace.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 70));
        workspace.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30));
        workspace.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        workspace.RowStyles.Add(new RowStyle(SizeType.Absolute, 0));
        workspace.Controls.Add(previewPane, 0, 0);
        workspace.Controls.Add(results, 1, 0);
        root.Controls.Add(toolbar, 0, 0);
        root.Controls.Add(workspace, 0, 1);
        Controls.Add(root);
    }

    private void UpdateWorkspaceLayout()
    {
        bool compact = workspace.Width < 760;
        if (stacked == compact) return;
        stacked = compact;
        workspace.SuspendLayout();
        workspace.ColumnStyles[0].Width = compact ? 100 : 70;
        workspace.ColumnStyles[1].Width = compact ? 0 : 30;
        workspace.RowStyles[1].Height = compact ? 186 : 0;
        workspace.SetCellPosition(results, compact ? new TableLayoutPanelCellPosition(0, 1) : new TableLayoutPanelCellPosition(1, 0));
        workspace.ResumeLayout();
    }

    private void FitPredictionText()
    {
        int available = prediction.ClientSize.Width - 4;
        if (available <= 0) return;

        int preferredWidth = TextRenderer.MeasureText(prediction.Text, predictionFont).Width;
        float size = preferredWidth <= available ? predictionFont.Size
            : Math.Max(1f, MathF.Floor(predictionFont.Size * available / preferredWidth * 2) / 2);
        if (Math.Abs(prediction.Font.Size - size) < 0.01f) return;

        Font? previous = fittedPredictionFont;
        fittedPredictionFont = size < predictionFont.Size ? new Font(predictionFont.FontFamily, size, predictionFont.Style) : null;
        prediction.Font = fittedPredictionFont ?? predictionFont;
        previous?.Dispose();
    }

    private async Task ChooseImageAsync()
    {
        if (busy) return;
        string pattern = string.Join(';', ImageExtensions.Select(extension => "*" + extension));
        using var dialog = new OpenFileDialog { Title = "Open image", Filter = $"Image files ({pattern})|{pattern}" };
        if (dialog.ShowDialog(this) == DialogResult.OK) await AnalyzeImageAsync(dialog.FileName);
    }

    private void OnPreviewDragEnter(object? sender, DragEventArgs e)
    {
        bool accepted = FindDroppedImage(e) is not null;
        e.Effect = accepted ? DragDropEffects.Copy : DragDropEffects.None;
        HighlightDrop(accepted);
    }

    private async void OnPreviewDropAsync(object? sender, DragEventArgs e)
    {
        HighlightDrop(false);
        if (FindDroppedImage(e) is string path)
            await AnalyzeImageAsync(path);
    }

    private string? FindDroppedImage(DragEventArgs e)
    {
        if (busy || (e.AllowedEffect & DragDropEffects.Copy) == 0
            || e.Data?.GetData(DataFormats.FileDrop, autoConvert: false) is not string[] { Length: 1 } paths)
            return null;

        string path = paths[0];
        return ImageExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase) && File.Exists(path)
            ? path
            : null;
    }

    private void HighlightDrop(bool highlighted)
    {
        if (dropHighlighted == highlighted) return;
        dropHighlighted = highlighted;
        previewPane.Invalidate();
    }

    internal async Task AnalyzeImageAsync(string path)
    {
        if (busy) return;
        busy = true;
        openImage.Enabled = false;
        prediction.Text = "—";
        scoreText.Text = "—";
        scoreTrack.SetScore(null);
        status.ForeColor = MutedInk;
        status.Text = "Loading image…";
        fileName.Text = "";
        ReplaceImage(null);

        try
        {
            Bitmap bitmap = await Task.Run(() =>
            {
                using var image = Image.FromFile(path);
                return new Bitmap(image);
            });
            if (IsDisposed) { bitmap.Dispose(); return; }
            ReplaceImage(bitmap);
            fileName.Text = Path.GetFileName(path);
            status.Text = "Analyzing image…";

            FlowerPrediction result = await Task.Run(() =>
            {
                using var classifier = new FlowerClassifier(modelPath);
                return classifier.Predict(path);
            });
            if (IsDisposed) return;
            prediction.Text = result.Label;
            scoreText.Text = result.ModelScore is float score ? FormattableString.Invariant($"{score * 100:0}%") : "—";
            scoreTrack.SetScore(result.ModelScore);
            status.Text = "";
        }
        catch (Exception error)
        {
            if (IsDisposed) return;
            status.ForeColor = ErrorInk;
            status.Text = photo.Image is null ? "Could not open this image."
                : error is FileNotFoundException && !File.Exists(modelPath) ? "Flower model is missing."
                : "Could not analyze this image. Check that the model is valid.";
        }
        finally
        {
            busy = false;
            if (!IsDisposed) openImage.Enabled = true;
        }
    }

    private void ReplaceImage(Image? next)
    {
        Image? previous = photo.Image;
        photo.Image = next;
        empty.Visible = next is null;
        previous?.Dispose();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            photo.Image?.Dispose();
            folderIcon.Dispose();
            fittedPredictionFont?.Dispose();
            predictionFont.Dispose();
            Font.Dispose();
        }
        base.Dispose(disposing);
    }

    private static Bitmap CreateFolderIcon()
    {
        var icon = new Bitmap(20, 17);
        using var graphics = Graphics.FromImage(icon);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var ink = new Pen(Workspace, 1.35f) { LineJoin = LineJoin.Round };
        graphics.DrawPolygon(ink, [new PointF(2, 3), new PointF(7, 3), new PointF(9, 5),
            new PointF(17, 5), new PointF(17, 14), new PointF(2, 14)]);
        graphics.DrawLine(ink, 2, 7, 17, 7);
        return icon;
    }

    private static Label LabelAt(string text, ContentAlignment alignment) => new()
    {
        Text = text,
        TextAlign = alignment,
        Dock = DockStyle.Fill,
        ForeColor = MutedInk,
        Margin = Padding.Empty
    };

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(nint window, int attribute, ref int value, int valueSize);

    private sealed class ScoreTrack : Control
    {
        private float? score;

        public ScoreTrack()
        {
            DoubleBuffered = true;
            Dock = DockStyle.Fill;
            Margin = Padding.Empty;
        }

        public void SetScore(float? value)
        {
            score = value;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using var track = new SolidBrush(Edge);
            e.Graphics.FillRectangle(track, ClientRectangle);
            if (score is not float value) return;
            using var fill = new SolidBrush(Accent);
            e.Graphics.FillRectangle(fill, 0, 0, (int)Math.Round(Width * value), Height);
        }
    }
}
