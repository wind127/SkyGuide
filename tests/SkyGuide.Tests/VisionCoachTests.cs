using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using SkyGuide.Core;

namespace SkyGuide.Tests;

public class VisionCoachTests
{
    private sealed class Stub(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        public int Calls { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellation)
        {
            Calls++;
            return send(request, cancellation);
        }
    }

    private static readonly Box Export = new(.44, .25, .09, .06);
    private static readonly Scene Input = new([new("Export", Export)], [255, 216, 255, 217]);
    private const string Key = "unit-test-only";
    private const string Local = "http://127.0.0.1:9090/v1/chat/completions";
    private const string Good = """{"kind":"step","title":"Choose Export","detail":"Open the format panel.","target_id":1,"box":null}""";

    private static HttpResponseMessage Reply(string content) => new(HttpStatusCode.OK)
    {
        Content = JsonContent.Create(new { choices = new[] { new { message = new { content } } } })
    };

    [Fact]
    public async Task OpenAiWireFormatUsesOnePictureAndAnchorsOnOcr()
    {
        var stub = new Stub(async (req, ct) =>
        {
            Assert.Equal("Bearer " + Key, req.Headers.Authorization?.ToString());
            Assert.Equal(HttpMethod.Post, req.Method);
            var body = await req.Content!.ReadAsStringAsync(ct);
            Assert.DoesNotContain(Key, body);
            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;
            Assert.False(root.GetProperty("store").GetBoolean());
            Assert.Equal(VisionOptions.OpenAiDefaultModel, root.GetProperty("model").GetString());
            Assert.True(root.GetProperty("max_completion_tokens").GetInt32() > 100);
            Assert.False(root.TryGetProperty("max_tokens", out _));
            Assert.False(root.TryGetProperty("tools", out _));
            var messages = root.GetProperty("messages");
            Assert.Equal(2, messages.GetArrayLength());
            var parts = messages[1].GetProperty("content");
            Assert.Equal(2, parts.GetArrayLength());
            Assert.Equal("json_schema", root.GetProperty("response_format").GetProperty("type").GetString());
            Assert.Contains("Export", parts[1].GetProperty("text").GetString());
            Assert.EndsWith("Save PNG", parts[1].GetProperty("text").GetString());
            Assert.StartsWith("data:image/jpeg;base64,", parts[0].GetProperty("image_url").GetProperty("url").GetString());
            return Reply(Good);
        });
        using var client = new HttpClient(stub);
        var coach = new VisionCoach(client, new(VisionOptions.OpenAiEndpoint, VisionOptions.OpenAiDefaultModel, Key, true));
        var answer = await coach.AdviseAsync(new("Save PNG"), Input, default);
        Assert.Equal(Export, answer.Target);
        Assert.Equal(1, stub.Calls);
    }

    [Fact]
    public async Task OcrOnlyNeverSendsImageNorAcceptsModelCoordinates()
    {
        var stub = new Stub(async (req, ct) =>
        {
            var body = await req.Content!.ReadAsStringAsync(ct);
            Assert.DoesNotContain("image_url", body);
            Assert.Null(req.Headers.Authorization);
            return Reply("""{"kind":"step","title":"Export","detail":"Pick a format","box":[0.1,0.2,0.3,0.4]}""");
        });
        using var client = new HttpClient(stub);
        var coach = new VisionCoach(client, new(Local, "model", "", false));
        Assert.Null((await coach.AdviseAsync(new("PNG"), Input, default)).Target);
    }

    [Theory]
    [InlineData("http://example.org/v1")]
    [InlineData("http://localhost.test/v1")]
    [InlineData("file:///tmp")]
    [InlineData("https://user:secret@test.org/v1")]
    [InlineData("https://test.org/v1?api_key=test")]
    [InlineData("https://test.org/v1#fragment")]
    public void RestrictsTheEndpoint(string url) =>
        Assert.Throws<CoachException>(() => new VisionOptions(url, "model", "", false));

