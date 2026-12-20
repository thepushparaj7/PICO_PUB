using Android.Media;

namespace PupParkHost;

/// <summary>
/// Seamless looping procedural background music synthesizer for all 4 worlds:
///   - main:   Very soothing, warm, comfortable cozy lullaby pad + gentle pentatonic chimes
///   - red:    Brooding warm Crimson Rift ember drone + harmonic minor pulse
///   - blue:   Ethereal serene Abyssal Rift frost chimes + shimmering pad
///   - violet: Eerie/scary Void Sanctum music box (detuned minor-2nd/tritone bells + trembling sub-drone)
/// </summary>
public static class MusicPlayer
{
    private const int SampleRate = 22050;
    private static readonly object Sync = new();
    private static readonly Dictionary<string, short[]> LoopCache = new();
    private static CancellationTokenSource? _cts;
    private static string _currentWorld = "main";
    private static bool _enabled = true;
    private static bool _paused = false;

    public static bool Enabled => _enabled;

    public static void SetWorld(string worldId)
    {
        lock (Sync)
        {
            if (_currentWorld == worldId && _cts != null) return;
            _currentWorld = worldId;
            RestartLocked();
        }
    }

    public static void Toggle()
    {
        lock (Sync)
        {
            _enabled = !_enabled;
            RestartLocked();
        }
    }

    public static void Pause()
    {
        lock (Sync)
        {
            _paused = true;
            StopLocked();
        }
    }

    public static void Resume()
    {
        lock (Sync)
        {
            _paused = false;
            RestartLocked();
        }
    }

    public static void Dispose()
    {
        lock (Sync) StopLocked();
    }

    private static void StopLocked()
    {
        if (_cts != null)
        {
            try { _cts.Cancel(); } catch { }
            _cts.Dispose();
            _cts = null;
        }
    }

    private static void RestartLocked()
    {
        StopLocked();
        if (!_enabled || _paused) return;
        string world = _currentWorld;
        var cts = new CancellationTokenSource();
        _cts = cts;
        _ = Task.Run(() => LoopWorker(world, cts.Token));
    }

    private static short[] GetOrBuildLoop(string world)
    {
        lock (LoopCache)
        {
            if (LoopCache.TryGetValue(world, out var cached)) return cached;
        }
        short[] built = SynthesizeTheme(world);
        lock (LoopCache) LoopCache[world] = built;
        return built;
    }

    private static short[] SynthesizeTheme(string world)
    {
        // 8-second seamless musical loop (176,400 samples at 22050 Hz)
        double loopSec = 8.0;
        int total = (int)(SampleRate * loopSec);
        double[] buf = new double[total];

        if (world == "main")
        {
            // Very soothing, warm, cozy Cmaj7 -> Fmaj7 -> Am7 -> G6 pad + gentle lullaby bells
            double[][] chords =
            {
                new[] { 130.81, 196.00, 246.94, 329.63 }, // Cmaj7
                new[] { 174.61, 220.00, 261.63, 329.63 }, // Fmaj7
                new[] { 110.00, 164.81, 196.00, 261.63 }, // Am7
                new[] { 98.00,  146.83, 196.00, 246.94 }  // G6
            };
            double[] melody = { 523.25, 659.25, 587.33, 493.88, 523.25, 440.00, 392.00, 440.00,
                                523.25, 659.25, 783.99, 659.25, 587.33, 493.88, 440.00, 392.00 };
            RenderPad(buf, chords, 2.0, 0.085, warmth: 0.25, tremoloHz: 0.5);
            RenderPlucks(buf, melody, 0.5, 0.10, decay: 3.2, bellOvertone: 2.0);
        }
        else if (world == "red")
        {
            // Crimson Rift: deep warm brooding D minor / Phrygian ember pad + low pulse
            double[][] chords =
            {
                new[] { 73.42, 110.00, 146.83, 174.61 }, // Dm
                new[] { 77.78, 116.54, 155.56, 196.00 }, // Eb
                new[] { 73.42, 110.00, 146.83, 174.61 }, // Dm
                new[] { 65.41, 98.00,  130.81, 164.81 }  // C
            };
            double[] melody = { 293.66, 311.13, 293.66, 220.00, 293.66, 349.23, 329.63, 293.66,
                                293.66, 311.13, 349.23, 311.13, 293.66, 261.63, 220.00, 233.08 };
            RenderPad(buf, chords, 2.0, 0.10, warmth: 0.40, tremoloHz: 1.0);
            RenderPlucks(buf, melody, 0.5, 0.085, decay: 4.5, bellOvertone: 1.5);
        }
        else if (world == "blue")
        {
            // Abyssal Rift: serene, ethereal frosty E minor 9 pad + crystalline high chimes
            double[][] chords =
            {
                new[] { 82.41, 123.47, 164.81, 246.94, 369.99 }, // Em9
                new[] { 98.00, 146.83, 196.00, 293.66, 369.99 }, // Gmaj7
                new[] { 130.81, 164.81, 246.94, 329.63, 392.00 }, // Cmaj7
                new[] { 123.47, 185.00, 246.94, 293.66, 369.99 }  // Bm7
            };
            double[] melody = { 659.25, 739.99, 987.77, 739.99, 659.25, 587.33, 493.88, 587.33,
                                659.25, 783.99, 987.77, 1174.66, 987.77, 739.99, 659.25, 493.88 };
            RenderPad(buf, chords, 2.0, 0.075, warmth: 0.15, tremoloHz: 0.75);
            RenderPlucks(buf, melody, 0.5, 0.085, decay: 2.6, bellOvertone: 3.0);
        }
        else
        {
            // Void Sanctum (Dark Violet — scariest): deep trembling sub-drone + eerie detuned music box
            double[][] chords =
            {
                new[] { 55.00, 82.41, 116.54, 155.56 }, // A + tritone/diminished tension
                new[] { 51.91, 77.78, 110.00, 146.83 }, // Ab eerie shift
                new[] { 55.00, 77.78, 116.54, 164.81 }, // Dark void swell
                new[] { 49.00, 73.42, 103.83, 138.59 }  // Low G diminished
            };
            // Creepy sparse music box with minor-2nd & tritone intervals
            double[] melody = { 440.00, 466.16, 0.0, 622.25, 587.33, 0.0, 466.16, 440.00,
                                415.30, 0.0, 587.33, 554.37, 0.0, 440.00, 415.30, 311.13 };
            RenderPad(buf, chords, 2.0, 0.11, warmth: 0.35, tremoloHz: 2.25);
            RenderPlucks(buf, melody, 0.5, 0.095, decay: 3.8, bellOvertone: 2.756);
        }

        // Smooth 30ms crossfade at loop edges for zero clicks
        int fade = (int)(SampleRate * 0.03);
        short[] pcm = new short[total];
        for (int i = 0; i < total; i++)
        {
            double env = 1.0;
            if (i < fade) env = (double)i / fade;
            else if (i > total - fade) env = (double)(total - i) / fade;
            double v = Math.Tanh(buf[i] * env * 1.15);
            pcm[i] = (short)Math.Clamp(v * 0.62 * short.MaxValue, short.MinValue, short.MaxValue);
        }
        return pcm;
    }

