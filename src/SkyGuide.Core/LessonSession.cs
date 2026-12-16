namespace SkyGuide.Core;

public enum SessionState { Stopped, Running, Paused }

public sealed record Observation(long Sequence, Lesson Lesson, CancellationToken Cancellation);

/// <summary>
/// Owned by the UI dispatcher. Only an observation holding the current ticket may update the lesson.
/// Cancellation is advisory for providers. Identity checks here are mandatory, even after Stop → Start.
/// </summary>
public sealed class LessonSession : IDisposable
{
    private CancellationTokenSource? _source;
    private long _sequence;
    private Lesson? _lesson;
    private readonly List<Turn> _turns = [];
    private bool _questionPending;
    private int _interruptedCalls;

    public SessionState State { get; private set; }
    public Guide? Current => _lesson?.Previous;
    public string Goal => _lesson?.Goal ?? "";
    public int Remaining { get; private set; }
    public bool Limited { get; private set; }
    public const int Batch = 30;

    public void Start(string goal, bool limited)
    {
        if (string.IsNullOrWhiteSpace(goal)) throw new ArgumentException("A goal is required.", nameof(goal));
        Stop();
        _lesson = new(goal.Trim());
        Limited = limited;
        Remaining = limited ? Batch : int.MaxValue;
        _questionPending = true;
        State = SessionState.Running;
    }

    public void Ask(string question)
    {
        if (State != SessionState.Running || string.IsNullOrWhiteSpace(question)) return;
        Invalidate();
        _lesson = _lesson! with { Question = question.Trim() };
        _questionPending = true;
    }

    public Observation? BeginObservation()
    {
        if (State != SessionState.Running || _lesson is null) return null;
        Invalidate();
        _source = new();
        return new(_sequence, _lesson with { History = _turns.ToArray() }, _source.Token);
    }

    private long _lastCharge = -1;

    public bool ReserveModelCall(Observation observation)
    {
        if (!Limited || !IsCurrent(observation) || Remaining <= 0 || _lastCharge == observation.Sequence)
            return false;
        _lastCharge = observation.Sequence;
        Remaining--;
        return true;
    }

    public bool IsCurrent(Observation observation) =>
        State == SessionState.Running && observation.Sequence == _sequence &&
        _source is not null && observation.Cancellation == _source.Token && !observation.Cancellation.IsCancellationRequested;

    public bool TryCommit(Observation observation, Guide guide)
    {
        if (!IsCurrent(observation)) return false;
        _interruptedCalls = 0;
        if (_questionPending && guide.Kind != GuideKind.Review)
        {
            _turns.Add(new(observation.Lesson.Current, guide.Spoken));
            if (_turns.Count > 4) _turns.RemoveAt(0);
            _questionPending = false;
        }
        _lesson = _lesson! with { Question = "", Previous = guide };
        _source!.Dispose();
        _source = null;
        return true;
    }

    public void Invalidate()
    {
        _sequence++;
        _source?.Cancel();
        _source?.Dispose();
        _source = null;
    }

    /// <summary>Stop repeated external requests when an animated window never settles.</summary>
    public bool InvalidateFrame()
    {
        if (_source != null && _lastCharge == _sequence) _interruptedCalls++;
        Invalidate();
        return _interruptedCalls >= 3;
    }

    public void Pause()
    {
        if (State != SessionState.Running) return;
        State = SessionState.Paused;
        Invalidate();
    }

    public void Resume()
    {
        if (State != SessionState.Paused || Remaining <= 0) return;
        _interruptedCalls = 0;
        State = SessionState.Running;
    }

    public void AuthorizeNextBatch()
    {
        if (Limited && Remaining == 0 && State == SessionState.Paused) Remaining = Batch;
    }

    public void Stop()
    {
        State = SessionState.Stopped;
        Invalidate();
        _turns.Clear();
        _lesson = null;
        _questionPending = false;
        _interruptedCalls = 0;
        Limited = false;
        Remaining = 0;
    }

    public void Dispose() => Stop();
}
