using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using SkyGuide.Core;

namespace SkyGuide.Tests;

public class VerifiedAssetTests
{
    private static readonly byte[] Model = [4, 7, 17, 63, 9, 8, 5];
    private static readonly VerifiedAsset File = new(new("https://example.org/model.onnx"), Model.Length,
        Convert.ToHexString(SHA256.HashData(Model)));

    private sealed class Server(Func<HttpRequestMessage, HttpResponseMessage> answer) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromResult(answer(request));
    }

    [Fact]
    public async Task DownloadsLargeAssetsInBoundedRangesFromTheResumeOffset()
    {
        using var partial = new MemoryStream();
        partial.WriteByte(Model[0]);
        int requests = 0;
        using var http = new HttpClient(new Server(req =>
        {
            var range = req.Headers.Range!.Ranges.Single();
            int from = (int)range.From!.Value, to = (int)range.To!.Value;
            Assert.Equal(1 + requests++ * 2, from);
            Assert.Equal(from + 1, to);
            var response = new HttpResponseMessage(HttpStatusCode.PartialContent)
                { Content = new ByteArrayContent(Model[from..(to + 1)]) };
            response.Content.Headers.ContentRange = new ContentRangeHeaderValue(from, to, Model.Length);
            return response;
        }));
        await File.ReceiveAsync(http, partial, new Progress<int>(), default, maxRange: 2);
        Assert.Equal(3, requests);
        Assert.Equal(Model, partial.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RetriesAreBoundedPerRangeAndKeepTheLastValidPrefix(bool wrongRange)
    {
        using var partial = new MemoryStream();
        int requests = 0;
        using var http = new HttpClient(new Server(req =>
        {
            int start = (int)req.Headers.Range!.Ranges.Single().From!;
            Assert.Equal(requests / 2 * 2, start);
            var fault = ++requests % 2 != 0;
            if (fault && !wrongRange) return new(HttpStatusCode.ServiceUnavailable);
            int last = Math.Min(start + 1, Model.Length - 1);
            var result = new HttpResponseMessage(HttpStatusCode.PartialContent)
                { Content = new ByteArrayContent(Model[start..(last + 1)]) };
            result.Content.Headers.ContentRange = new ContentRangeHeaderValue(start, last, Model.Length + (fault ? 1 : 0));
            return result;
        }));
        await File.ReceiveAsync(http, partial, new Progress<int>(), default, maxRange: 2);
        Assert.Equal(8, requests);
        Assert.Equal(Model, partial.ToArray());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ResumesIfSupportedAndRestartsWhenRangeIsIgnored(bool range)
    {
        using var partial = new MemoryStream();
        partial.Write(Model, 0, 3);
        using var http = new HttpClient(new Server(req =>
        {
            Assert.Equal(3L, req.Headers.Range!.Ranges.Single().From);
            var result = new HttpResponseMessage(range ? HttpStatusCode.PartialContent : HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(range ? Model[3..] : Model)
            };
            if (range) result.Content.Headers.ContentRange = new ContentRangeHeaderValue(3, Model.Length - 1, Model.Length);
            return result;
        }));
        await File.ReceiveAsync(http, partial, new Progress<int>(), default);
        Assert.Equal(Model, partial.ToArray());
    }

    [Fact]
    public async Task DoesNotTrustACorruptCompletedDownload()
    {
        using var partial = new MemoryStream();
        partial.Write(new byte[Model.Length]);
        int requests = 0;
        using var http = new HttpClient(new Server(req =>
        {
            requests++;
            Assert.Null(req.Headers.Range);
            return new(HttpStatusCode.OK) { Content = new ByteArrayContent(Model) };
        }));
        await File.ReceiveAsync(http, partial, new Progress<int>(), default);
        Assert.Equal(1, requests);
        Assert.Equal(Model, partial.ToArray());
    }

    [Fact]
    public async Task RejectsRepeatedMismatchesAndHonorsCancellation()
    {
        using var partial = new MemoryStream();
        using var http = new HttpClient(new Server(_ => new(HttpStatusCode.OK)
            { Content = new ByteArrayContent(new byte[Model.Length]) }));
        await Assert.ThrowsAsync<InvalidDataException>(() => File.ReceiveAsync(http, partial, new Progress<int>(), default));
        Assert.Equal(0, partial.Length);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            File.ReceiveAsync(http, partial, new Progress<int>(), new(true)));
    }
}
