namespace SkyGuide.Core;

/// <summary>Short, bilingual explanations that still work without a model or a readable screen.</summary>
internal static class OfflineTutor
{
    public static Guide? Explain(Lesson lesson)
    {
        var q = GuidancePolicy.Fold(lesson.Current);
        bool en = lesson.English;
        bool Has(params string[] words) => words.Any(q.Contains);
        Guide Tip(string zh, string detail, string english, string how) =>
            new(GuideKind.Explain, en ? english : zh, en ? how : detail);

        if (q is "为什么" or "为什么呢" or "为什么这样做" or "解释一下" or "why" or "whythisstep" or "explain")
        {
            if (lesson.Previous is not { } previous) return null;
            var title = GuidancePolicy.Fold(previous.Title);
            if (title.Contains("png") || title.Contains("jpg") || title.Contains("jpeg"))
                return Formats();
            if (title.Contains("导出") || title.Contains("export"))
                return Tip("导出可以保留原稿", "导出会生成一份便于查看或分享的文件。如果之后还要修改图层，请另外保存可编辑的工程文件。",
                    "Keep an editable original", "Export creates a copy for viewing or sharing. Save the project too if you will need its layers later.");
            if (title.Contains("外观") || title.Contains("appearance"))
                return Tip("这里控制界面配色", "外观通常只改变软件界面。切换后，检查工具栏和画布周围的颜色，确认文档本身保持原样。",
                    "Appearance controls the interface", "Check the toolbar and canvas surround after switching. Your document should keep its colors.");
            return new(GuideKind.Explain, en ? "Why this step" : "这一步的作用", previous.Detail);
        }

        if (!CoachRouter.IsExplanation(lesson.Current) && !Has("是什么", "差别", "怎么选", "如何选择", "howdoichoose", "whats", "meaningof"))
            return null;
        if (Has("报错", "错误", "故障", "失败", "不能", "无法", "不成功", "不了", "附近", "旁边",
                "error", "cannot", "cant", "failed", "fails", "failure", "nextto")) return null;

        if (Has("快捷键", "shortcut", "按键", "热键", "hotkey"))
        {
            if (Has("撤销", "上一步", "undo")) return Shortcut("撤销", "Undo", "Ctrl + Z");
            if (Has("另存", "saveas")) return Shortcut("另存为", "Save As", "Ctrl + Shift + S");
            if (Has("保存", "存盘", "save", "saving")) return Shortcut("保存", "Save", "Ctrl + S");
            if (Has("搜索", "查找", "search", "find")) return Shortcut("查找", "Find", "Ctrl + F");
            if (Has("复制", "copy")) return Shortcut("复制", "Copy", "Ctrl + C");
            if (Has("粘贴", "paste")) return Shortcut("粘贴", "Paste", "Ctrl + V");
            if (Has("打印", "print")) return Shortcut("打印", "Print", "Ctrl + P");
        }
        if (Has("png", "jpeg", "jpg", "透明背景")) return Formats();
        if (Has("pdf"))
            return Tip("PDF 用于保留页面版式", "PDF 是 Portable Document Format 的缩写。分享前打开导出文件，核对字体、分页与图片清晰度。",
                "PDF stands for Portable Document Format", "PDF preserves page layout across devices. Reopen the export to check fonts, page breaks and image quality.");
        if (Has("裁剪", "裁切", "缩放", "调整大小", "crop", "resize"))
            return Tip("裁剪改变取景，缩放改变大小", "要去掉画面边缘就用裁剪。要保留完整画面并减小像素尺寸，请调整图片大小并锁定宽高比。",
                "Crop changes the framing. Resize changes the dimensions.",
                "Crop to cut out the edges. To keep the whole picture and use fewer pixels, resize it with the aspect ratio locked.");
        if (Has("深色", "暗色", "夜间模式", "darkmode", "darktheme"))
            return Tip("深色模式改变界面配色", "它会把常用的浅色背景换成深色。在光线较暗时可以试试，留意文字对比度是否适合你。",
                "Dark mode changes the interface palette", "It replaces light interface surfaces with dark ones. Check text contrast in your usual lighting.");
        if (Has("另存为", "saveas") || q is "解释一下导出" or "解释导出" or "什么是导出" or "导出是什么" or
            "导出是什么意思" or "whatisexport" or "whatdoesexportmean" or "explainexport")
            return Tip("另存为和导出适合不同用途", "还要继续编辑，可以另存一份原格式工程。需要发给别人查看，可以导出为图片或 PDF。先确认目标文件名。",
                "Save As and Export have different uses", "Use Save As to keep another editable project. Export a viewing copy as an image or PDF. Check the destination name.");
        return null;

        Guide Formats() => Tip("需要透明背景时优先选 PNG",
            "PNG 使用无损压缩，能保留透明区域。JPG 通常采用有损压缩，适合照片，多次压缩可能让文字和边缘变模糊。放大到 100% 对比细节。",
            "Use PNG for transparency",
            "PNG uses lossless compression and supports transparency. JPG usually uses lossy compression and suits photographs. Compare text and edges at 100% zoom.");

        Guide Shortcut(string command, string english, string keys) =>
            Tip($"{command}常用 {keys}", $"先看当前软件菜单中的「{command}」旁是否标着相同组合键。自定义快捷键和个别软件可能不同。",
                $"{english} often uses {keys}", $"Check the shortcut beside {english} in this app's menu. Apps and custom key bindings can differ.");
    }
}
