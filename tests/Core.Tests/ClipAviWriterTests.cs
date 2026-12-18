using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using Godoodads.Clip.Core;
using Xunit;

namespace Godoodads.Tests;

// Brief godooclip §4.6: AviWriter writes AVI 1.0 with MJPEG video, 16-bit PCM stereo, per-second interleaving
// and idx1. The tests parse the file back with the small reader below.
public class ClipAviWriterTests
{
    static byte[] Fixture(int i) => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", $"clip_frame_{i}.jpg"));

    static byte[] Frame(int id, int size) => Enumerable.Repeat((byte)id, size).ToArray();

    static Avi WriteAndRead(AviClip clip)
    {
        using var stream = new MemoryStream();
        AviWriter.Write(stream, clip);
        Assert.Equal(AviWriter.FileSize(clip), stream.Length);
        return Avi.Parse(stream.ToArray());
    }

    [Fact]
    public void HeadersDescribeBothStreams()
    {
        var frames = Enumerable.Range(0, 25).Select(i => Frame(i, 100 + i)).ToArray();
        var audio = new float[44100 * 2 + 300];                    // 1 s plus 150 sample frames
        var avi = WriteAndRead(new AviClip(854, 480, 20, frames, audio, 44100));

        Assert.Equal(50_000u, avi.Avih[0]);                        // µs per frame
        Assert.Equal(0x110u, avi.Avih[3]);                         // has index, interleaved
        Assert.Equal(25u, avi.Avih[4]);
        Assert.Equal(2u, avi.Avih[6]);
        Assert.Equal((854u, 480u), (avi.Avih[8], avi.Avih[9]));

        var v = avi.Streams[0];
        Assert.Equal(("vids", "MJPG"), (v.Type, v.Handler));
        Assert.Equal((1u, 20u, 25u), (v.Scale, v.Rate, v.Length));
        Assert.Equal("MJPG", Encoding.ASCII.GetString(v.Format, 16, 4));
        Assert.Equal(854, BitConverter.ToInt32(v.Format, 4));
        Assert.Equal(24, BitConverter.ToUInt16(v.Format, 14));

        var a = avi.Streams[1];
        Assert.Equal("auds", a.Type);
        Assert.Equal((4u, 44100u * 4, 44100u + 150), (a.Scale, a.Rate, a.Length));
        Assert.Equal(1, BitConverter.ToUInt16(a.Format, 0));        // PCM
        Assert.Equal(2, BitConverter.ToUInt16(a.Format, 2));
        Assert.Equal(44100, BitConverter.ToInt32(a.Format, 4));
        Assert.Equal(4, BitConverter.ToUInt16(a.Format, 12));
        Assert.Equal(16, BitConverter.ToUInt16(a.Format, 14));
    }

    [Fact]
    public void MoviInterleavesEachSecondAndTheIndexPointsAtTheChunks()
    {
        var frames = Enumerable.Range(0, 5).Select(i => Frame(i + 1, 3 + i)).ToArray(); // odd and even sizes
        var audio = new float[12 * 2];                              // 3 s at rate 4; the video lasts 2.5 s
        var avi = WriteAndRead(new AviClip(8, 8, 2, frames, audio, 4));

        Assert.Equal(new[] { "01wb", "00dc", "00dc", "01wb", "00dc", "00dc", "01wb", "00dc" }, avi.Movi.Select(c => c.Id));
        Assert.Equal(new[] { 16, 3, 4, 16, 5, 6, 8, 7 }, avi.Movi.Select(c => c.Data.Length));
        Assert.Equal(frames, avi.Movi.Where(c => c.Id == "00dc").Select(c => c.Data));
        Assert.Equal(avi.Movi.Count, avi.Index.Count);
        for (int i = 0; i < avi.Index.Count; i++)
        {
            var (id, flags, offset, size) = avi.Index[i];
            Assert.Equal(avi.Movi[i].Id, id);
            Assert.Equal(0x10u, flags);
            Assert.Equal(avi.Movi[i].OffsetFromMovi, offset);       // offsets count from the 'movi' fourcc
            Assert.Equal((uint)avi.Movi[i].Data.Length, size);
        }
        Assert.Equal(10u, avi.Streams[1].Length);                   // audio beyond the video is cut
    }

