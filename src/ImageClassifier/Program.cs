namespace ImageClassifier;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        string modelPath = Path.Combine(AppContext.BaseDirectory, "models", "flowers.zip");
        Application.Run(new ClassifierForm(modelPath));
    }
}
