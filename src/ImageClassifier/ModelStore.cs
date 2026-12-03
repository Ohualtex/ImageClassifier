using System.Net.Http;
using System.Security.Cryptography;

namespace ImageClassifier;

internal sealed class ModelStore(HttpClient httpClient, string bundledPath, string cachedPath)
{
    private const string DownloadUrl =
        "https://github.com/Ohualtex/ImageClassifier/releases/download/golden-assets/ImageClassifier-flowers-5class-v1.zip";
    private const long ModelLength = 59_464_038;
    private const string ModelSha256 = "7562B16A388A08770308E46B302D0B6B82738365DF674A8365FB401B7FA79352";

    internal async Task<string> GetModelAsync(Action onDownload, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (File.Exists(bundledPath)) return bundledPath;

        if (File.Exists(cachedPath) && await IsVerifiedAsync(cachedPath, cancellationToken).ConfigureAwait(false))
            return cachedPath;

        onDownload();
        Directory.CreateDirectory(Path.GetDirectoryName(cachedPath)!);
        string temporaryPath = $"{cachedPath}.{Guid.NewGuid():N}.partial";
        using var download = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        download.CancelAfter(TimeSpan.FromMinutes(2));
        CancellationToken token = download.Token;
        try
        {
            using var response = await httpClient.GetAsync(DownloadUrl, HttpCompletionOption.ResponseHeadersRead, token)
                .ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            if (response.Content.Headers.ContentLength is long length && length != ModelLength)
                throw new InvalidDataException("Unexpected model download size.");

            await using (Stream input = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false))
            await using (var output = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                bufferSize: 65536, useAsync: true))
            {
                byte[] buffer = new byte[65536];
                long total = 0;
                int read;
                while ((read = await input.ReadAsync(buffer, token).ConfigureAwait(false)) > 0)
                {
                    total += read;
                    if (total > ModelLength) throw new InvalidDataException("Model download exceeded its expected size.");
                    await output.WriteAsync(buffer.AsMemory(0, read), token).ConfigureAwait(false);
                }
            }

            if (!await IsVerifiedAsync(temporaryPath, token).ConfigureAwait(false))
                throw new InvalidDataException("Model download did not pass verification.");

            token.ThrowIfCancellationRequested();
            try
            {
                File.Move(temporaryPath, cachedPath, overwrite: true);
            }
            catch (IOException) when (File.Exists(cachedPath))
            {
                // Another instance may have installed the verified model first.
                if (!await IsVerifiedAsync(cachedPath, token).ConfigureAwait(false)) throw;
            }
            return cachedPath;
        }
        finally
        {
            File.Delete(temporaryPath);
        }
    }

    private static async Task<bool> IsVerifiedAsync(string path, CancellationToken cancellationToken)
    {
        await using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete,
            bufferSize: 65536, useAsync: true);
        if (file.Length != ModelLength) return false;
        byte[] hash = await SHA256.HashDataAsync(file, cancellationToken).ConfigureAwait(false);
        return Convert.ToHexString(hash) == ModelSha256;
    }
}
