using Android.Media;

namespace PupParkHost;

/// <summary>
/// Procedural 16-bit PCM sound effects synthesizer in pure C# (zero external audio files).
/// </summary>
public static class SoundFx
{
    public static bool Muted { get; set; } = false;
    private const int SampleRate = 22050;

    public static void PlayJump() => PlaySweep(320f, 640f, 0.09f, 0.22f, wave: 0);
    public static void PlayLand() => PlaySweep(160f, 80f, 0.05f, 0.16f, wave: 1);
    public static void PlaySpring() => PlaySweep(260f, 920f, 0.16f, 0.26f, wave: 0);
    public static void PlayButton() => PlaySweep(520f, 680f, 0.07f, 0.20f, wave: 1);
    public static void PlayCrumble() => PlaySweep(190f, 62f, 0.14f, 0.20f, wave: 2);
    public static void PlayShoot() => PlaySweep(480f, 190f, 0.09f, 0.16f, wave: 2);
    public static void PlayTick() => PlaySweep(840f, 760f, 0.03f, 0.10f, wave: 0);
    public static void PlayCheckpoint() => PlayArpeggio(new[] { 523.25f, 659.25f, 783.99f }, 0.07f, 0.24f);
    public static void PlayKey() => PlayArpeggio(new[] { 587.33f, 783.99f, 1046.5f }, 0.08f, 0.26f);
    public static void PlayRespawn() => PlaySweep(360f, 110f, 0.20f, 0.24f, wave: 2);
    public static void PlayWin() => PlayArpeggio(new[] { 523.25f, 659.25f, 783.99f, 1046.5f }, 0.10f, 0.28f);

    private static void PlaySweep(float f0, float f1, float seconds, float gain, int wave)
    {
        if (Muted) return;
        _ = Task.Run(() =>
        {
            int count = (int)(SampleRate * seconds);
            short[] pcm = new short[count];
            double phase = 0.0;
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / count;
                float freq = f0 + (f1 - f0) * t;
                float env = (1f - t) * MathF.Min(1f, t * 18f);
                phase += 2.0 * Math.PI * freq / SampleRate;
                double s = wave switch
                {
                    1 => Math.Sign(Math.Sin(phase)) * 0.6,
                    2 => ((phase / Math.PI) % 2.0) - 1.0,
                    _ => Math.Sin(phase)
                };
                pcm[i] = (short)Math.Clamp(s * env * gain * short.MaxValue, short.MinValue, short.MaxValue);
            }
            OutputPcm(pcm);
        });
    }

    private static void PlayArpeggio(float[] notes, float noteSec, float gain)
    {
        if (Muted) return;
        _ = Task.Run(() =>
        {
            int perNote = (int)(SampleRate * noteSec);
            short[] pcm = new short[perNote * notes.Length];
            for (int n = 0; n < notes.Length; n++)
            {
                double phase = 0.0;
                for (int i = 0; i < perNote; i++)
                {
                    float t = (float)i / perNote;
                    float env = (1f - t * 0.7f) * MathF.Min(1f, t * 20f);
                    phase += 2.0 * Math.PI * notes[n] / SampleRate;
                    double s = Math.Sin(phase) * 0.7 + Math.Sin(phase * 2.0) * 0.3;
                    pcm[n * perNote + i] = (short)Math.Clamp(s * env * gain * short.MaxValue, short.MinValue, short.MaxValue);
                }
            }
            OutputPcm(pcm);
        });
    }

    private static void OutputPcm(short[] pcm)
    {
        try
        {
            int bufBytes = pcm.Length * 2;
            var attrs = new AudioAttributes.Builder()
                .SetUsage(AudioUsageKind.Game)!
                .SetContentType(AudioContentType.Sonification)!
                .Build()!;
            var fmt = new AudioFormat.Builder()
                .SetEncoding(Encoding.Pcm16bit)!
                .SetSampleRate(SampleRate)!
                .SetChannelMask(ChannelOut.Mono)!
                .Build()!;
            using var track = new AudioTrack(attrs, fmt, bufBytes, AudioTrackMode.Static, 0);
            track.Write(pcm, 0, pcm.Length);
            track.Play();
            Thread.Sleep((int)(pcm.Length * 1000.0 / SampleRate) + 40);
            track.Stop();
        }
        catch { }
    }
}
