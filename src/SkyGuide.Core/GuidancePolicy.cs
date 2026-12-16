using System.Text;
using System.Text.RegularExpressions;

namespace SkyGuide.Core;

public static partial class GuidancePolicy
{
    [GeneratedRegex(@"密码|验证码|恢复密钥|私钥|助记词|信用卡号|安全码|password|passcode|one.?time.?code|recovery.?key|seed.?phrase|private.?key|api.?key|\bcvv\b|sk-[a-z0-9_-]{16,}",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Sensitive();

    [GeneratedRegex(@"(?:永久)?删除|付款|支付|清空|提交订单|购买|覆盖|发送|转账|卸载|格式化磁盘|立即发布|\b(?:delete|pay|purchase|erase|send|publish|transfer|overwrite|uninstall|buy|place order|empty (?:the )?(?:recycle bin|trash))\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Risk();

    public static bool IsSensitive(Lesson lesson, Scene scene) =>
        Sensitive().IsMatch(lesson.Goal + " " + lesson.Question) ||
        scene.Labels.Any(l => Sensitive().IsMatch(l.Text) || Sensitive().IsMatch(Fold(l.Text))) ||
        (lesson.History ?? []).Any(t => Sensitive().IsMatch(t.Question + " " + t.Answer));

    public static Guide Private(bool en) => en
        ? new(GuideKind.Review, "Check for private information", "Hide sensitive fields before continuing. This frame stays on this device.")
        : new(GuideKind.Review, "请先隐藏敏感信息", "这里可能有密码或验证码。这一帧留在本机，移开敏感内容后再继续。");

    public static Guide Check(Guide suggestion, Lesson lesson, Scene scene)
    {
        if (suggestion.Target is { } bad && (!bad.IsUnit || bad.Area > .65))
            suggestion = suggestion with { Target = null };

        if (suggestion.Kind == GuideKind.Review) return suggestion with { Target = null };
        bool consequential = Risk().IsMatch(lesson.Current) && !CoachRouter.IsExplanation(lesson.Current);
        if (!consequential && suggestion.Kind is GuideKind.Wait or GuideKind.Done or GuideKind.Explain)
            return suggestion with { Target = null };

        bool risky = consequential || Risk().IsMatch(suggestion.Title + " " + suggestion.Detail)
            || (suggestion.Target is { } box && scene.Labels.Any(l =>
                l.Bounds.Intersect(box).Area > 0 && Risk().IsMatch(l.Text)));
        if (!risky) return suggestion;
        return lesson.English
            ? new(GuideKind.Review, "Check the consequences first", "Confirm the destination, contents and reversibility yourself. SkyGuide will not point to the confirmation button.")
            : new(GuideKind.Review, "请先核对操作后果", "这一步可能会更改数据或对外发送内容。请自行确认对象、内容和可撤销性。");
    }

    public static string Fold(string text) => new(text.Normalize(NormalizationForm.FormKC)
        .Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
}
