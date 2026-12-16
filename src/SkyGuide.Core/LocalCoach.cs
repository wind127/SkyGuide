using System.Text.RegularExpressions;
using static SkyGuide.Core.GuidancePolicy;

namespace SkyGuide.Core;

/// <summary>Small, inspectable tutor for visible controls and common workflows. No network dependency.</summary>
public sealed partial class LocalCoach : ICoach
{
    [GeneratedRegex("[「『“\"‘《【](.{1,48}?)[」』”\"’》】]")]
    private static partial Regex Quoted();

    public static bool HasExplicitTarget(string request) => Quoted().IsMatch(request);

    private static readonly string[][] Aliases =
    [
        ["文件", "File"], ["编辑", "Edit"], ["帮助", "Help"], ["插入", "Insert"],
        ["另存为", "Save as"], ["保存", "Save"], ["导出", "Export", "导出图片", "Export image"],
        ["视图", "View"], ["设置", "Settings", "Preferences", "首选项"],
        ["偏好设置", "Preferences"], ["查找", "Find"], ["搜索", "Search"],
        ["打印", "Print"], ["下载", "Download"], ["重试", "Retry", "Try again", "重新连接"],
        ["新建", "New"], ["共享", "Share"], ["打开文件", "Open file"],
        ["撤销", "Undo"], ["刷新", "Refresh", "Reload"], ["裁剪", "Crop"], ["图层", "Layers"],
        ["外观", "Appearance"], ["关于", "About"], ["高级", "Advanced"],
        ["最小化", "Minimize", "Minimise"], ["最大化", "Maximize", "Maximise"]
    ];

    public Task<Guide> AdviseAsync(Lesson lesson, Scene scene, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        if (IsSensitive(lesson, scene)) return Task.FromResult(Private(lesson.English));
        if (scene.AmbiguousIcon)
        {
            var clarify = lesson.English
                ? new Guide(GuideKind.Wait, "Several controls match", "Show one toolbar or describe which control you mean.")
                : new Guide(GuideKind.Wait, "找到了多个相似控件", "请只显示目标工具栏，或补充图标旁边的文字。");
            return Task.FromResult(Check(clarify, lesson, scene));
        }
        return Task.FromResult(Check(Plan(lesson, new Screen(scene)), lesson, scene));
    }

