using System.Windows.Automation;
using SkyGuide.Core;

namespace SkyGuide.Desktop.Platform;

/// <summary>
/// Optional, local-only accessibility read. Names and screen bounds of visible controls only.
/// No value patterns, text selection, input, invocation or traversal outside the selected HWND.
/// </summary>
internal static class ControlReader
{
    private static readonly SemaphoreSlim Slot = new(1, 1);

    public static async Task<IReadOnlyList<Label>> ReadAsync(Surface source, Box area, CancellationToken ct)
    {
        if (source.Kind != SurfaceKind.Window || !Slot.Wait(0)) return [];
        var task = Task.Run<IReadOnlyList<Label>>(() =>
        {
            try
            {
                if (!source.TryGetArea(out _) || ct.IsCancellationRequested) return [];
                var root = AutomationElement.FromHandle(source.Handle);
                var types = new[] { ControlType.Button, ControlType.MenuItem, ControlType.CheckBox, ControlType.TabItem,
                    ControlType.RadioButton, ControlType.Hyperlink, ControlType.ComboBox, ControlType.SplitButton,
                    ControlType.ListItem, ControlType.TreeItem, ControlType.HeaderItem };
                var filter = new OrCondition(types.Select(t =>
                    (Condition)new PropertyCondition(AutomationElement.ControlTypeProperty, t)).ToArray());
                var request = new CacheRequest { AutomationElementMode = AutomationElementMode.None };
                request.Add(AutomationElement.NameProperty);
                request.Add(AutomationElement.BoundingRectangleProperty);
                request.Add(AutomationElement.IsOffscreenProperty);
                request.Add(AutomationElement.IsEnabledProperty);
                request.Add(AutomationElement.IsPasswordProperty);
                var found = new List<Label>();
                using (request.Activate())
                {
                    foreach (AutomationElement item in root.FindAll(TreeScope.Descendants, filter))
                    {
                        if (ct.IsCancellationRequested || found.Count >= 180) break;
                        var info = item.Cached;
                        if (info.IsOffscreen || info.IsPassword || !info.IsEnabled) continue;
                        string text = info.Name?.Trim() ?? "";
                        if (text.Length is < 1 or > 70 || text.Any(char.IsControl)) continue;
                        var rect = info.BoundingRectangle;
                        var normalized = new Box(rect.X, rect.Y, rect.Width, rect.Height).RelativeTo(area);
                        if (normalized.IsUnit && normalized.Area < .22) found.Add(new(text, normalized));
                    }
                }
                return found;
            }
            // Accessibility providers can disappear or decline access between calls. OCR remains available.
            catch (Exception) { return []; }
            finally { Slot.Release(); }
        });
        // Cold UI Automation providers can take over a second to initialize. The live reader
        // overlaps this with OCR and gives late names only a short grace period.
        try { return await task.WaitAsync(TimeSpan.FromSeconds(3), ct); }
        catch (TimeoutException) { return []; }
    }

    public static IReadOnlyList<Label> Merge(IReadOnlyList<Label> ocr, IReadOnlyList<Label> controls)
    {
        if (controls.Count == 0) return ocr;
        var results = controls.Distinct().ToList();
        foreach (var label in ocr)
        {
            bool duplicate = controls.Any(c => c.Bounds.Contains(label.Bounds.CenterX, label.Bounds.CenterY)
                && GuidancePolicy.Fold(c.Text) == GuidancePolicy.Fold(label.Text));
            if (!duplicate) results.Add(label);
        }
        return results;
    }
}
