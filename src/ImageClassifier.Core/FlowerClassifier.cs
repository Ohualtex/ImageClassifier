using Microsoft.ML;
using Microsoft.ML.Data;

namespace ImageClassifier.Core;

public sealed class FlowerImage
{
    public string ImagePath { get; set; } = "";
    public string Label { get; set; } = "";
}

public sealed class FlowerPrediction
{
    [ColumnName("PredictedLabel")]
    public string Label { get; set; } = "";

    public float[] Score { get; set; } = [];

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

    public FlowerClassifier(string modelPath)
    {
        if (!File.Exists(modelPath))
            throw new FileNotFoundException("The flower model is missing.", modelPath);

        var ml = new MLContext();
        var model = ml.Model.Load(modelPath, out _);
        engine = ml.Model.CreatePredictionEngine<FlowerImage, FlowerPrediction>(model);
    }

    public FlowerPrediction Predict(string imagePath)
    {
        var result = engine.Predict(new FlowerImage { ImagePath = Path.GetFullPath(imagePath) });
        if (string.IsNullOrWhiteSpace(result.Label))
            throw new InvalidDataException("The model returned no category.");
        return result;
    }

    public void Dispose() => engine.Dispose();
}
