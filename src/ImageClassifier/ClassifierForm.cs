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

    private readonly ModelStore modelStore;
    private readonly CancellationTokenSource lifetime = new();
    private Task<string?>? modelTask;
    private string? displayedImagePath;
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
    private readonly Button retryModel = new() { Text = "Retry download", AutoSize = true, Visible = false };
    private readonly ScoreTrack scoreTrack = new(Edge, Accent);
    private readonly ClassScoreList classScores = new(Ink, MutedInk, Accent, Edge) { Visible = false };
    private readonly Bitmap folderIcon = CreateFolderIcon();
    private readonly TableLayoutPanel results = new() { ColumnCount = 1, RowCount = 8, Dock = DockStyle.Fill, Margin = Padding.Empty };
    private readonly Font predictionFont = new("Segoe UI", 28, FontStyle.Regular);
    private bool stacked;
    private bool showingClassScores;
    private bool busy;
    private bool dropHighlighted;
    private Font? fittedPredictionFont;

    internal ClassifierForm(ModelStore modelStore)
    {
        this.modelStore = modelStore;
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
        retryModel.Click += async (_, _) => await RetryModelAsync();
        Shown += async (_, _) => await GetModelAsync();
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
        results.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        results.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        results.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        prediction.Font = predictionFont;
        prediction.TextChanged += (_, _) => FitPredictionText();
        results.SizeChanged += (_, _) => FitPredictionText();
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
        retryModel.Anchor = AnchorStyles.Left;
        retryModel.Margin = Padding.Empty;
        retryModel.FlatStyle = FlatStyle.Flat;
        retryModel.FlatAppearance.BorderColor = Edge;
        retryModel.ForeColor = Accent;
        results.Controls.Add(retryModel, 0, 6);
        results.Controls.Add(classScores, 0, 7);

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
        if (stacked == compact)
        {
            UpdateResultsHeight();
            return;
        }
        stacked = compact;
        workspace.SuspendLayout();
        workspace.ColumnStyles[0].Width = compact ? 100 : 70;
        workspace.ColumnStyles[1].Width = compact ? 0 : 30;
        UpdateResultsHeight();
        classScores.SetCompact(compact);
        workspace.SetCellPosition(results, compact ? new TableLayoutPanelCellPosition(0, 1) : new TableLayoutPanelCellPosition(1, 0));
        workspace.ResumeLayout();
    }

    private void FitPredictionText()
    {
        int available = results.ClientSize.Width - results.Padding.Horizontal - 4;
        if (available <= 0) return;

        Size preferred = TextRenderer.MeasureText(prediction.Text, predictionFont, Size.Empty, TextFormatFlags.NoPadding);
        float scale = Math.Min((float)available / preferred.Width, (results.RowStyles[1].Height - 4) / preferred.Height);
        float size = scale >= 1 ? predictionFont.Size : Math.Max(1f, MathF.Floor(predictionFont.Size * scale * 2) / 2);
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

    private Task<string?> GetModelAsync() => modelTask ??= PrepareModelAsync();

    private async Task<string?> PrepareModelAsync()
    {
        CancellationToken token = lifetime.Token;
        IProgress<string> progress = new Progress<string>(message =>
        {
            if (!IsDisposed && !busy)
                status.Text = message;
        });

        try
        {
            string path = await Task.Run(() => modelStore.GetModelAsync(() => progress.Report("Downloading flower model…"), token), token);
            if (!IsDisposed && !busy) status.Text = "";
            return path;
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            return null;
        }
        catch (Exception error) when (error is HttpRequestException or IOException or UnauthorizedAccessException
            or OperationCanceledException or InvalidDataException)
        {
            if (!IsDisposed)
            {
                SetRetryVisible(true);
                if (!busy) ShowModelError();
            }
            return null;
        }
    }

    private void SetRetryVisible(bool visible)
    {
        retryModel.Visible = visible;
        UpdateResultsHeight();
    }

    private void UpdateResultsHeight()
    {
        int scoreHeight = Math.Clamp(workspace.ClientSize.Height - 205, 232, 280);
        float height = !stacked ? 0 : showingClassScores ? scoreHeight : retryModel.Visible ? 230 : 202;
        if (workspace.RowStyles[1].Height != height) workspace.RowStyles[1].Height = height;
    }

    private void ShowClassScores(IReadOnlyList<ClassScore> scores, string predictedLabel)
    {
        showingClassScores = scores.Count > 0;
        results.SuspendLayout();
        classScores.SetScores(scores, predictedLabel);
        classScores.Visible = showingClassScores;
        results.RowStyles[3].Height = showingClassScores ? 0 : 31;
        results.RowStyles[4].Height = showingClassScores ? 0 : 8;
        results.RowStyles[5].Height = showingClassScores ? 0 : 48;
        results.ResumeLayout();
        UpdateResultsHeight();
    }

    private void ShowModelError()
    {
        status.ForeColor = ErrorInk;
        status.Text = "Could not prepare the flower model.";
    }

    private async Task RetryModelAsync()
    {
        if (busy) return;
        SetRetryVisible(false);
        status.ForeColor = MutedInk;
        status.Text = "";
        modelTask = null;
        string? previousImage = displayedImagePath;
        if (await GetModelAsync() is not null && !IsDisposed && !busy
            && previousImage is not null && displayedImagePath == previousImage)
        {
            await AnalyzeImageAsync(previousImage);
        }
    }

    internal async Task AnalyzeImageAsync(string path)
    {
        if (busy) return;
        busy = true;
        openImage.Enabled = false;
        prediction.Text = "—";
        scoreText.Text = "—";
        scoreTrack.SetScore(null);
        ShowClassScores([], "");
        status.ForeColor = MutedInk;
        status.Text = "Loading image…";
        fileName.Text = "";
        displayedImagePath = null;
        retryModel.Enabled = false;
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
            displayedImagePath = path;
            Task<string?> pendingModel = GetModelAsync();
            if (!pendingModel.IsCompleted) status.Text = "Preparing flower model…";
            string? modelPath = await pendingModel;
            if (IsDisposed) return;
            if (modelPath is null)
            {
                ShowModelError();
                return;
            }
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
            ShowClassScores(result.ClassScores, result.Label);
            status.Text = "";
        }
        catch (Exception)
        {
            if (IsDisposed) return;
            status.ForeColor = ErrorInk;
            status.Text = photo.Image is null ? "Could not open this image."
                : "Could not analyze this image. Check that the model is valid.";
        }
        finally
        {
            busy = false;
            if (!IsDisposed)
            {
                openImage.Enabled = true;
                retryModel.Enabled = true;
            }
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
        if (disposing && !IsDisposed)
        {
            lifetime.Cancel();
            lifetime.Dispose();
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
}
