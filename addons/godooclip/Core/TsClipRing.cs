using System;
using System.Collections.Generic;

namespace Godoodads.Clip.Core;

/// <summary>
/// Keeps the last seconds of an MPEG-TS video stream in memory, cut at keyframes (brief godooclip §4.2).
/// ffmpeg's stdout is appended in chunks of any size; <see cref="Snapshot"/> returns a stream that starts
/// with the latest PAT and PMT and a keyframe, so a player can open it on its own.
/// </summary>
/// <remarks>
/// A GOP starts at a packet on the video PID with payload_unit_start and the adaptation field's
/// random_access_indicator, which ffmpeg's mpegts muxer sets on keyframes. Its time is the PES PTS of that
/// packet. The oldest GOPs are dropped while the remaining ones still span <see cref="LengthSeconds"/>
/// from start to the newest keyframe, so a snapshot covers between the length and the length plus one GOP.
/// PAT, PMT and SDT packets are not stored in GOPs; the latest PAT and PMT are written once at the start.
/// Thread-safe: one thread may append while another takes snapshots.
/// </remarks>
public sealed class TsClipRing
{
    public const int PacketSize = 188;
    public const byte SyncByte = 0x47;
    public const int PtsHz = 90000;

    const int PatPid = 0x0000;
    const int SdtPid = 0x0011;
    const int NullPid = 0x1FFF;
    const long PtsWrap = 1L << 33;

    readonly object _gate = new();
    readonly byte[] _pending = new byte[PacketSize];
    int _pendingLength;

    readonly LinkedList<Gop> _gops = new();
    long _bufferedBytes;

    byte[] _pat;
    byte[] _pmt;
    int _pmtPid = -1;
    int _videoPid = -1;

    bool _hasPts;
    long _firstPts = -1;
    long _lastRawPts;
    long _lastPts;

    /// <param name="lengthSeconds">Clip length the ring keeps, at least this long once enough has arrived.</param>
    /// <param name="maxBytes">Safety cap: the oldest GOPs are dropped beyond it even if the clip gets shorter.</param>
    public TsClipRing(double lengthSeconds, long maxBytes = 512L * 1024 * 1024)
    {
        if (!(lengthSeconds > 0))
            throw new ArgumentOutOfRangeException(nameof(lengthSeconds), "The clip length must be positive.");
        if (maxBytes <= 0)
            throw new ArgumentOutOfRangeException(nameof(maxBytes), "The byte cap must be positive.");
        LengthSeconds = lengthSeconds;
        MaxBytes = maxBytes;
    }

    public double LengthSeconds { get; }
    public long MaxBytes { get; }

    /// <summary>Bytes skipped to find the next sync byte, a sign of a damaged stream.</summary>
    public long SkippedBytes { get { lock (_gate) return _skippedBytes; } }
    long _skippedBytes;

    public int GopCount { get { lock (_gate) return _gops.Count; } }

    /// <summary>
    /// PTS of the first video frame since the start or <see cref="Clear"/>, or -1. Unwrapped PTS count on from
    /// it, so <c>(pts − FirstPts) · fps / 90000</c> is a frame's number in the stream.
    /// </summary>
    public long FirstPts { get { lock (_gate) return _firstPts; } }

    public long BufferedBytes { get { lock (_gate) return _bufferedBytes; } }

    /// <summary>The H.264 or other video PID found in the PMT, or -1 before the PMT arrived.</summary>
    public int VideoPid { get { lock (_gate) return _videoPid; } }

    /// <summary>Time from the oldest to the newest keyframe; the open GOP after it is not counted.</summary>
    public double BufferedSeconds
    {
        get
        {
            lock (_gate)
                return _gops.Count == 0 ? 0 : (_gops.Last.Value.Pts - _gops.First.Value.Pts) / (double)PtsHz;
        }
    }

    public void Append(ReadOnlySpan<byte> data)
    {
        lock (_gate)
        {
            int i = 0;
            while (i < data.Length)
            {
                if (_pendingLength == 0)
                {
                    if (data[i] != SyncByte)
                    {
                        int next = data[i..].IndexOf(SyncByte);
                        int skip = next < 0 ? data.Length - i : next;
                        _skippedBytes += skip;
                        i += skip;
                        continue;
                    }
                    if (data.Length - i >= PacketSize)
                    {
                        HandlePacket(data.Slice(i, PacketSize));
                        i += PacketSize;
                        continue;
                    }
                }
                int n = Math.Min(PacketSize - _pendingLength, data.Length - i);
                data.Slice(i, n).CopyTo(_pending.AsSpan(_pendingLength));
                _pendingLength += n;
                i += n;
                if (_pendingLength == PacketSize)
                {
                    _pendingLength = 0;
                    HandlePacket(_pending);
                }
            }
        }
    }

