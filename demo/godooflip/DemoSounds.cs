using Godot;

namespace Godoodads.Demo.Flip;

/// <summary>
/// Sounds for the godooflip demos, made in code so the repo holds no sound files: a paper rustle for
/// page turns and a thump for covers (brief godooflip §4.5: the addon ships none).
/// </summary>
public static class DemoSounds
{
    private const int MixRate = 22050;

    /// <summary>Paper: low-passed noise that swells and fades.</summary>
    public static AudioStreamWav Rustle(float seconds, int seed)
    {
        var random = new RandomNumberGenerator { Seed = (ulong)seed };
        int n = (int)(seconds * MixRate);
        var samples = new float[n];
        float low = 0;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / n;
            low += 0.35f * (random.RandfRange(-1, 1) - low);
            samples[i] = low * 0.6f * Mathf.Sin(Mathf.Pi * t) * (1 - t);
        }
        return Wav(samples);
    }

    /// <summary>A cover: a short low thump with a little noise on the attack.</summary>
    public static AudioStreamWav Thump(float seconds, float loudness)
    {
        var random = new RandomNumberGenerator { Seed = 7 };
        int n = (int)(seconds * MixRate);
        var samples = new float[n];
        for (int i = 0; i < n; i++)
        {
            float time = (float)i / MixRate;
            float decay = Mathf.Exp(-time * 28);
            samples[i] = loudness * decay * (0.8f * Mathf.Sin(Mathf.Tau * 90 * time) + 0.2f * random.RandfRange(-1, 1) * Mathf.Exp(-time * 120));
        }
        return Wav(samples);
    }

    private static AudioStreamWav Wav(float[] samples)
    {
        var data = new byte[samples.Length * 2];
        for (int i = 0; i < samples.Length; i++)
        {
            short v = (short)(Mathf.Clamp(samples[i], -1, 1) * short.MaxValue);
            data[2 * i] = (byte)(v & 0xff);
            data[2 * i + 1] = (byte)((v >> 8) & 0xff);
        }
        return new AudioStreamWav { Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = MixRate, Data = data };
    }
}
