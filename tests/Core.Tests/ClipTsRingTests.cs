using System;
using System.Collections.Generic;
using System.IO;
using Godoodads.Clip.Core;
using Xunit;

namespace Godoodads.Tests;

// Brief godooclip §4.2: the ring keeps whole GOPs of ffmpeg's MPEG-TS output and cuts at keyframes.
public class ClipTsRingTests
{
    const int P = TsClipRing.PacketSize;
    const int Hz = TsClipRing.PtsHz;

    // ffmpeg testsrc 160x90, 30 fps, 5 s, libx264 -g 30: keyframes at PTS 126000 + n * 90000.
    static byte[] Fixture() => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "clip_testsrc_5s.ts"));

    static TsClipRing Feed(byte[] data, double seconds, params int[] chunkSizes)
    {
        var ring = new TsClipRing(seconds);
        if (chunkSizes.Length == 0)
        {
            ring.Append(data);
            return ring;
        }
        int at = 0, c = 0;
        while (at < data.Length)
        {
            int n = Math.Min(chunkSizes[c++ % chunkSizes.Length], data.Length - at);
            ring.Append(data.AsSpan(at, n));
            at += n;
        }
        return ring;
    }

    static int Pid(byte[] data, int packet) => ((data[packet * P + 1] & 0x1F) << 8) | data[packet * P + 2];

    static bool IsRandomAccess(byte[] data, int packet)
    {
        int o = packet * P;
        return (data[o + 3] & 0x20) != 0 && data[o + 4] > 0 && (data[o + 5] & 0x40) != 0;
    }

    // --- Synthetic streams: video PID 0x100 (H.264), audio PID 0x101 (AAC), PMT PID 0x1000. ---

    const int VideoPid = 0x100;
    const int AudioPid = 0x101;

    static byte[] Packet(int pid, bool unitStart, bool randomAccess, ReadOnlySpan<byte> payload, byte fill = 0xFF)
    {
        var p = new byte[P];
        Array.Fill(p, fill);
        p[0] = TsClipRing.SyncByte;
        p[1] = (byte)((unitStart ? 0x40 : 0) | (pid >> 8));
        p[2] = (byte)pid;
        int at = 4;
        if (randomAccess)
        {
            p[3] = 0x30;
            p[4] = 1;
            p[5] = 0x40;
            at = 6;
        }
        else
        {
            p[3] = 0x10;
        }
        payload.CopyTo(p.AsSpan(at));
        return p;
    }

    static byte[] Pat() => Packet(0, true, false, new byte[]
    {
        0x00, // pointer
        0x00, 0xB0, 0x0D, 0x00, 0x01, 0xC1, 0x00, 0x00,
        0x00, 0x01, 0xF0, 0x00, // program 1 -> PMT PID 0x1000
        0, 0, 0, 0, // CRC (not checked)
    });

    static byte[] Pmt() => Packet(0x1000, true, false, new byte[]
    {
        0x00,
        0x02, 0xB0, 0x17, 0x00, 0x01, 0xC1, 0x00, 0x00,
        0xE1, 0x00, // PCR PID
        0xF0, 0x00, // program info length 0
        0x0F, 0xE1, 0x01, 0xF0, 0x00, // AAC on 0x101, listed first
        0x1B, 0xE1, 0x00, 0xF0, 0x00, // H.264 on 0x100
        0, 0, 0, 0,
    });

    static byte[] Pes(long pts)
    {
        pts &= (1L << 33) - 1;
        return new byte[]
        {
            0, 0, 1, 0xE0, 0, 0, 0x80, 0x80, 5,
            (byte)(0x21 | ((pts >> 29) & 0x0E)),
            (byte)(pts >> 22),
            (byte)(0x01 | ((pts >> 14) & 0xFE)),
            (byte)(pts >> 7),
            (byte)(0x01 | ((pts << 1) & 0xFE)),
        };
    }

    /// <summary>One frame: a PES start packet and one continuation packet, marked with <paramref name="mark"/>.</summary>
    static IEnumerable<byte[]> Frame(long pts, bool key, byte mark)
    {
        yield return Packet(VideoPid, true, key, Pes(pts), mark);
        yield return Packet(VideoPid, false, false, ReadOnlySpan<byte>.Empty, mark);
    }

    /// <summary>PAT, PMT, then <paramref name="gops"/> GOPs of 1 s with 3 frames each, starting at <paramref name="startPts"/>.</summary>
    static byte[] Stream(int gops, long startPts = 0)
    {
        var packets = new List<byte[]> { Pat(), Pmt() };
        for (int g = 0; g < gops; g++)
        {
            for (int f = 0; f < 3; f++)
                packets.AddRange(Frame(startPts + g * Hz + f * Hz / 3, f == 0, (byte)g));
            packets.Add(Packet(AudioPid, true, false, ReadOnlySpan<byte>.Empty, (byte)g));
            if (g % 4 == 0)
            {
                packets.Add(Pat());
                packets.Add(Pmt());
                packets.Add(Packet(0x11, true, false, ReadOnlySpan<byte>.Empty));
            }
        }
        return Concat(packets);
    }

    static byte[] Concat(List<byte[]> parts)
    {
        using var ms = new MemoryStream();
        foreach (var part in parts)
            ms.Write(part);
        return ms.ToArray();
    }

    // --- ffmpeg fixture ---

    [Fact]
    public void Fixture_snapshot_starts_with_PAT_PMT_and_a_keyframe()
    {
        var ring = Feed(Fixture(), 2);
        var clip = ring.Snapshot();

        Assert.Equal(0, clip.Length % P);
        Assert.Equal(0, Pid(clip, 0));
        Assert.Equal(0x1000, Pid(clip, 1));
        Assert.Equal(ring.VideoPid, Pid(clip, 2));
        Assert.True(IsRandomAccess(clip, 2));
        Assert.Equal(0x100, ring.VideoPid);
    }

    [Fact]
    public void Fixture_keeps_the_fewest_GOPs_that_cover_the_length()
    {
        // Keyframes at 1.4, 2.4, 3.4, 4.4, 5.4 s. Length 2 s keeps those from 3.4 s.
        var ring = Feed(Fixture(), 2);

        Assert.Equal(3, ring.GopCount);
        Assert.Equal(2.0, ring.BufferedSeconds, 6);
        Assert.Equal(0, ring.SkippedBytes);
    }

    [Fact]
    public void Fixture_longer_than_the_stream_keeps_everything_from_the_first_keyframe()
    {
        var data = Fixture();
        var clip = Feed(data, 30).Snapshot();

        Assert.Equal(5, Feed(data, 30).GopCount);
        // The fixture has 413 video packets (the first is the first keyframe) and 110 repeated tables.
        // The snapshot holds PAT, PMT and every video packet before the last frame start (packet 520 of 523).
        int videoPackets = 0, lastStart = -1;
        for (int i = 0; i < data.Length / P; i++)
        {
            if (Pid(data, i) != 0x100)
                continue;
            if ((data[i * P + 1] & 0x40) != 0)
                lastStart = videoPackets;
            videoPackets++;
        }
        Assert.Equal(413, videoPackets);
        Assert.Equal((2 + lastStart) * P, clip.Length);
    }

    [Theory]
    [InlineData(new[] { 1 })]
    [InlineData(new[] { 7, 187, 189 })]
    [InlineData(new[] { 4096 })]
    [InlineData(new[] { 65536, 3 })]
    public void Chunk_sizes_do_not_change_the_snapshot(int[] chunks)
    {
        var data = Fixture();
        Assert.Equal(Feed(data, 2).Snapshot(), Feed(data, 2, chunks).Snapshot());
    }

    [Fact]
    public void Garbage_between_packets_is_skipped()
    {
        var data = Fixture();
        var dirty = new List<byte[]> { new byte[] { 1, 2, 3 } };
        for (int i = 0; i < data.Length; i += P)
        {
            dirty.Add(data.AsSpan(i, P).ToArray());
            if (i / P % 50 == 0)
                dirty.Add(new byte[] { 0x00, 0x11 });
        }
        var ring = Feed(Concat(dirty), 2, 1000);

        Assert.Equal(Feed(data, 2).Snapshot(), ring.Snapshot());
        Assert.True(ring.SkippedBytes > 3);
    }

    // --- Synthetic streams ---

    [Fact]
    public void Nothing_is_kept_before_the_first_keyframe()
    {
        var packets = new List<byte[]> { Pat(), Pmt() };
        packets.AddRange(Frame(0, false, 1));
        packets.AddRange(Frame(3000, false, 1));
        var ring = Feed(Concat(packets), 30);

        Assert.Equal(0, ring.GopCount);
        Assert.Empty(ring.Snapshot());
    }

    [Fact]
    public void Keyframe_without_PAT_and_PMT_gives_no_snapshot()
    {
        var packets = new List<byte[]>(Frame(0, true, 1));
        var ring = Feed(Concat(packets), 30);

        Assert.Empty(ring.Snapshot());
        Assert.Equal(-1, ring.VideoPid);
    }

    [Fact]
    public void Forty_seconds_keep_thirty_one_GOPs()
    {
        var ring = Feed(Stream(40), 30);

        Assert.Equal(31, ring.GopCount);
        Assert.Equal(30.0, ring.BufferedSeconds, 6);
        // The first GOP after PAT and PMT is GOP 9 (keyframes 9..39).
        var clip = ring.Snapshot();
        Assert.True(IsRandomAccess(clip, 2));
        Assert.Equal(9, clip[3 * P - 1]);
    }

    [Fact]
    public void Video_PID_comes_from_the_PMT_not_the_first_stream()
    {
        Assert.Equal(VideoPid, Feed(Stream(2), 30).VideoPid);
    }

    [Fact]
    public void Tables_and_SDT_are_written_once_at_the_start()
    {
        var clip = Feed(Stream(12), 5).Snapshot();
        int tables = 0;
        for (int i = 0; i < clip.Length / P; i++)
        {
            int pid = Pid(clip, i);
            if (pid is 0 or 0x1000 or 0x11)
                tables++;
        }
        Assert.Equal(2, tables);
    }

    [Fact]
    public void Open_GOP_is_cut_before_its_last_frame_start()
    {
        // Two GOPs, then one more keyframe and its frames: the last frame (mark 2) may still be incomplete.
        var clip = Feed(Stream(3), 30).Snapshot();
        int videoPackets = 0;
        for (int i = 0; i < clip.Length / P; i++)
            if (Pid(clip, i) == VideoPid)
                videoPackets++;

        // GOPs 0 and 1 whole (3 frames of 2 packets), GOP 2 up to its last frame start (2 frames).
        Assert.Equal(6 + 6 + 4, videoPackets);
    }

    [Fact]
    public void PTS_wrap_keeps_the_timeline_continuous()
    {
        long start = (1L << 33) - 5L * Hz;
        var ring = Feed(Stream(20, start), 10);

        Assert.Equal(11, ring.GopCount);
        Assert.Equal(10.0, ring.BufferedSeconds, 6);
    }

    [Fact]
    public void Byte_cap_drops_the_oldest_GOPs()
    {
        var ring = new TsClipRing(30, maxBytes: 20 * P);
        ring.Append(Stream(10));

        Assert.True(ring.BufferedBytes <= 20 * P);
        Assert.True(ring.GopCount is >= 1 and < 10);
    }

    [Fact]
    public void Clear_forgets_everything()
    {
        var ring = Feed(Stream(5), 30);
        ring.Clear();

        Assert.Equal(0, ring.GopCount);
        Assert.Equal(0, ring.BufferedBytes);
        Assert.Empty(ring.Snapshot());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    public void Length_must_be_positive(double seconds)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new TsClipRing(seconds));
    }
}