    /// <summary>
    /// The buffered clip as one MPEG-TS stream: PAT, PMT, then every GOP. The open GOP is cut before its
    /// last video PES start, so only whole frames are written. Empty when no keyframe has arrived yet.
    /// </summary>
    public byte[] Snapshot() => Snapshot(out _);

    /// <summary>
    /// <see cref="Snapshot()"/>, with the unwrapped PTS of its first frame (the first GOP's keyframe), or -1
    /// when empty. With <see cref="FirstPts"/> it gives the clip's first frame as a frame count from the start.
    /// </summary>
    public byte[] Snapshot(out long startPts)
    {
        lock (_gate)
        {
            startPts = -1;
            if (_gops.Count == 0 || _pat == null || _pmt == null)
                return Array.Empty<byte>();
            startPts = _gops.First.Value.Pts;
            long total = 2 * PacketSize;
            foreach (var gop in _gops)
                total += gop == _gops.Last.Value ? gop.CompleteLength : gop.Length;
            var result = new byte[total];
            _pat.CopyTo(result, 0);
            _pmt.CopyTo(result, PacketSize);
            int at = 2 * PacketSize;
            foreach (var gop in _gops)
            {
                int length = gop == _gops.Last.Value ? gop.CompleteLength : gop.Length;
                Buffer.BlockCopy(gop.Data, 0, result, at, length);
                at += length;
            }
            return result;
        }
    }

    public void Clear()
    {
        lock (_gate)
        {
            _gops.Clear();
            _bufferedBytes = 0;
            _pendingLength = 0;
            _pat = _pmt = null;
            _pmtPid = _videoPid = -1;
            _hasPts = false;
            _firstPts = -1;
        }
    }

    /// <summary>Handles one packet; <see cref="Append"/> only passes packets that start with the sync byte.</summary>
    void HandlePacket(ReadOnlySpan<byte> packet)
    {
        bool transportError = (packet[1] & 0x80) != 0;
        if (transportError)
            return;
        bool unitStart = (packet[1] & 0x40) != 0;
        int pid = ((packet[1] & 0x1F) << 8) | packet[2];
        int adaptation = (packet[3] >> 4) & 0x3;
        int payloadStart = 4;
        bool randomAccess = false;
        if ((adaptation & 0x2) != 0)
        {
            int afLength = packet[4];
            payloadStart = 5 + afLength;
            randomAccess = afLength > 0 && (packet[5] & 0x40) != 0;
        }
        bool hasPayload = (adaptation & 0x1) != 0 && payloadStart < PacketSize;

        if (pid == PatPid)
        {
            if (unitStart && hasPayload && ReadPat(packet, payloadStart) is int pmtPid)
            {
                _pat = packet.ToArray();
                _pmtPid = pmtPid;
            }
            return;
        }
        if (pid == _pmtPid)
        {
            if (unitStart && hasPayload && ReadPmt(packet, payloadStart) is int videoPid)
            {
                _pmt = packet.ToArray();
                _videoPid = videoPid;
            }
            return;
        }
        if (pid == SdtPid || pid == NullPid)
            return;

        bool videoUnitStart = pid == _videoPid && unitStart && hasPayload;
        if (videoUnitStart && randomAccess && ReadPts(packet, payloadStart) is long rawPts)
        {
            StartGop(Unwrap(rawPts));
        }
        else if (videoUnitStart && ReadPts(packet, payloadStart) is long framePts)
        {
            Unwrap(framePts);
        }

        if (_gops.Count == 0)
            return;
        var open = _gops.Last.Value;
        if (videoUnitStart)
            open.CompleteLength = open.Length;
        open.Add(packet);
        _bufferedBytes += PacketSize;
        TrimBytes();
    }

    void StartGop(long pts)
    {
        if (_gops.Count > 0)
            _gops.Last.Value.CompleteLength = _gops.Last.Value.Length;
        _gops.AddLast(new Gop(pts));
        long length = (long)Math.Round(LengthSeconds * PtsHz);
        // Drop the oldest GOP while the next one alone still starts a span of the full length.
        while (_gops.Count > 2 && pts - _gops.First.Next.Value.Pts >= length)
            DropOldest();
    }