    [Fact]
    public void FloatAudioBecomesClamped16Bit()
    {
        var audio = new[] { 0f, 1f, -1f, 0.5f, 2f, -3f, float.NaN, -0.25f };
        var avi = WriteAndRead(new AviClip(8, 8, 1, new[] { Frame(1, 4) }, audio, 4));
        var pcm = avi.Movi.Single(c => c.Id == "01wb").Data;
        var samples = Enumerable.Range(0, pcm.Length / 2).Select(i => BitConverter.ToInt16(pcm, i * 2));
        Assert.Equal(new short[] { 0, 32767, -32767, 16384, 32767, -32767, 0, -8192 }, samples);
    }

    [Fact]
    public void WithoutAudioThereIsOneStream()
    {
        foreach (var audio in new[] { null, Array.Empty<float>() })
        {
            var avi = WriteAndRead(new AviClip(8, 8, 20, new[] { Frame(1, 5) }, audio, 0));
            Assert.Equal(1u, avi.Avih[6]);
            Assert.Single(avi.Streams);
            Assert.Equal(new[] { "00dc" }, avi.Movi.Select(c => c.Id));
            Assert.Single(avi.Index);
        }
    }

    [Fact]
    public void UnusableClipsAreRefusedBeforeWriting()
    {
        var one = new[] { Frame(1, 4) };
        var bad = new[]
        {
            new AviClip(8, 8, 20, Array.Empty<byte[]>(), null, 0),
            new AviClip(0, 8, 20, one, null, 0),
            new AviClip(8, 8, 0, one, null, 0),
            new AviClip(8, 8, 20, new[] { Frame(1, 4), Array.Empty<byte>() }, null, 0),
            new AviClip(8, 8, 20, one, new float[4], 0),
        };
        foreach (var clip in bad)
        {
            using var stream = new MemoryStream();
            Assert.Throws<ArgumentException>(() => AviWriter.Write(stream, clip));
            Assert.Equal(0, stream.Length);
        }
    }

    [Fact]
    public void ClipsOverOneGigabyteAreRefused()
    {
        var big = new byte[1024 * 1024];                             // shared: no real gigabyte in memory
        var frames = Enumerable.Repeat(big, 1023).ToArray();
        Assert.True(AviWriter.FileSize(new AviClip(8, 8, 20, frames, null, 0)) < AviWriter.MaxFileBytes);
        var tooMany = Enumerable.Repeat(big, 1024).ToArray();
        using var stream = new MemoryStream();
        Assert.Throws<ArgumentException>(() => AviWriter.Write(stream, new AviClip(8, 8, 20, tooMany, null, 0)));
        Assert.Equal(0, stream.Length);
    }

    // With ffprobe on PATH: a real player library opens the file with the right frame count and durations.
    [Fact]
    public void FfprobeReadsTheFile()
    {
        string ffprobe = FindOnPath("ffprobe");
        if (ffprobe == null) return;
        var frames = Enumerable.Range(0, 30).Select(i => Fixture(i % 2)).ToArray();   // 1.5 s at 20 fps
        var audio = Enumerable.Range(0, 48000 * 3).Select(i => MathF.Sin(i / 20f) * 0.3f).ToArray(); // 1.5 s stereo
        string path = Path.Combine(Path.GetTempPath(), $"godooclip-avi-{Guid.NewGuid():N}.avi");
        try
        {
            using (var file = File.Create(path))
                AviWriter.Write(file, new AviClip(64, 36, 20, frames, audio, 48000));
            var info = new ProcessStartInfo(ffprobe)
            {
                RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false,
            };
            foreach (var arg in new[] { "-v", "error", "-count_frames", "-show_entries",
                         "stream=codec_name,width,height,nb_read_frames,sample_rate,duration", "-of", "compact=p=0:nk=1", path })
                info.ArgumentList.Add(arg);
            using var process = Process.Start(info);
            string output = process.StandardOutput.ReadToEnd();
            string errors = process.StandardError.ReadToEnd();
            process.WaitForExit();
            Assert.Equal("", errors.Trim());
            var lines = output.Trim().Split('\n');
            Assert.StartsWith("mjpeg|64|36|", lines[0]);
            Assert.Contains("|1.500000|30", lines[0]);
            Assert.StartsWith("pcm_s16le|48000|", lines[1]);
        }
        finally
        {
            File.Delete(path);
        }
    }