    private static void RenderPad(double[] buf, double[][] chords, double chordSec, double gain, double warmth, double tremoloHz)
    {
        int perChord = (int)(SampleRate * chordSec);
        for (int c = 0; c < chords.Length; c++)
        {
            int start = c * perChord;
            var notes = chords[c];
            for (int i = 0; i < perChord && start + i < buf.Length; i++)
            {
                double t = (double)i / SampleRate;
                double frac = (double)i / perChord;
                double env = Math.Sin(frac * Math.PI);
                double envSoft = 0.35 + 0.65 * Math.Pow(env, 0.55);
                double trem = 1.0 - 0.12 * Math.Sin(2.0 * Math.PI * tremoloHz * t);
                double sum = 0.0;
                for (int n = 0; n < notes.Length; n++)
                {
                    double w = 2.0 * Math.PI * notes[n] * t;
                    sum += Math.Sin(w) + warmth * Math.Sin(w * 2.0);
                }
                buf[start + i] += (sum / notes.Length) * envSoft * trem * gain;
            }
        }
    }

    private static void RenderPlucks(double[] buf, double[] melody, double stepSec, double gain, double decay, double bellOvertone)
    {
        int perStep = (int)(SampleRate * stepSec);
        int noteLen = (int)(SampleRate * 0.95);
        for (int m = 0; m < melody.Length; m++)
        {
            double freq = melody[m];
            if (freq <= 1.0) continue;
            int start = m * perStep;
            for (int i = 0; i < noteLen && start + i < buf.Length; i++)
            {
                double t = (double)i / SampleRate;
                double atk = Math.Min(1.0, t / 0.015);
                double env = atk * Math.Exp(-t * decay);
                double w = 2.0 * Math.PI * freq * t;
                double s = Math.Sin(w) * 0.72 + Math.Sin(w * bellOvertone) * 0.28;
                buf[start + i] += s * env * gain;
            }
        }
    }

    private static void LoopWorker(string world, CancellationToken token)
    {
        AudioTrack? track = null;
        try
        {
            short[] pcm = GetOrBuildLoop(world);
            int minBuf = AudioTrack.GetMinBufferSize(SampleRate, ChannelOut.Mono, Encoding.Pcm16bit);
            int bufBytes = Math.Max(minBuf * 2, 8192);
            var attrs = new AudioAttributes.Builder()
                .SetUsage(AudioUsageKind.Game)!
                .SetContentType(AudioContentType.Music)!
                .Build()!;
            var fmt = new AudioFormat.Builder()
                .SetEncoding(Encoding.Pcm16bit)!
                .SetSampleRate(SampleRate)!
                .SetChannelMask(ChannelOut.Mono)!
                .Build()!;
            track = new AudioTrack(attrs, fmt, bufBytes, AudioTrackMode.Stream, 0);
            track.Play();

            int chunk = 2048;
            while (!token.IsCancellationRequested)
            {
                for (int off = 0; off < pcm.Length && !token.IsCancellationRequested; off += chunk)
                {
                    int len = Math.Min(chunk, pcm.Length - off);
                    track.Write(pcm, off, len);
                }
            }
        }
        catch { }
        finally
        {
            try { track?.Stop(); } catch { }
            try { track?.Release(); } catch { }
            track?.Dispose();
        }
    }
}
