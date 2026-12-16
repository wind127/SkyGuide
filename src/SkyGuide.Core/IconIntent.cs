using System.Text.RegularExpressions;

namespace SkyGuide.Core;

public enum IconKind
{
    Add, Tab, Account, Settings, Download, Upload, Refresh, Back, Forward, Home, Menu, More, Search,
    Favorite, Like, Share, History, FullScreen, Play, Pause, Previous, Next, Shuffle, Repeat, Mute, Volume,
    Undo, Redo, Print, Save, Copy, Cut, Paste, Crop, RotateLeft, RotateRight, ZoomIn, ZoomOut, Filter,
    Help, Start, Folder, Mail, Calendar, Camera, Pin, Microphone, Minimize, Maximize, Close,
    Layers, Brush, Pencil, Eraser, Move, Ruler, Lasso, Type, Pen, Palette, Lock, Grid, Image, Attach,
    AlignLeft, NewFile, Highlight, Bell, Keyboard, Desktop, Wifi, Bluetooth, Clock, Weather, Battery,
    Calculator, Language, Bold, Italic, Underline, Strike, Link, BulletList, NumberList, CheckList, Code,
    Quote, Table, Video, Superscript, Subscript, AlignCenter, AlignRight, Heading, Indent, Outdent
}

/// <summary>One short control request, in either language. Do not infer an icon from a phrase in a longer goal.</summary>
public sealed partial record IconIntent(IconKind Kind, string Chinese, string English, params string[] Synonyms)
{
    public string Name(bool english) => english ? English : Chinese;
    public static IconIntent For(IconKind kind) => Catalog.Single(entry => entry.Kind == kind);
    private static readonly IconIntent[] Catalog =
    [
        new(IconKind.Add, "添加", "Add", "plus", "new", "加号", "新增", "新建", "添加快捷方式", "add shortcut", "add new shortcut", "add a new shortcut"),
        new(IconKind.Tab, "新建标签页", "New tab", "新建标签", "新标签页", "新选项卡", "新建选项卡", "新开标签页"),
        new(IconKind.Account, "个人账户", "Account", "profile", "avatar", "user profile", "my account",
            "personal account", "user", "个人资料", "个人中心", "账户", "账号", "头像", "个人账号", "个人信息"),
        new(IconKind.Settings, "设置", "Settings", "setting", "gear", "cog", "preferences", "options", "首选项", "齿轮", "配置", "选项", "系统设置"),
        new(IconKind.Download, "下载", "Download", "downloads", "下载列表", "下载内容", "下载管理", "下载记录"),
        new(IconKind.Upload, "上传", "Upload"),
        new(IconKind.Refresh, "刷新", "Refresh", "reload", "重新加载", "重载"),
        new(IconKind.Back, "返回", "Back", "后退", "上一页", "返回上一页", "back to previous", "previous page", "go back"),
        new(IconKind.Forward, "前进", "Forward", "下一页", "next page", "go forward"),
        new(IconKind.Home, "主页", "Home", "首页", "起始页", "homepage"),
        new(IconKind.Menu, "菜单", "Menu", "主菜单", "导航菜单", "汉堡", "三横线", "hamburger", "hamburger menu", "main menu", "navigation menu"),
        new(IconKind.More, "更多", "More", "更多选项", "更多操作", "省略号", "三个点", "ellipsis", "more options", "more actions"),
        new(IconKind.Search, "搜索", "Search", "find", "magnifier", "magnifying glass", "查找", "放大镜"),
        new(IconKind.Favorite, "收藏", "Favorite", "bookmark", "star", "add to favorites", "favorites", "加星", "收藏夹", "书签", "星标"),
        new(IconKind.Like, "喜欢", "Like", "heart", "爱心", "红心", "点赞"),
        new(IconKind.Share, "分享", "Share", "共享"),
        new(IconKind.History, "历史记录", "History", "浏览记录", "历史", "browsing history"),
        new(IconKind.FullScreen, "全屏", "Full screen", "enter full screen", "go full screen", "全屏显示", "全屏播放", "进入全屏"),
        new(IconKind.Play, "播放", "Play", "start playback", "playback", "播放音乐", "开始播放", "播放视频", "play video", "play music"),
        new(IconKind.Pause, "暂停", "Pause", "pause playback", "暂停播放", "暂停音乐"),
        new(IconKind.Previous, "上一首", "Previous track", "previous song", "previous", "上一曲", "上一首歌", "上一段"),
        new(IconKind.Next, "下一首", "Next track", "next song", "下一曲", "下一首歌", "下一段"),
        new(IconKind.Shuffle, "随机播放", "Shuffle", "shuffle play", "随机"),
        new(IconKind.Repeat, "循环播放", "Repeat track", "repeat all", "loop", "单曲循环", "列表循环"),
        new(IconKind.Mute, "静音", "Mute", "mute audio", "turn off sound", "关闭声音"),
        new(IconKind.Volume, "音量", "Volume", "speaker", "扬声器", "喇叭"),
        new(IconKind.Undo, "撤销", "Undo", "撤回", "撤销上一步", "undo last action"),
        new(IconKind.Redo, "重做", "Redo", "恢复上一步"),
        new(IconKind.Print, "打印", "Print", "printer", "打印机"),
        new(IconKind.Save, "保存", "Save", "存盘", "save file", "保存文件", "保存文档"),
        new(IconKind.Copy, "复制", "Copy"), new(IconKind.Cut, "剪切", "Cut"), new(IconKind.Paste, "粘贴", "Paste"),
        new(IconKind.Crop, "裁剪", "Crop", "裁切"),
        new(IconKind.RotateLeft, "向左旋转", "Rotate left", "逆时针旋转", "左转", "左旋转", "rotate counterclockwise"),
        new(IconKind.RotateRight, "向右旋转", "Rotate right", "顺时针旋转", "右转", "右旋转", "rotate clockwise"),
        new(IconKind.ZoomIn, "放大", "Zoom in"), new(IconKind.ZoomOut, "缩小", "Zoom out"),
        new(IconKind.Filter, "筛选", "Filter", "过滤", "筛选器"),
        new(IconKind.Help, "帮助", "Help", "question mark", "问号"),
        new(IconKind.Start, "开始菜单", "Start menu", "Windows menu", "menu of Windows", "Windows start", "start", "开始", "Windows开始菜单"),
        new(IconKind.Folder, "文件夹", "Folder", "打开文件夹", "open folder"),
        new(IconKind.Mail, "邮件", "Mail", "email", "电子邮件"), new(IconKind.Calendar, "日历", "Calendar"),
        new(IconKind.Camera, "相机", "Camera", "摄像头"), new(IconKind.Pin, "固定", "Pin", "图钉"),
        new(IconKind.Microphone, "麦克风", "Microphone", "mic", "话筒"),
        new(IconKind.Layers, "图层", "Layers", "layers panel", "layer stack", "图层面板", "图层列表"),
        new(IconKind.Brush, "画笔", "Paintbrush", "brush", "brush tool", "画刷", "画笔工具"),
        new(IconKind.Pencil, "铅笔", "Pencil", "pencil tool", "铅笔工具"),
        new(IconKind.Eraser, "橡皮擦", "Eraser", "eraser tool", "橡皮", "橡皮擦工具"),
        new(IconKind.Move, "移动工具", "Move tool", "move", "移动"),
        new(IconKind.Ruler, "标尺", "Ruler", "rulers", "尺子", "测量工具"),
        new(IconKind.Lasso, "套索", "Lasso", "lasso selection", "lasso tool", "套索工具", "自由选择工具"),
        new(IconKind.Type, "文字工具", "Text tool", "type tool", "文本工具", "添加文字"),
        new(IconKind.Pen, "钢笔", "Pen tool", "pen", "钢笔工具", "贝塞尔曲线"),
        new(IconKind.Palette, "调色板", "Color palette", "palette", "colour palette", "色板"),
        new(IconKind.Lock, "锁定", "Lock", "padlock", "锁", "小锁"),
        new(IconKind.Grid, "网格", "Grid", "grid view", "网格视图"),
        new(IconKind.Image, "图片", "Image", "picture", "insert image", "insert photo", "photo", "照片", "插入图片"),
        new(IconKind.Attach, "附件", "Attachment", "attach", "paperclip", "attach file", "attach a file", "回形针", "添加附件"),
        new(IconKind.AlignLeft, "左对齐", "Align left", "left align", "align text left", "文字左对齐"),
        new(IconKind.NewFile, "新建文件", "New file", "new document", "新文档", "新建文档"),
        new(IconKind.Highlight, "荧光笔", "Highlighter", "highlight tool", "高亮笔", "高亮工具"),
        new(IconKind.Bell, "通知", "Notifications", "bell", "notification center", "通知中心", "铃铛"),
        new(IconKind.Keyboard, "键盘", "Keyboard", "on screen keyboard", "屏幕键盘", "触摸键盘"),
        new(IconKind.Desktop, "显示器", "Monitor", "display", "屏幕显示"),
        new(IconKind.Wifi, "无线网络", "Wi-Fi", "wireless network", "wifi settings", "无线网", "无线网络设置"),
        new(IconKind.Bluetooth, "蓝牙", "Bluetooth", "bluetooth settings", "蓝牙设置"),
        new(IconKind.Clock, "时钟", "Clock", "current time", "time", "时间", "当前时间"),
        new(IconKind.Weather, "天气", "Weather", "weather forecast", "weather widget", "天气预报", "天气小组件"),
        new(IconKind.Battery, "电池", "Battery", "battery level", "电量", "电池电量"),
        new(IconKind.Calculator, "计算器", "Calculator"),
        new(IconKind.Language, "语言", "Language", "language settings", "languages", "语言设置"),
        new(IconKind.Bold, "加粗", "Bold", "bold text", "粗体", "加粗文字"),
        new(IconKind.Italic, "斜体", "Italic", "italics", "倾斜"),
        new(IconKind.Underline, "下划线", "Underline", "添加下划线"),
        new(IconKind.Strike, "删除线", "Strikethrough", "strike", "中划线"),
        new(IconKind.Link, "链接", "Link", "hyperlink", "insert link", "add a link", "添加链接", "插入链接", "超链接", "插入超链接"),
        new(IconKind.BulletList, "项目符号", "Bulleted list", "unordered list", "bullet list", "bullets", "无序列表", "项目符号列表"),
        new(IconKind.NumberList, "编号列表", "Numbered list", "ordered list", "numbering", "编号", "有序列表"),
        new(IconKind.CheckList, "任务列表", "Checklist", "task list", "to do list", "清单", "待办列表"),
        new(IconKind.Code, "行内代码", "Inline code", "code", "代码"),
        new(IconKind.Quote, "引用", "Blockquote", "quote", "引用块", "块引用"),
        new(IconKind.Table, "表格", "Table", "insert table", "add a table", "插入表格"),
        new(IconKind.Video, "视频", "Video", "insert video", "插入视频"),
        new(IconKind.Superscript, "上标", "Superscript"), new(IconKind.Subscript, "下标", "Subscript"),
        new(IconKind.AlignCenter, "居中", "Align center", "center align", "centre align", "居中对齐"),
        new(IconKind.AlignRight, "右对齐", "Align right", "right align", "文字右对齐"),
        new(IconKind.Heading, "标题", "Heading", "headings", "标题样式"),
        new(IconKind.Indent, "增加缩进", "Increase indent", "indent", "向右缩进"),
        new(IconKind.Outdent, "减少缩进", "Decrease indent", "outdent", "向左缩进"),
        new(IconKind.Minimize, "最小化", "Minimize", "最小化窗口", "minimise"),
        new(IconKind.Maximize, "最大化", "Maximize", "最大化窗口", "maximise"),
        new(IconKind.Close, "关闭窗口", "Close window", "关闭这个窗口", "close this window", "close the window")
    ];

