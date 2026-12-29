using System.Windows.Markup;

namespace SkyGuide.Desktop.Views;

[MarkupExtensionReturnType(typeof(string))]
public sealed class PanelTextExtension(string chinese, string english) : MarkupExtension
{
    public override object ProvideValue(IServiceProvider serviceProvider) =>
        PanelLanguage.Pick(chinese, english);
}
