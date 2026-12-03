using System.Security.Cryptography;
using ImageClassifier.Core;
using Microsoft.ML;
using Microsoft.ML.Transforms.Image;

const int samplesPerClass = 200;
const int testPerClass = 40;
if (args.Length != 2)
{
    Console.Error.WriteLine("Usage: ImageClassifier.Trainer <flower_photos_folder> <output_model.zip>");
    return 2;
}

try
{
    string source = Path.GetFullPath(args[0]);
    string output = Path.GetFullPath(args[1]);
    (string Folder, string Label)[] classes =
    [
        ("daisy", "Daisy"),
        ("sunflowers", "Sunflower"),
        ("dandelion", "Dandelion"),
        ("roses", "Rose"),
        ("tulips", "Tulip")
    ];
    var allHashes = new HashSet<string>(StringComparer.Ordinal);
    var training = new List<FlowerImage>();
    var testing = new List<FlowerImage>();
    var random = new Random(42);

    foreach (var flower in classes)
    {
        string folder = Path.Combine(source, flower.Folder);
        var files = Directory.EnumerateFiles(folder, "*.jpg").Order(StringComparer.Ordinal).ToArray();
        random.Shuffle(files);
        var examples = new List<FlowerImage>();
        foreach (string path in files)
        {
            using var image = File.OpenRead(path);
            if (!allHashes.Add(Convert.ToHexString(SHA256.HashData(image)))) continue;
            examples.Add(new FlowerImage { ImagePath = path, Label = flower.Label });
            if (examples.Count == samplesPerClass) break;
        }
        if (examples.Count < samplesPerClass)
            throw new InvalidDataException($"Expected at least {samplesPerClass} unique JPGs in {folder}.");

        testing.AddRange(examples.Take(testPerClass));
        training.AddRange(examples.Skip(testPerClass));
    }

    var ml = new MLContext(seed: 42);
    var train = ml.Data.LoadFromEnumerable(training);
    var test = ml.Data.LoadFromEnumerable(testing);
    var pipeline = ml.Transforms.LoadImages("Image", imageFolder: "", nameof(FlowerImage.ImagePath))
        .Append(ml.Transforms.ResizeImages("Image", 224, 224, resizing: ImageResizingEstimator.ResizingKind.IsoPad))
        .Append(ml.Transforms.ExtractPixels("Pixels", "Image"))
        .Append(ml.Transforms.DnnFeaturizeImage("Features",
            input => input.ModelSelector.ResNet18(ml, input.OutputColumn, input.InputColumn), "Pixels"))
        .Append(ml.Transforms.Conversion.MapValueToKey("LabelKey", nameof(FlowerImage.Label)))
        .AppendCacheCheckpoint(ml)
        .Append(ml.MulticlassClassification.Trainers.SdcaMaximumEntropy("LabelKey", "Features"))
        .Append(ml.Transforms.Conversion.MapKeyToValue("PredictedLabel"));

    Console.WriteLine($"Training on {training.Count} images. Evaluating on {testing.Count} held-out images.");
    var model = pipeline.Fit(train);
    var results = model.Transform(test);
    var metrics = ml.MulticlassClassification.Evaluate(results, labelColumnName: "LabelKey");
    Console.WriteLine(FormattableString.Invariant($"Micro accuracy: {metrics.MicroAccuracy:P2}; macro accuracy: {metrics.MacroAccuracy:P2}"));
    var rows = ml.Data.CreateEnumerable<EvaluatedFlower>(results, reuseRowObject: false).ToArray();
    foreach (var group in rows.GroupBy(row => row.Label))
    {
        int correct = group.Count(row => row.Label == row.PredictedLabel);
        Console.WriteLine($"{group.Key}: {correct}/{group.Count()}");
        var example = group.FirstOrDefault(row => row.Label == row.PredictedLabel);
        if (example is not null) Console.WriteLine($"Example: {example.ImagePath}");
    }

    Directory.CreateDirectory(Path.GetDirectoryName(output)!);
    ml.Model.Save(model, train.Schema, output);
    Console.WriteLine($"Saved {output}");
    return 0;
}
catch (Exception error)
{
    Console.Error.WriteLine(error.Message);
    return 1;
}

internal sealed class EvaluatedFlower
{
    public string Label { get; set; } = "";
    public string PredictedLabel { get; set; } = "";
    public string ImagePath { get; set; } = "";
}
