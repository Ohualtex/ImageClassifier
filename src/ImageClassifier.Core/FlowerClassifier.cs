using Microsoft.ML;
using Microsoft.ML.Data;

namespace ImageClassifier.Core;

public sealed class FlowerImage
{
    public string ImagePath { get; set; } = "";
    public string Label { get; set; } = "";
}

public sealed record ClassScore(string Label, float Value);

public sealed class FlowerPrediction
{
    [ColumnName("PredictedLabel")]
    public string Label { get; set; } = "";

    public float[] Score { get; set; } = [];

    [NoColumn]
    public IReadOnlyList<ClassScore> ClassScores { get; internal set; } = [];

    public float? ModelScore
    {
        get
        {
            if (Score.Length == 0) return null;
            float score = Score.Max();
            return float.IsFinite(score) && score is >= 0 and <= 1 ? score : null;
        }
    }
}

public sealed class FlowerClassifier : IDisposable
{
    private readonly PredictionEngine<FlowerImage, FlowerPrediction> engine;
    private readonly string[] scoreLabels;

    public FlowerClassifier(string modelPath)
    {
        if (!File.Exists(modelPath))
            throw new FileNotFoundException("The flower model is missing.", modelPath);

        var ml = new MLContext();
        var model = ml.Model.Load(modelPath, out var inputSchema);
        scoreLabels = ReadScoreLabels(model.GetOutputSchema(inputSchema));
        engine = ml.Model.CreatePredictionEngine<FlowerImage, FlowerPrediction>(model);
    }

    public FlowerPrediction Predict(string imagePath)
    {
        var result = engine.Predict(new FlowerImage { ImagePath = Path.GetFullPath(imagePath) });
        if (string.IsNullOrWhiteSpace(result.Label))
            throw new InvalidDataException("The model returned no category.");
        if (scoreLabels.Length > 0 && scoreLabels.Length == result.Score.Length
            && Array.TrueForAll(result.Score, score => float.IsFinite(score) && score is >= 0 and <= 1))
        {
            result.ClassScores = scoreLabels.Zip(result.Score, (label, score) => new ClassScore(label, score))
                .OrderByDescending(score => score.Value)
                .ThenByDescending(score => score.Label == result.Label)
                .ToArray();
        }
        return result;
    }

    private static string[] ReadScoreLabels(DataViewSchema schema)
    {
        if (schema.GetColumnOrNull("Score") is not DataViewSchema.Column column || !column.HasSlotNames())
            return [];

        VBuffer<ReadOnlyMemory<char>> names = default;
        column.GetSlotNames(ref names);
        string[] labels = names.DenseValues().Select(name => name.ToString()).ToArray();
        return labels.Any(string.IsNullOrWhiteSpace) || labels.Distinct(StringComparer.Ordinal).Count() != labels.Length
            ? []
            : labels;
    }

    public void Dispose() => engine.Dispose();
}
