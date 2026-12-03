namespace ImageClassifier;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        string modelPath = Path.Combine(AppContext.BaseDirectory, "models", "flowers.zip");
        using Stream iconStream = typeof(Program).Assembly.GetManifestResourceStream("ImageClassifier.AppIcon")!;
        using var icon = new Icon(iconStream);
        Application.Run(new ClassifierForm(modelPath) { Icon = icon });
    }
}