    private static Guide Plan(Lesson lesson, Screen screen)
    {
        bool en = lesson.English;
        string Say(string zh, string english) => en ? english : zh;
        var q = Fold(lesson.Current);
        bool Wants(params string[] words) => words.Any(q.Contains);
        Guide Point(Label label, string zh, string english, GuideKind kind = GuideKind.Step) =>
            new(kind, Say($"选择「{label.Text}」", $"Choose “{label.Text}”"), Say(zh, english), label.Bounds);
        Guide Done(string zh, string english) => new(GuideKind.Done, Say("已看到完成提示", "Completion detected"), Say(zh, english));

        if (Wants("再说一次", "重复", "repeat") && IconIntent.Read(lesson.Current) == null && lesson.Previous is { } last)
            return last with { Target = null };
        if (lesson.Question.Length > 0 && q is "下一步" or "继续" or "重复观察" or "nextstep" or "continue")
            return Plan(lesson with { Question = "" }, screen);
        if (OfflineTutor.Explain(lesson) is { } explanation) return explanation;
        if (screen.Icon is { } icon && icon.Intent == IconIntent.Read(lesson.Current))
        {
            var name = icon.Intent.Name(en);
            return new(GuideKind.Step, Say($"找到「{name}」", $"Look for “{name}”"),
                icon.Accessible
                    ? Say("窗口提供了这个控件的名称，请核对后操作。", "This control's accessible name matches your request.")
                    : icon.Text
                    ? Say("这里的文字与目标相符。请先核对控件名称。", "The text looks relevant. Check the control name first.")
                    : Say("图标轮廓相符。可以先悬停，核对工具提示。", "The shape matches. Hover over it to confirm the tooltip first."),
                icon.Bounds);
        }
        if (!screen.Any && screen.Icon == null)
            return new(GuideKind.Wait, Say("画面里还没有可读文字", "No readable text yet"),
                Say("放大窗口或检查 Windows 语言包。图标和复杂问题可使用视觉模型。", "Enlarge the window, check the Windows OCR pack or try a vision model."));

        // A user can describe a route through any software by its visible labels.
        // Match the deepest visible menu, including an earlier one when the user goes back.
        var path = lesson.Current.Split(["→", "->", " > ", "＞"], StringSplitOptions.TrimEntries);
        if (path.Length is > 1 and <= 12 && path.All(p => p.Length is > 0 and <= 50))
        {
            for (int i = path.Length - 1; i >= 0; i--)
            {
                if (screen.Find(path[i]) is not { } next) continue;
                string detail = i + 1 == path.Length
                    ? Say("这是路径里的最后一项。请亲自确认操作结果。", "This is the last item. Check the outcome yourself.")
                    : Say($"展开后，再找「{path[i + 1]}」。", $"After opening it, look for “{path[i + 1]}”.");
                return new(GuideKind.Step, $"{i + 1}/{path.Length}  {next.Text}", detail, next.Bounds);
            }
            return Missing(en);
        }

        var quoted = Quoted().Match(lesson.Current);
        if (quoted.Success && !CoachRouter.IsExplanation(lesson.Current))
        {
            if (screen.Find(quoted.Groups[1].Value) is { } explicitMatch)
                return Point(explicitMatch, "已找到你指定的文字。确认它是需要的控件后再操作。", "This matches the requested text. Check the control before using it.");
            return Missing(en);
        }

        if (screen.Has("空间不足", "diskfull", "notenoughspace"))
        {
            var choose = screen.Find("更改位置", "选择文件夹", "Change location", "Choose folder");
            return new(GuideKind.Diagnose, Say("可用空间不足", "Not enough space"),
                Say("先检查目标盘剩余空间，尝试另存到有足够空间的文件夹。", "Check the available space and save to another folder with room."), choose?.Bounds);
        }
        if (screen.Has("拒绝访问", "权限不足", "没有写入权限", "accessdenied", "permissiondenied"))
            return new(GuideKind.Diagnose, Say("目标位置可能不可写", "The destination may be read-only"),
                Say("先试试自己有写入权限的文件夹。仍然失败时，向文件所有者确认权限。", "Try a writable folder. If this persists, ask the owner about access."),
                screen.Find("更改位置", "另存为", "Save as", "Change location")?.Bounds);

        bool investigating = Wants("连接", "网络", "同步", "修复", "故障", "报错", "诊断", "错误", "重试",
            "retry", "connect", "network", "sync", "error", "offline", "troubleshoot");
        if (screen.Has("连接失败", "网络错误", "连接超时", "无法连接", "connectionfailed", "networkerror", "timedout")
            || investigating && screen.Has("离线", "offline"))
            return new(GuideKind.Diagnose, Say("连接没有建立", "Connection failed"),
                Say("先确认网络能打开其他页面，恢复连接后再重试。如果只有这里失败，请检查服务状态。", "Check another page first. Retry after reconnecting. If only this service fails, check its status."),
                screen.Find("重试", "重新连接", "Retry", "Reconnect", "Try again")?.Bounds);

        if (investigating && screen.Has("连接成功", "同步完成", "已恢复连接", "backonline", "synccomplete", "connectedagain"))
            return Done("连接已恢复，可以继续刚才的任务。", "The connection is back. Resume your work.");

        if (Wants("有什么", "看到了什么", "界面介绍", "whatsonscreen", "whatisvisible"))
            return new(GuideKind.Explain, Say("画面中的文字", "Visible text"),
                string.Join(" · ", screen.Brief.Take(6)));

        if (CoachRouter.IsExplanation(lesson.Current))
            return new(GuideKind.Wait, Say("本地知识里还没有这个解答", "I need more context"),
                Say("可以用引号指定要找的控件，或在设置中接入模型来提问。", "Quote a visible control to locate it or connect a model in Settings for open questions."));

        if (Wants("导出", "export", "png", "jpg", "pdf", "jpeg"))
        {
            var format = Wants("pdf") ? "PDF" : Wants("jpg", "jpeg") ? "JPG" : Wants("png") ? "PNG" : "";
            if (screen.Has("导出成功", "已导出", "导出完成", "exportsuccessful", "exportcomplete", "exportedto"))
            {
                var formats = new[] { "PNG", "JPG", "PDF" }.Where(x => screen.Has(Fold(x))).ToArray();
                if (format.Length > 0 && formats.Length == 1 && formats[0] != format)
                    return new(GuideKind.Diagnose, Say("文件格式可能不对", "Check the exported format"),
                        Say($"画面显示 {formats[0]}，目标是 {format}。请重新打开导出选项。",
                            $"I see {formats[0]} but the goal is {format}. Reopen the export panel."),
                        screen.Find("导出", "Export")?.Bounds);
                return Done("请核对文件名、格式和保存位置。", "Check the file name, format and location.");
            }
            if (format.Length > 0)
            {
                if (screen.Find("导出为" + format, "导出" + format, "Export " + format, "Export as " + format, "Save as " + format) is { } ready)
                    return Point(ready, "格式已匹配。确认文件名与保存位置后完成导出。", "The format matches. Check the file name and destination before exporting.");
                if (screen.Find(format, format == "JPG" ? "JPEG" : format) is { } type)
                {
                    var mismatch = new[] { "PNG", "JPG", "JPEG", "PDF" }.Where(t => t != format &&
                        !(t == "JPEG" && format == "JPG") && screen.Find("导出为" + t, "Export as " + t) != null).ToArray();
                    if (mismatch.Length == 1)
                        return new(GuideKind.Diagnose, Say($"请把 {mismatch[0]} 改为 {format}", $"Switch from {mismatch[0]} to {format}"),
                            Say("确认按钮上的格式与目标不同。先改选格式，再核对一次文件名。", "The confirmation shows a different format. Change it and check the file name again."), type.Bounds);
                    return Point(type, "先选目标格式，软件会据此显示对应的导出选项。", "Select the format to reveal its export options.");
                }
                if (screen.Find("文件类型", "格式", "Format", "Save as type") is { } selector)
                    return Point(selector, "展开格式列表，再选 " + format + "。", "Open the format list and choose " + format + ".");
            }
            if (screen.Find("导出", "导出图片", "Export", "Export image", "导出为", "Export as", "另存为", "Save as") is { } export)
                return Point(export, "在这里打开格式和保存位置选项，保留原文件。", "Open the format and destination options while keeping the original.");
            if (screen.Find("文件", "File") is { } file)
                return Point(file, "导出或另存为通常在文件菜单中。展开后我会再看。", "Export or Save as is usually in the File menu. Open it to check.");
        }

        if (Wants("深色", "夜间", "暗色", "darkmode", "darktheme", "主题"))
        {
            if (screen.Has("已启用深色", "当前深色", "darkmodeon", "darkthemeenabled"))
                return Done("已切换到深色外观。", "The dark theme is on.");
            if (screen.Find("深色", "深色模式", "深色主题", "Dark", "Dark mode", "Dark theme") is { } dark)
                return Point(dark, "选择深色外观，观察界面是否变化。", "Select the dark theme and check the appearance.");
            if (screen.Find("外观", "主题", "个性化", "Appearance", "Theme", "Personalization") is { } theme)
                return Point(theme, "颜色模式通常放在外观或主题页面。", "Color modes are usually grouped here.");
            if (screen.Find("设置", "首选项", "Settings", "Preferences") is { } settings)
                return Point(settings, "先打开设置，再找外观或主题。", "Open settings, then look for Appearance or Theme.");
            if (screen.Icon is { Intent.Kind: IconKind.Settings } gear)
                return Point(new(gear.Intent.Name(en), gear.Bounds), "先打开齿轮图标，再找外观或主题。",
                    "Open the settings gear, then look for Appearance or Theme.");
        }

        if (en && screen.EnglishMatch(lesson.Current) is { } named)
            return Point(named, "文字与当前请求相符，请核对控件。", "This label matches your request. Check it before proceeding.");

        var alias = Aliases.SelectMany(group => group.Select(term => (term: Fold(term), group)))
            .Where(a => q.Contains(a.term) && (a.term != "view" || q is "view" or "viewmenu" or "openview" or "openviewmenu"))
            .OrderByDescending(a => a.term.Length).FirstOrDefault();
        if (alias.group is not null && screen.Find(alias.group) is { } control)
            return Point(control, "界面里有这个选项。打开后可以继续问我下一步。", "This control matches your question. Ask about the next step once it opens.");

        if (screen.InQuestion(q) is { } target && !(en && Fold(target.Text) == "view" && q.StartsWith("view") && q.Length > 4))
            return Point(target, "已匹配到界面文字，请核对后操作。", "This text matches your question. Check it before proceeding.");
        return Missing(en);
    }

