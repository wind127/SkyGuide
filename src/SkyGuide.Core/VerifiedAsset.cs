using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;

namespace SkyGuide.Core;

/// <summary>Resume a pinned optional asset without trusting any partial bytes until the final digest matches.</summary>
public sealed record VerifiedAsset(Uri Source, long Length, string Sha256)
{
    public async Task ReceiveAsync(HttpClient http, Stream file, IProgress<int> progress, CancellationToken ct,
        int? maxRange = null)
    {
        if (!file.CanSeek || !file.CanWrite || !file.CanRead || Source.Scheme != Uri.UriSchemeHttps || Length <= 0)
            throw new ArgumentException("Expected an HTTPS asset and a seekable, readable and writable stream.");
        if (maxRange is <= 0) throw new ArgumentOutOfRangeException(nameof(maxRange));
        if (file.Length > Length) file.SetLength(0);

        // Count transient failures per range, but cap full restarts even when a server
        // ignores ranges or repeatedly supplies a complete file with an invalid digest.
        int failures = 0, restarts = 0;
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                while (file.Length < Length)
                {
                    long before = file.Length;
                    using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    deadline.CancelAfter(TimeSpan.FromMinutes(maxRange == null ? 12 : 4));
                    bool restarted = await AppendAsync(http, file, progress, deadline.Token, maxRange);
                    if (restarted && before > 0) restarts++;
                    if (file.Length <= before) throw new EndOfStreamException();
                    if (maxRange == null) break;
                    failures = 0;
                }
                if (file.Length != Length) throw new EndOfStreamException();
                file.Position = 0;
                byte[] hash = await SHA256.HashDataAsync(file, ct);
                if (Convert.ToHexString(hash) == Sha256) return;
                // A partial file might belong to an older download. Retry from byte zero.
                file.SetLength(0);
                restarts++;
                throw new InvalidDataException("Model checksum failed.");
            }
            catch (Exception ex) when (failures < 2 && restarts < 3 && !ct.IsCancellationRequested &&
                ex is IOException or InvalidDataException or HttpRequestException or OperationCanceledException)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(400 * ++failures), ct);
            }
        }
    }

    private async Task<bool> AppendAsync(HttpClient http, Stream file, IProgress<int> progress, CancellationToken ct, int? maxRange)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, Source);
        long? end = maxRange is { } limit ? Math.Min(Length - 1, file.Length + limit - 1) : null;
        if (file.Length != 0 || end != null) request.Headers.Range = new RangeHeaderValue(file.Length, end);
        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        response.EnsureSuccessStatusCode();
        long expected;
        if (response.StatusCode == HttpStatusCode.PartialContent)
        {
            var range = response.Content.Headers.ContentRange;
            if (range?.From != file.Length || range.Length != Length || range.To != (end ?? Length - 1))
                throw new InvalidDataException("Unexpected download range.");
            expected = end + 1 ?? Length;
        }
        else if (response.StatusCode == HttpStatusCode.OK)
        {
            expected = Length;
            file.SetLength(0);
        }
        else throw new InvalidDataException("Unexpected download response.");

        file.Position = file.Length;
        await using var input = await response.Content.ReadAsStreamAsync(ct);
        var buffer = new byte[65536];
        int size, last = -1;
        while ((size = await input.ReadAsync(buffer, ct)) > 0)
        {
            if (size > expected - file.Length) throw new InvalidDataException("Unexpected download length.");
            await file.WriteAsync(buffer.AsMemory(0, size), ct);
            int percent = (int)(file.Length * 100 / Length);
            if (percent != last) progress.Report(last = percent);
        }
        if (file.Length != expected) throw new EndOfStreamException();
        return response.StatusCode == HttpStatusCode.OK;
    }
}
