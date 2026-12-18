using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Godoodads.Clip.Core;

/// <summary>
/// A clip to write: JPEG frames at a constant <see cref="Fps"/>, and optionally interleaved stereo float
/// audio (as <see cref="PcmRing.Read"/> returns it) that starts with the first frame.
/// </summary>
public sealed record AviClip(int Width, int Height, int Fps, IReadOnlyList<byte[]> Frames, float[] Audio, int SampleRate);

/// <summary>
/// Writes an AVI 1.0 file with an MJPEG video stream and, when there is audio, a 16-bit PCM stereo stream
/// (brief godooclip §4.6). VLC, ffmpeg and most players open it.
/// </summary>
/// <remarks>
/// Layout: <c>RIFF 'AVI '</c> with <c>LIST 'hdrl'</c> (<c>avih</c>, one <c>LIST 'strl'</c> per stream),
/// <c>LIST 'movi'</c> interleaved one second at a time (that second's <c>01wb</c> audio chunk, then its
/// <c>00dc</c> frames), and <c>idx1</c>. Sizes are computed before anything is written, so the output
/// stream need not seek. AVI 1.0 stores 32-bit sizes; a clip over <see cref="MaxFileBytes"/> is refused.
/// </remarks>
public static class AviWriter
{
    public const int Channels = 2;
    public const int BytesPerSample = 2;
    public const int BlockAlign = Channels * BytesPerSample;

    /// <summary>The largest file written: 1 GiB, as most AVI 1.0 readers expect.</summary>
    public const long MaxFileBytes = 1L << 30;

    static readonly byte[] Pad = { 0 };
    const uint FlagHasIndex = 0x10, FlagIsInterleaved = 0x100, IndexKeyframe = 0x10;

    /// <summary>The file size <see cref="Write"/> produces for <paramref name="clip"/>.</summary>
    public static long FileSize(AviClip clip)
    {
        var plan = Plan(clip);
        return 8 + plan.RiffSize;
    }

