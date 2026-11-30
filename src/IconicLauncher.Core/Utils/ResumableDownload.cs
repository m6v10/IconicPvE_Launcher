using System.Net;
using System.Net.Http.Headers;
using Serilog;

namespace IconicLauncher.Core.Utils;

public static class ResumableDownload
{
    public const int MaxAttempts = 60;

    public static async Task DownloadAsync(HttpClient http, string url, string destination, IProgress<double>? progress, CancellationToken ct, int retryDelayMs = 500)
    {
        await using var target = new FileStream(destination, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true);
        var buffer = new byte[81920];
        long downloaded = 0;
        long total = 0;
        for (var attempt = 1; ; attempt++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            if (downloaded > 0)
            {
                request.Headers.Range = new RangeHeaderValue(downloaded, null);
            }
            try
            {
                using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
                response.EnsureSuccessStatusCode();
                var partial = response.StatusCode == HttpStatusCode.PartialContent;
                if (downloaded > 0 && !partial)
                {
                    downloaded = 0;
                    target.SetLength(0);
                    target.Position = 0;
                }
                if (total == 0)
                {
                    total = partial
                        ? response.Content.Headers.ContentRange?.Length ?? 0
                        : response.Content.Headers.ContentLength ?? 0;
                }
                await using var source = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
                int read;
                while ((read = await source.ReadAsync(buffer.AsMemory(0, buffer.Length), ct).ConfigureAwait(false)) > 0)
                {
                    await target.WriteAsync(buffer.AsMemory(0, read), ct).ConfigureAwait(false);
                    downloaded += read;
                    if (total > 0)
                    {
                        progress?.Report(Math.Min(1.0, (double)downloaded / total));
                    }
                }
                if (total == 0 || downloaded >= total)
                {
                    break;
                }
            }
            catch (HttpRequestException ex) when (ex.StatusCode is null && !ct.IsCancellationRequested)
            {
                Log.Information("Download of {Url} cut at {Bytes} bytes: {Message}", url, downloaded, ex.Message);
            }
            catch (IOException ex) when (!ct.IsCancellationRequested)
            {
                Log.Information("Download of {Url} cut at {Bytes} bytes: {Message}", url, downloaded, ex.Message);
            }
            if (attempt >= MaxAttempts)
            {
                throw new IOException($"Download incomplete after {attempt} attempts ({downloaded} of {total} bytes)");
            }
            if (retryDelayMs > 0)
            {
                await Task.Delay(retryDelayMs, ct).ConfigureAwait(false);
            }
        }
        await target.FlushAsync(ct).ConfigureAwait(false);
        progress?.Report(1.0);
    }
}
