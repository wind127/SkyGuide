namespace SkyGuide.Core;

/// <summary>One bounded microphone turn of 16 kHz mono PCM. Feed short blocks (e.g. 50 ms).</summary>
public sealed class Utterance
{
    public const int Rate = 16000;
    private const int MaxSamples = 20 * Rate;
    private readonly List<float> _samples = new(Rate * 2);
    private int _voiced, _last;
    public bool HasVoice => _voiced >= Rate / 8;
    public bool Finished { get; private set; }

    public void Push(ReadOnlySpan<short> block)
    {
        if (Finished || block.IsEmpty) return;
        int take = Math.Min(block.Length, MaxSamples - _samples.Count);
        double energy = 0;
        foreach (var pcm in block[..take])
        {
            float sample = pcm / 32768f;
            _samples.Add(sample);
            energy += sample * sample;
        }
        if (energy / take > .009 * .009)
        {
            _voiced += take;
            _last = _samples.Count;
        }
        Finished = _samples.Count >= MaxSamples || (HasVoice
            ? _samples.Count - _last >= Rate * .85
            : _samples.Count >= Rate * 9);
    }

    public float[] Audio() => HasVoice ? _samples.ToArray() : [];
}