    /// <summary>
    /// Writes <paramref name="clip"/> to <paramref name="output"/>. Throws <see cref="ArgumentException"/>
    /// for a clip without frames, a size or fps of zero or less, an empty frame, or a file over
    /// <see cref="MaxFileBytes"/>; then nothing is written.
    /// </summary>
    public static void Write(Stream output, AviClip clip)
    {
        ArgumentNullException.ThrowIfNull(output);
        var plan = Plan(clip);
        var frames = clip.Frames;
        bool audio = plan.Samples > 0;
        int fps = clip.Fps;

        var w = new ChunkWriter(output);
        w.FourCc("RIFF"); w.U32((uint)plan.RiffSize); w.FourCc("AVI ");

        w.FourCc("LIST"); w.U32((uint)plan.HdrlSize); w.FourCc("hdrl");
        w.FourCc("avih"); w.U32(56);
        w.U32((uint)(1_000_000 / fps));                          // µs per frame
        w.U32((uint)Math.Min(uint.MaxValue, (long)plan.MaxFrame * fps + plan.BytesPerSecond));
        w.U32(0);                                                // padding granularity
        w.U32(FlagHasIndex | FlagIsInterleaved);
        w.U32((uint)frames.Count);
        w.U32(0);                                                // initial frames
        w.U32(audio ? 2u : 1u);
        w.U32((uint)Math.Max(plan.MaxFrame, plan.BytesPerSecond)); // suggested buffer size
        w.U32((uint)clip.Width); w.U32((uint)clip.Height);
        w.U32(0); w.U32(0); w.U32(0); w.U32(0);

        // Video stream.
        w.FourCc("LIST"); w.U32(4 + 64 + 48); w.FourCc("strl");
        w.FourCc("strh"); w.U32(56);
        w.FourCc("vids"); w.FourCc("MJPG");
        w.U32(0); w.U16(0); w.U16(0); w.U32(0);                  // flags, priority, language, initial frames
        w.U32(1); w.U32((uint)fps);                              // scale, rate: fps frames per second
        w.U32(0); w.U32((uint)frames.Count);                     // start, length
        w.U32((uint)plan.MaxFrame); w.U32(uint.MaxValue); w.U32(0); // buffer size, quality (default), sample size
        w.U16(0); w.U16(0); w.U16((ushort)clip.Width); w.U16((ushort)clip.Height);
        w.FourCc("strf"); w.U32(40);                             // BITMAPINFOHEADER
        w.U32(40); w.U32((uint)clip.Width); w.U32((uint)clip.Height);
        w.U16(1); w.U16(24); w.FourCc("MJPG");
        w.U32((uint)(clip.Width * clip.Height * 3));
        w.U32(0); w.U32(0); w.U32(0); w.U32(0);

        if (audio)
        {
            w.FourCc("LIST"); w.U32(4 + 64 + 26); w.FourCc("strl");
            w.FourCc("strh"); w.U32(56);
            w.FourCc("auds"); w.U32(0);
            w.U32(0); w.U16(0); w.U16(0); w.U32(0);
            w.U32(BlockAlign); w.U32((uint)plan.BytesPerSecond);  // scale, rate: sample frames per second
            w.U32(0); w.U32((uint)plan.Samples);
            w.U32((uint)plan.BytesPerSecond); w.U32(uint.MaxValue); w.U32(BlockAlign);
            w.U16(0); w.U16(0); w.U16(0); w.U16(0);
            w.FourCc("strf"); w.U32(18);                         // WAVEFORMATEX, PCM
            w.U16(1); w.U16(Channels); w.U32((uint)clip.SampleRate); w.U32((uint)plan.BytesPerSecond);
            w.U16(BlockAlign); w.U16(BytesPerSample * 8); w.U16(0);
        }

        w.FourCc("LIST"); w.U32((uint)plan.MoviSize); w.FourCc("movi");
        var pcm = audio ? new byte[plan.BytesPerSecond] : null;
        long sample = 0;
        for (int s = 0; s < plan.Seconds; s++)
        {
            if (audio && sample < plan.Samples)
            {
                int count = (int)Math.Min(clip.SampleRate, plan.Samples - sample);
                ToPcm16(clip.Audio, sample * Channels, count * Channels, pcm);
                w.FourCc("01wb"); w.U32((uint)(count * BlockAlign)); w.Bytes(pcm.AsSpan(0, count * BlockAlign));
                sample += count;
            }
            for (int f = s * fps; f < Math.Min(frames.Count, (s + 1) * fps); f++)
            {
                w.FourCc("00dc"); w.U32((uint)frames[f].Length); w.Bytes(frames[f]);
                if ((frames[f].Length & 1) != 0) w.Bytes(Pad);
            }
        }

        w.FourCc("idx1"); w.U32((uint)(plan.Chunks * 16));
        long offset = 4;                                         // from the 'movi' fourcc
        sample = 0;
        for (int s = 0; s < plan.Seconds; s++)
        {
            if (audio && sample < plan.Samples)
            {
                int count = (int)Math.Min(clip.SampleRate, plan.Samples - sample);
                w.FourCc("01wb"); w.U32(IndexKeyframe); w.U32((uint)offset); w.U32((uint)(count * BlockAlign));
                offset += 8 + count * BlockAlign;
                sample += count;
            }
            for (int f = s * fps; f < Math.Min(frames.Count, (s + 1) * fps); f++)
            {
                int length = frames[f].Length;
                w.FourCc("00dc"); w.U32(IndexKeyframe); w.U32((uint)offset); w.U32((uint)length);
                offset += 8 + length + (length & 1);
            }
        }
        w.Flush();
    }

    /// <summary>Converts interleaved float samples to 16-bit little-endian PCM, clamped to [-1, 1].</summary>
    public static void ToPcm16(float[] source, long start, int count, Span<byte> target)
    {
        for (int i = 0; i < count; i++)
        {
            float v = source[start + i];
            int s = float.IsNaN(v) ? 0 : (int)MathF.Round(Math.Clamp(v, -1f, 1f) * short.MaxValue);
            BinaryPrimitives.WriteInt16LittleEndian(target.Slice(i * 2, 2), (short)s);
        }
    }

