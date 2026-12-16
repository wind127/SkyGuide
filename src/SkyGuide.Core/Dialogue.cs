namespace SkyGuide.Core;

public enum VoicePhase { Off, Listening, Waiting, Reading }

/// <summary>Opt-in turn taking. Only a matching, naturally completed spoken reply can reopen the mic.</summary>
public sealed class Dialogue
{
    private int _turn;
    public VoicePhase Phase { get; private set; }
    public bool Active => Phase != VoicePhase.Off;

    public void Start()
    {
        _turn++;
        Phase = VoicePhase.Listening;
    }

    public void Submitted()
    {
        if (!Active) return;
        _turn++;
        Phase = VoicePhase.Waiting;
    }

    public bool AcceptReply()
    {
        if (Phase != VoicePhase.Waiting) return false;
        Phase = VoicePhase.Reading;
        return true;
    }

    public int Ticket => _turn;

    public bool Next(int ticket)
    {
        if (ticket != _turn || Phase != VoicePhase.Reading) return false;
        Start();
        return true;
    }

    public void Stop()
    {
        _turn++;
        Phase = VoicePhase.Off;
    }
}
