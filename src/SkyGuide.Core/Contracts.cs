namespace SkyGuide.Core;

public enum GuideKind { Step, Explain, Diagnose, Wait, Done, Review }

public sealed record Guide(GuideKind Kind, string Title, string Detail, Box? Target = null)
{
    public string Spoken => Title.TrimEnd('。', '.', '！') +
        (Title.Any(c => c is >= '\u3400' and <= '\u9fff') ? "。" : ". ") + Detail;
}

public sealed record Label(string Text, Box Bounds);

/// <summary>Only a single authorized surface. Neither pixels nor the list of labels enters history.</summary>
public sealed record Scene(IReadOnlyList<Label> Labels, byte[]? Jpeg = null, IconMatch? Icon = null,
    bool AmbiguousIcon = false);

public sealed record Turn(string Question, string Answer);

public sealed record Lesson(string Goal, string Question = "", IReadOnlyList<Turn>? History = null, Guide? Previous = null)
{
    public string Current => string.IsNullOrWhiteSpace(Question) ? Goal : Question;
    public bool English => !Current.Any(c => c is >= '\u3400' and <= '\u9fff') &&
                           !Goal.Any(c => c is >= '\u3400' and <= '\u9fff');
}

public interface ICoach
{
    Task<Guide> AdviseAsync(Lesson lesson, Scene scene, CancellationToken cancellation);
}

public sealed class CoachException(string message) : Exception(message);
