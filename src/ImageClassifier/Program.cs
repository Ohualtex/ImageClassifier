namespace ImageClassifier;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        string bundledModel = Path.Combine(AppContext.BaseDirectory, "models", "flowers.zip");
        string cachedModel = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ImageClassifier", "models", "flowers-5class-v1.zip");
        using var httpClient = new HttpClient();
        var modelStore = new ModelStore(httpClient, bundledModel, cachedModel);
        using Stream iconStream = typeof(Program).Assembly.GetManifestResourceStream("ImageClassifier.AppIcon")!;
        using var icon = new Icon(iconStream);
        Application.Run(new ClassifierForm(modelStore) { Icon = icon });
    }
}
