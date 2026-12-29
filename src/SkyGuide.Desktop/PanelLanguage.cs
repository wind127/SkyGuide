namespace SkyGuide.Desktop;

internal static class PanelLanguage
{
    private static readonly bool English = IsEnglish(
        Environment.GetEnvironmentVariable("SKYGUIDE_LANGUAGE"),
        System.Globalization.CultureInfo.CurrentUICulture.Name);

    internal static bool IsEnglish(string? preference, string culture)
    {
        string value = preference?.Trim().ToLowerInvariant() ?? "";
        return value switch
        {
            "en" or "en-us" => true,
            "zh" or "zh-cn" => false,
            _ => !culture.StartsWith("zh", StringComparison.OrdinalIgnoreCase)
        };
    }

    internal static string Pick(string chinese, string english) => English ? english : chinese;
}