    [Theory]
    [InlineData("Enter password")]
    [InlineData("输入验 证 码")]
    [InlineData("API key")]
    [InlineData("私钥")]
    public async Task SensitiveScenesDoNotReachTheTransport(string text)
    {
        var stub = new Stub((_, _) => throw new InvalidOperationException());
        using var client = new HttpClient(stub);
        var coach = new VisionCoach(client, new(Local, "model", "", true));
        var answer = await coach.AdviseAsync(new("Help"), Input with { Labels = [new(text, Export)] }, default);
        Assert.Equal(GuideKind.Review, answer.Kind);
        Assert.Equal(0, stub.Calls);
    }

    [Theory]
    [InlineData("null", "[0.4,0.1,0.2,0.3]", true)]
    [InlineData("1", "[-1,0,0,0]", true)]
    [InlineData("99", "[0.1,0.1,0.2,0.1]", false)]
    [InlineData("null", "[0.99,0,0.2,0.1]", false)]
    [InlineData("null", "[0,0,1,1]", false)]
    [InlineData("null", "[0,0,0,0]", false)]
    public async Task GroundingValidation(string id, string box, bool pointed)
    {
        var reply = Good.Replace("\"target_id\":1", "\"target_id\":" + id).Replace("\"box\":null", "\"box\":" + box);
        using var client = new HttpClient(new Stub((_, _) => Task.FromResult(Reply(reply))));
        var answer = await new VisionCoach(client, new(Local, "model", "", true)).AdviseAsync(new("Help"), Input, default);
        Assert.Equal(pointed, answer.Target is not null);
    }

    [Theory]
    [InlineData("bad response")]
    [InlineData("{}")]
    [InlineData("{\"kind\":\"click\"}")]
    [InlineData("{\"kind\":\"step\",\"title\":\"\",\"detail\":\"text\"}")]
    public async Task RejectsMalformedResponses(string bad)
    {
        using var client = new HttpClient(new Stub((_, _) => Task.FromResult(Reply(bad))));
        await Assert.ThrowsAsync<CoachException>(() =>
            new VisionCoach(client, new(Local, "model", "", true)).AdviseAsync(new("PNG"), Input, default));
    }

    [Fact]
    public async Task LatestQuestionWinsAndAnExplanationCannotPoint()
    {
        var stub = new Stub(async (req, ct) =>
        {
            using var body = JsonDocument.Parse(await req.Content!.ReadAsStringAsync(ct));
            string? context = body.RootElement.GetProperty("messages")[1].GetProperty("content").GetString();
            Assert.EndsWith("What is a shortcut?", context);
            return Reply("""{"title":"Quick keys","detail":"Press a key combination","target_id":1}""");
        });
        using var http = new HttpClient(stub);
        var result = await new VisionCoach(http, new(Local, "test", "", false))
            .AdviseAsync(new("Export PNG", "What is a shortcut?"), Input, default);
        Assert.Equal(GuideKind.Explain, result.Kind);
        Assert.Null(result.Target);
    }

    [Fact]
    public async Task NamedGroundingRequiresAUniqueVisibleLabel()
    {
        var reply = """{"kind":"step","title":"Select export","target":"Export","detail":"Select a format","box":[0.1,0.1,0.2,0.1]}""";
        using var client = new HttpClient(new Stub((_, _) => Task.FromResult(Reply(reply))));
        var model = new VisionCoach(client, new(Local, "model", "", true));
        Assert.Equal(Export, (await model.AdviseAsync(new("PNG"), Input, default)).Target);
        var ambiguous = Input with { Labels = [new("Export", Export), new("Export", new(.2, .2, .1, .1))] };
        Assert.Null((await model.AdviseAsync(new("PNG"), ambiguous, default)).Target);
        Assert.Null((await model.AdviseAsync(new("PNG"), Input with { Labels = [] }, default)).Target);
    }

    [Fact]
    public async Task DoesNotEchoErrorPayloadOrSecrets()
    {
        using var client = new HttpClient(new Stub((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized)
        {
            Content = new StringContent(Key)
        })));
        var ex = await Assert.ThrowsAsync<CoachException>(() =>
            new VisionCoach(client, new(Local, "model", Key, true)).AdviseAsync(new("PNG"), Input, default));
        Assert.DoesNotContain(Key, ex.Message);
    }
}
