using System.Media;
using StickMenWar.Core;

namespace StickMenWar;

/// <summary>Tiny synthesized effects. No wav assets, nothing written outside the process.</summary>
static class SoftAudio
{
    const int Rate = 22050;
    static readonly Dictionary<SoundId, byte[]> Cache = new();
    static readonly SoundPlayer[] Pool = new SoundPlayer[8];
    static int _next;
    static int _lastMs;
    static int _playedThisWindow;

    public static bool Enabled { get; set; } = true;

    public static void Play(SoundId id)
    {
        if (!Enabled) return;
        int now = Environment.TickCount;
        if (now - _lastMs > 80)
        {
            _lastMs = now;
            _playedThisWindow = 0;
        }
        if (_playedThisWindow >= 4) return;
        _playedThisWindow++;

        try
        {
            if (!Cache.TryGetValue(id, out var wav))
            {
                wav = Build(id);
                Cache[id] = wav;
            }
            var player = Pool[_next];
            player ??= Pool[_next] = new SoundPlayer();
            _next = (_next + 1) % Pool.Length;
            player.Stop();
            player.Stream = new MemoryStream(wav, writable: false);
            player.Play();
        }
        catch
        {
            Enabled = false;
        }
    }

    static byte[] Build(SoundId id)
    {
        float seconds = id switch
        {
            SoundId.Boom or SoundId.Stomp => 0.38f,
            SoundId.Goal => 0.32f,
            SoundId.Flame => 0.16f,
            SoundId.Whistle => 0.22f,
            _ => 0.09f
        };
        int n = (int)(Rate * seconds);
        var pcm = new short[n];
        var rng = new Random(17 + (int)id);
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            float env = MathF.Exp(-t * (id is SoundId.Boom or SoundId.Stomp ? 6f : 18f));
            float sample = id switch
            {
                SoundId.Boom => MathF.Sin(2f * MathF.PI * 70f * t) * 0.8f + (float)(rng.NextDouble() * 2 - 1) * 0.25f,
                SoundId.Stomp => MathF.Sin(2f * MathF.PI * 48f * t),
                SoundId.Whistle => MathF.Sin(2f * MathF.PI * (520f + t * 900f) * t),
                SoundId.Flame => (float)(rng.NextDouble() * 2 - 1) * 0.6f,
                SoundId.Splash => (float)(rng.NextDouble() * 2 - 1) * (0.4f + 0.6f * MathF.Sin(t * 90f)),
                SoundId.Goal => MathF.Sin(2f * MathF.PI * (t < 0.14f ? 523f : 784f) * t),
                SoundId.Bite => MathF.Sin(2f * MathF.PI * (90f + MathF.Sin(t * 40f) * 40f) * t),
                SoundId.Thud => MathF.Sin(2f * MathF.PI * 110f * t) * 0.7f + (float)(rng.NextDouble() * 2 - 1) * 0.2f,
                SoundId.Pop => MathF.Sin(2f * MathF.PI * 880f * t),
                _ => (float)(rng.NextDouble() * 2 - 1)
            };
            pcm[i] = (short)Math.Clamp(sample * env * 16000f, short.MinValue, short.MaxValue);
        }
        return Wav(pcm);
    }

    static byte[] Wav(short[] pcm)
    {
        int dataLen = pcm.Length * 2;
        using var ms = new MemoryStream(44 + dataLen);
        using var bw = new BinaryWriter(ms);
        bw.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
        bw.Write(36 + dataLen);
        bw.Write(System.Text.Encoding.ASCII.GetBytes("WAVE"));
        bw.Write(System.Text.Encoding.ASCII.GetBytes("fmt "));
        bw.Write(16);
        bw.Write((short)1);
        bw.Write((short)1);
        bw.Write(Rate);
        bw.Write(Rate * 2);
        bw.Write((short)2);
        bw.Write((short)16);
        bw.Write(System.Text.Encoding.ASCII.GetBytes("data"));
        bw.Write(dataLen);
        foreach (short s in pcm) bw.Write(s);
        return ms.ToArray();
    }
}