    private static Guide Missing(bool english) => english
        ? new(GuideKind.Wait, "No unique match", "Show the relevant menu, put a visible label in quotes, or use a vision model.")
        : new(GuideKind.Wait, "还没找到唯一的目标", "请展开相关菜单，或用引号告诉我界面上的文字。复杂问题可切换到视觉模型。");

    private sealed class Screen(Scene scene)
    {
        private readonly (Label Item, string Key)[] _items = scene.Labels
            .Where(l => l.Bounds.IsUnit && l.Text.Length is > 0 and <= 240)
            .Select(l => (l, Fold(l.Text))).Where(p => p.Item2.Length > 0).ToArray();
        public bool Any => _items.Length != 0;
        public IconMatch? Icon { get; } = scene.Icon;
        public IEnumerable<string> Brief => _items.Where(p => p.Key.Length < 24).Select(p => p.Item.Text).Distinct();
        public bool Has(params string[] parts) => _items.Any(p => parts.Any(p.Key.Contains));
        public Label? EnglishMatch(string request) => EnglishLabels.Match(request, _items.Select(p => p.Item));

        public Label? Find(params string[] choices)
        {
            foreach (string key in choices.Select(Fold).Distinct())
            {
                if (key.Length == 0) continue;
                var matches = _items.Where(p => p.Key == key).Select(p => p.Item).Take(2).ToArray();
                if (matches.Length > 0) return matches.Length == 1 ? matches[0] : null;
            }
            return null;
        }

        public Label? InQuestion(string question)
        {
            var best = _items.Where(p => p.Key.Length >= 2 && question.Contains(p.Key))
                .OrderByDescending(p => p.Key.Length).Take(2).ToArray();
            return best.Length == 0 || best.Length == 2 && best[0].Key.Length == best[1].Key.Length
                ? null : best[0].Item;
        }
    }
}