    private static readonly Dictionary<string, IconIntent> Names = Catalog
        .SelectMany(icon => icon.Synonyms.Append(icon.English).Append(icon.Chinese)
            .Select(text => (Key: GuidancePolicy.Fold(text), Icon: icon)))
        .DistinctBy(p => p.Key).ToDictionary(p => p.Key, p => p.Icon);

    [GeneratedRegex(@"^(?:(?:please|can you|could you|show me|where is|where's|how do i|help me|i want to|find|locate|point to|click|tap|press|select|open|access|view|check|enter|create|choose|the|on|a|an|to|button to|icon to|my)\s+)+",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex EnglishPrefix();

    [GeneratedRegex(@"(?:\s+(?:icon|button|symbol|control|page|interface|panel|display|window|the|this|current|tab bar|on the toolbar|in the toolbar|to the toolbar))+$",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex EnglishSuffix();

    [GeneratedRegex(@"^(?:请问|请|帮我|我想|告诉我|我要|如何|怎么|在哪里|在哪|找到|找一下|找|定位|指出|给我看|进入|点击|点一下|点开|点|打开|选择|查看|按下|工具栏的|这个|当前|那个)+")]
    private static partial Regex ChinesePrefix();

    [GeneratedRegex(@"(?:在哪儿|在哪里|在哪|的位置|图标|按钮|按键|页面|界面|当前页|网页|一下|这个窗口|当前窗口|的|呢|吗)+$")]
    private static partial Regex ChineseSuffix();

    public static bool ThemeRequest(string request)
    {
        var q = GuidancePolicy.Fold(request);
        return q.Contains("深色") || q.Contains("暗色") || q.Contains("夜间模式") ||
            q.Contains("darkmode") || q.Contains("darktheme");
    }

    // UI labels are data, not requests. Match exact names and a few recognizable status
    // readouts. Never strip arbitrary leading verbs from a sentence printed on screen.
    [GeneratedRegex(@"^(?:[01]?\d|2[0-3])[:：][0-5]\d(?::[0-5]\d)?\s*(?:[ap]m)?$",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex ClockLabel();

    [GeneratedRegex(@"[+−-]?\d{1,3}\s*(?:°\s*)?(?:℃|℉|°[CF]|[CF]\b)", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex Degrees();

    [GeneratedRegex(@"晴|雨|雪|云|阴|雾|天气|\b(?:weather|sunny|clear|cloudy|rain|rainy|snow|fog|overcast)\b",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex WeatherCondition();

    public bool MatchesLabel(string value)
    {
        string text = value.Trim();
        if (text.Length is 0 or > 80) return false;
        if (Names.GetValueOrDefault(GuidancePolicy.Fold(text))?.Kind == Kind) return true;
        return Kind switch
        {
            IconKind.Clock => ClockLabel().IsMatch(text),
            IconKind.Weather => Degrees().IsMatch(text) && WeatherCondition().IsMatch(text),
            IconKind.Battery => text.Contains('%') && (text.Contains("电池") || text.Contains("电量") ||
                text.Contains("battery", StringComparison.OrdinalIgnoreCase)),
            _ => false
        };
    }

    public static IconIntent? Read(string request)
    {
        if (request.Length is 0 or > 128 || request.Contains('→') || request.Contains('>') || request.Contains('＞'))
            return null;
        string text = new(request.Trim().Select(c => char.IsPunctuation(c) && c != '\'' ? ' ' : c).ToArray());
        text = string.Join(' ', text.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        IconIntent? Lookup(string s) => Names.GetValueOrDefault(GuidancePolicy.Fold(s));
        if (Lookup(text) is { } direct) return direct;
        text = ChinesePrefix().Replace(EnglishPrefix().Replace(text, ""), "").Trim();
        if (Lookup(text) is { } stripped) return stripped;
        text = ChineseSuffix().Replace(EnglishSuffix().Replace(text, ""), "").Trim();
        if (Lookup(text) is { } simple) return simple;
        if (text.StartsWith("windows ", StringComparison.OrdinalIgnoreCase)) return Lookup(text[8..]);
        if (text.StartsWith("play ", StringComparison.OrdinalIgnoreCase)) return Lookup(EnglishPrefix().Replace(text[5..], ""));
        if (text.StartsWith("播放", StringComparison.Ordinal)) return Lookup(text[2..]);
        return null;
    }
}

public sealed record IconMatch(IconIntent Intent, Box Bounds, bool Accessible = false, bool Text = false);