    static string FindOnPath(string name) =>
        (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator)
            .Select(dir => Path.Combine(dir, name)).FirstOrDefault(File.Exists);

    // A minimal AVI reader for the tests: the main header, each stream's strh/strf, movi chunks and idx1.
    sealed class Avi
    {
        public uint[] Avih;
        public readonly List<Stream> Streams = new();
        public readonly List<Chunk> Movi = new();
        public readonly List<(string Id, uint Flags, uint Offset, uint Size)> Index = new();

        public sealed record Stream(string Type, string Handler, uint Scale, uint Rate, uint Length, byte[] Format);
        public sealed record Chunk(string Id, byte[] Data, uint OffsetFromMovi);

        static string Cc(byte[] b, int at) => Encoding.ASCII.GetString(b, at, 4);
        static uint U32(byte[] b, int at) => BitConverter.ToUInt32(b, at);

        public static Avi Parse(byte[] b)
        {
            Assert.Equal("RIFF", Cc(b, 0));
            Assert.Equal((uint)b.Length - 8, U32(b, 4));
            Assert.Equal("AVI ", Cc(b, 8));
            var avi = new Avi();
            int at = 12;
            while (at < b.Length)
            {
                string id = Cc(b, at);
                int size = (int)U32(b, at + 4);
                if (id == "LIST" && Cc(b, at + 8) == "hdrl") avi.ParseHdrl(b, at + 12, at + 8 + size);
                else if (id == "LIST" && Cc(b, at + 8) == "movi") avi.ParseMovi(b, at + 8, at + 8 + size);
                else if (id == "idx1")
                    for (int e = at + 8; e < at + 8 + size; e += 16)
                        avi.Index.Add((Cc(b, e), U32(b, e + 4), U32(b, e + 8), U32(b, e + 12)));
                else Assert.Fail($"unexpected top-level chunk {id}");
                at += 8 + size + (size & 1);
            }
            Assert.Equal(b.Length, at);
            return avi;
        }

        void ParseHdrl(byte[] b, int at, int end)
        {
            Assert.Equal("avih", Cc(b, at));
            Assert.Equal(56u, U32(b, at + 4));
            Avih = Enumerable.Range(0, 14).Select(i => U32(b, at + 8 + i * 4)).ToArray();
            at += 8 + 56;
            while (at < end)
            {
                Assert.Equal("LIST", Cc(b, at));
                int size = (int)U32(b, at + 4);
                Assert.Equal("strl", Cc(b, at + 8));
                int h = at + 12;
                Assert.Equal("strh", Cc(b, h));
                Assert.Equal(56u, U32(b, h + 4));
                int f = h + 8 + 56;
                Assert.Equal("strf", Cc(b, f));
                int fSize = (int)U32(b, f + 4);
                Assert.Equal(at + 8 + size, f + 8 + fSize);
                Streams.Add(new Stream(Cc(b, h + 8), Cc(b, h + 12), U32(b, h + 28), U32(b, h + 32), U32(b, h + 40),
                    b.AsSpan(f + 8, fSize).ToArray()));
                at += 8 + size;
            }
            Assert.Equal(end, at);
        }

        void ParseMovi(byte[] b, int moviFourCc, int end)
        {
            int at = moviFourCc + 4;
            while (at < end)
            {
                int size = (int)U32(b, at + 4);
                Movi.Add(new Chunk(Cc(b, at), b.AsSpan(at + 8, size).ToArray(), (uint)(at - moviFourCc)));
                at += 8 + size + (size & 1);
            }
            Assert.Equal(end, at);
        }
    }
}