    readonly record struct Layout(long RiffSize, int HdrlSize, long MoviSize, int Chunks, int Seconds,
        long Samples, int BytesPerSecond, int MaxFrame);

    static Layout Plan(AviClip clip)
    {
        ArgumentNullException.ThrowIfNull(clip);
        if (clip.Width <= 0 || clip.Height <= 0 || clip.Width > ushort.MaxValue || clip.Height > ushort.MaxValue)
            throw new ArgumentException($"Unusable size {clip.Width}x{clip.Height}.", nameof(clip));
        if (clip.Fps <= 0) throw new ArgumentException($"Unusable fps {clip.Fps}.", nameof(clip));
        if (clip.Frames == null || clip.Frames.Count == 0) throw new ArgumentException("The clip has no frames.", nameof(clip));
        long samples = clip.Audio == null ? 0 : clip.Audio.Length / Channels;
        if (samples > 0 && clip.SampleRate <= 0)
            throw new ArgumentException($"Unusable sample rate {clip.SampleRate}.", nameof(clip));
        int bytesPerSecond = samples > 0 ? clip.SampleRate * BlockAlign : 0;

        long movi = 4;
        int chunks = 0, maxFrame = 0;
        foreach (var frame in clip.Frames)
        {
            if (frame == null || frame.Length == 0) throw new ArgumentException("The clip has an empty frame.", nameof(clip));
            movi += 8 + frame.Length + (frame.Length & 1);
            maxFrame = Math.Max(maxFrame, frame.Length);
            chunks++;
        }
        int seconds = (clip.Frames.Count + clip.Fps - 1) / clip.Fps;
        if (samples > 0)
        {
            // Audio beyond the last frame is cut: the clip ends with its video.
            samples = Math.Min(samples, (long)Math.Ceiling(clip.Frames.Count * (double)clip.SampleRate / clip.Fps));
            int audioChunks = (int)((samples + clip.SampleRate - 1) / clip.SampleRate);
            movi += audioChunks * 8L + samples * BlockAlign;
            chunks += audioChunks;
        }
        int hdrl = 4 + (8 + 56) + (8 + 4 + 64 + 48) + (samples > 0 ? 8 + 4 + 64 + 26 : 0);
        long riff = 4 + (8 + hdrl) + (8 + movi) + (8 + chunks * 16L);
        if (8 + riff > MaxFileBytes)
            throw new ArgumentException($"The clip would be {(8 + riff) / 1e6:F0} MB; AVI 1.0 allows {MaxFileBytes / 1e6:F0} MB.", nameof(clip));
        return new Layout(riff, hdrl, movi, chunks, seconds, samples, bytesPerSecond, maxFrame);
    }

    sealed class ChunkWriter
    {
        readonly Stream _out;
        readonly byte[] _buffer = new byte[64 * 1024];
        int _used;

        public ChunkWriter(Stream output) => _out = output;

        public void FourCc(string code)
        {
            Ensure(4);
            Encoding.ASCII.GetBytes(code, _buffer.AsSpan(_used, 4));
            _used += 4;
        }

        public void U32(uint value)
        {
            Ensure(4);
            BinaryPrimitives.WriteUInt32LittleEndian(_buffer.AsSpan(_used, 4), value);
            _used += 4;
        }

        public void U16(ushort value)
        {
            Ensure(2);
            BinaryPrimitives.WriteUInt16LittleEndian(_buffer.AsSpan(_used, 2), value);
            _used += 2;
        }

        public void Bytes(ReadOnlySpan<byte> data)
        {
            if (data.Length > _buffer.Length - _used)
            {
                Flush();
                _out.Write(data);
                return;
            }
            data.CopyTo(_buffer.AsSpan(_used));
            _used += data.Length;
        }

        public void Flush()
        {
            _out.Write(_buffer, 0, _used);
            _used = 0;
        }

        void Ensure(int bytes)
        {
            if (_buffer.Length - _used < bytes) Flush();
        }
    }
}
