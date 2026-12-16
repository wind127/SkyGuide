using System.Net;
using System.Text.Json;
using SkyGuide.Core;

namespace SkyGuide.Tests;

public class PointTests
{
    private const string Url = "http://127.0.0.1:18947/v1/chat/completions";
    private static readonly Scene Frame = new([new("DO_NOT_FORWARD", new(.2, .5, .2, .1))], [1, 2, 3]);
    private static VisionOptions Grounder(string url = Url, bool image = true) => new(url, "local", "", image, false, true);

    private sealed class Response(string content, bool action = false) : HttpMessageHandler
    {
        public int Calls;
        public string Input = "";
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Calls++;
            Input = await request.Content!.ReadAsStringAsync(ct);
            var result = new
            {
                choices = new[] { new { message = new { content, tool_calls = action ? new[] { new { name = "invalid" } } : null } } }
            };
            return new(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(result)) };
        }
    }

    [Theory]
    [InlineData("https://api.openai.com/v1/chat/completions")]
    [InlineData("http://127.0.0.1.example.org/v1/")]
    [InlineData("http://127.0.0.1:0/")]
    [InlineData("https://example.org/")]
    public void RequiresExplicitLocalVision(string url)
    {
        Assert.Throws<CoachException>(() => Grounder(url));
        Assert.Throws<CoachException>(() => Grounder(Url, false));
    }

    [Theory]
    [InlineData("{\"point_2d\":[853,42]}")]
    [InlineData("```json\n[{\"label\":\"untrusted\",\"point_2d\":[853,42]}]\n```")]
    public async Task AcceptsOnlyAnUnambiguousPosition(string answer)
    {
        var handler = new Response(answer);
        using var http = new HttpClient(handler);
        var model = new PointCoach(http, Grounder());
        var lesson = new Lesson("ORIGINAL", "Settings", [new("PREVIOUS", "DATA")]);
        var guide = await model.AdviseAsync(lesson, Frame, default);
        Assert.Equal(GuideKind.Step, guide.Kind);
        Assert.Equal(.853, guide.Target!.Value.CenterX, 5);
        Assert.Equal(.042, guide.Target.Value.CenterY, 5);
        Assert.DoesNotContain("untrusted", guide.Spoken);
        Assert.Contains("Settings", handler.Input);
        Assert.Contains("data:image/jpeg;base64,AQID", handler.Input);
        foreach (string s in new[] { "ORIGINAL", "PREVIOUS", "DO_NOT_FORWARD", "tools", "tool_choice" })
            Assert.DoesNotContain(s, handler.Input);
    }

    [Theory]
    [InlineData("{\"point_2d\":[1.5,34]}")]
    [InlineData("{\"point_2d\":[12,1001]}")]
    [InlineData("{\"point_2d\":[2,-1]}")]
    [InlineData("{\"point_2d\":[200,300,1,1]}")]
    [InlineData("click(23,25)")]
    [InlineData("{\"point_2d\":[0,1],\"action\":\"click\"}")]
    [InlineData("{\"point_2d\":[0,1],\"point_2d\":[40,72]}")]
    [InlineData("[{\"point_2d\":[0,1]},{\"point_2d\":[40,72]}]")]
    public async Task RejectsMalformedOrActionResponses(string raw)
    {
        using var http = new HttpClient(new Response(raw));
        await Assert.ThrowsAsync<CoachException>(() => new PointCoach(http, Grounder()).AdviseAsync(new("设置"), Frame, default));
    }

    [Fact]
    public async Task RejectsToolCallsEvenBesidePositions()
    {
        using var http = new HttpClient(new Response("{\"point_2d\":[91,271]}", true));
        await Assert.ThrowsAsync<CoachException>(() => new PointCoach(http, Grounder()).AdviseAsync(new("设置"), Frame, default));
    }

    [Fact]
    public async Task EnforcesReviewsBeforeTheCallAndBeforeDrawing()
    {
        var handler = new Response("{\"point_2d\":[300,550]}");
        using var http = new HttpClient(handler);
        var coach = new PointCoach(http, Grounder());
        foreach (var request in new[] { "验证码", "转账", "delete a file" })
            Assert.Equal(GuideKind.Review, (await coach.AdviseAsync(new(request), Frame, default)).Kind);
        var privateScreen = Frame with { Labels = [new("password", new(.1, .2, .3, .4))] };
        Assert.Equal(GuideKind.Review, (await coach.AdviseAsync(new("Find it"), privateScreen, default)).Kind);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            coach.AdviseAsync(new("Home"), Frame, new CancellationToken(true)));
        Assert.Equal(0, handler.Calls);
        var risky = Frame with { Labels = [new("删除", new(.2, .5, .2, .1))] };
        var guide = await coach.AdviseAsync(new("Home"), risky, default);
        Assert.Null(guide.Target);
        Assert.Equal(GuideKind.Review, guide.Kind);
        Assert.Equal(1, handler.Calls);
    }

    [Fact]
    public async Task SupportsAbstentionAndLocalFirst()
    {
        using var http = new HttpClient(new Response("{\"point_2d\":null}"));
        var answer = await new PointCoach(http, Grounder()).AdviseAsync(new("Home"), Frame, default);
        Assert.Equal(GuideKind.Wait, answer.Kind);
        Assert.Null(answer.Target);
        var router = new CoachRouter();
        var exact = new Scene([new("Undo", new(.4, .2, .1, .2))]);
        Assert.NotNull(await router.BeforePointAsync(new("撤销"), exact, true, default));
        Assert.Null(await router.BeforePointAsync(new("撤销"), exact, false, default));
        Assert.Null(await router.BeforePointAsync(new("Find download"), exact, true, default));
        Assert.NotNull(await router.BeforePointAsync(new("文件 → 下载"), exact, false, default));
        Assert.NotNull(await router.BeforePointAsync(new("「下载」"), exact, false, default));
    }
}