    void TrimBytes()
    {
        while (_gops.Count > 1 && _bufferedBytes > MaxBytes)
            DropOldest();
    }

    void DropOldest()
    {
        _bufferedBytes -= _gops.First.Value.Length;
        _gops.RemoveFirst();
    }

    /// <summary>Maps the 33-bit PTS to a continuous timeline: steps of less than half the range count as forward or back.</summary>
    long Unwrap(long raw)
    {
        if (!_hasPts)
        {
            _hasPts = true;
            _firstPts = raw;
            _lastRawPts = raw;
            _lastPts = raw;
            return raw;
        }
        long delta = (raw - _lastRawPts) & (PtsWrap - 1);
        if (delta >= PtsWrap / 2)
            delta -= PtsWrap;
        _lastRawPts = raw;
        _lastPts += delta;
        return _lastPts;
    }

    /// <summary>PMT PID of the first program in a single-packet PAT, or null.</summary>
    static int? ReadPat(ReadOnlySpan<byte> packet, int payloadStart)
    {
        int s = payloadStart + 1 + packet[payloadStart]; // pointer field
        if (s + 8 > PacketSize || packet[s] != 0x00)
            return null;
        int sectionEnd = s + 3 + (((packet[s + 1] & 0x0F) << 8) | packet[s + 2]) - 4; // before the CRC
        sectionEnd = Math.Min(sectionEnd, PacketSize);
        for (int e = s + 8; e + 4 <= sectionEnd; e += 4)
        {
            int program = (packet[e] << 8) | packet[e + 1];
            if (program != 0)
                return ((packet[e + 2] & 0x1F) << 8) | packet[e + 3];
        }
        return null;
    }

    /// <summary>PID of the first video stream in a single-packet PMT, or null.</summary>
    static int? ReadPmt(ReadOnlySpan<byte> packet, int payloadStart)
    {
        int s = payloadStart + 1 + packet[payloadStart];
        if (s + 12 > PacketSize || packet[s] != 0x02)
            return null;
        int sectionEnd = s + 3 + (((packet[s + 1] & 0x0F) << 8) | packet[s + 2]) - 4;
        sectionEnd = Math.Min(sectionEnd, PacketSize);
        int programInfo = ((packet[s + 10] & 0x0F) << 8) | packet[s + 11];
        for (int e = s + 12 + programInfo; e + 5 <= sectionEnd;)
        {
            int streamType = packet[e];
            int pid = ((packet[e + 1] & 0x1F) << 8) | packet[e + 2];
            int infoLength = ((packet[e + 3] & 0x0F) << 8) | packet[e + 4];
            if (IsVideoStreamType(streamType))
                return pid;
            e += 5 + infoLength;
        }
        return null;
    }

    /// <summary>MPEG-1/2 video, MPEG-4 part 2, H.264, HEVC.</summary>
    static bool IsVideoStreamType(int type) => type is 0x01 or 0x02 or 0x10 or 0x1B or 0x24;

    /// <summary>PTS of the PES header that starts in this packet, or null if it has none.</summary>
    static long? ReadPts(ReadOnlySpan<byte> packet, int payloadStart)
    {
        int p = payloadStart;
        if (p + 14 > PacketSize || packet[p] != 0 || packet[p + 1] != 0 || packet[p + 2] != 1)
            return null;
        if ((packet[p + 7] & 0x80) == 0)
            return null;
        var b = packet.Slice(p + 9, 5);
        return ((long)(b[0] >> 1) & 0x7) << 30
            | (long)b[1] << 22
            | (long)(b[2] >> 1) << 15
            | (long)b[3] << 7
            | (long)(b[4] >> 1);
    }

    sealed class Gop
    {
        public Gop(long pts) => Pts = pts;

        public readonly long Pts;
        public byte[] Data = new byte[64 * PacketSize];
        public int Length;

        /// <summary>Bytes up to the last video PES start: the frames that are complete.</summary>
        public int CompleteLength;

        public void Add(ReadOnlySpan<byte> packet)
        {
            if (Length + PacketSize > Data.Length)
                Array.Resize(ref Data, Data.Length * 2);
            packet.CopyTo(Data.AsSpan(Length));
            Length += PacketSize;
        }
    }
}
