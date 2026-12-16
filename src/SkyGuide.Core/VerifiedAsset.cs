using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;

namespace SkyGuide.Core;

/// <summary>Resume a pinned optional asset without trusting any partial bytes until the final digest matches.</summary>
public sealed record VerifiedAsset(Uri Source, long Length, string Sha256)
{
    public async Task ReceiveAsync(HttpClient http, Stream file, IProgress<int> progress, CancellationToken ct)
    {
        if (!file.CanSeek || !file.CanWrite || !file.CanRead || Source.Scheme != Uri.UriSchemeHttps || Length <= 0)
            throw new ArgumentException("Expected an HTTPS asset and a seekable, readable and writable stream.");
        if (file.Length > Length) file.SetLength(0);

        for (int attempt = 0; attempt < 3; attempt++)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                if (file.Length < Length) await AppendAsync(http, file, progress, ct);
                if (file.Length != Length) throw new EndOfStreamException();
                file.Position = 0;
                byte[] hash = await SHA256.HashDataAsync(file, ct);
                if (Convert.ToHexString(hash) == Sha256) return;
                // A partial file might belong to an older download. Retry from byte zero.
                file.SetLength(0);
                throw new InvalidDataException("Model checksum failed.");
            }
            catch (Exception ex) when (attempt < 2 && !ct.IsCancellationRequested &&
                ex is IOException or InvalidDataException or HttpRequestException)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(400 * (attempt + 1)), ct);
            }
        }
        throw new InvalidDataException("Model download incomplete.");
    }

    private async Task AppendAsync(HttpClient http, Stream file, IProgress<int> progress, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, Source);
        if (file.Length != 0) request.Headers.Range = new RangeHeaderValue(file.Length, null);
        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        if (response.StatusCode == HttpStatusCode.RequestedRangeNotSatisfiable) file.SetLength(0);
        response.EnsureSuccessStatusCode();
        if (response.StatusCode == HttpStatusCode.PartialContent)
        {
            var range = response.Content.Headers.ContentRange;
            if (range?.From != file.Length || range.Length != Length)
            {
                file.SetLength(0);
                throw new InvalidDataException("Unexpected download range.");
            }
        }
        else if (response.StatusCode == HttpStatusCode.OK) file.SetLength(0);
        else throw new InvalidDataException("Unexpected download response.");

        file.Position = file.Length;
        await using var input = await response.Content.ReadAsStreamAsync(ct);
        var buffer = new byte[65536];
        int size, last = -1;
        while ((size = await input.ReadAsync(buffer, ct)) > 0)
        {
            if (size > Length - file.Length) throw new InvalidDataException("Unexpected download length.");
            await file.WriteAsync(buffer.AsMemory(0, size), ct);
            int percent = (int)(file.Length * 100 / Length);
            if (percent != last) progress.Report(last = percent);
        }
    }
}
