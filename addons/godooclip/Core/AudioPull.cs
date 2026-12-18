using System;
using Godot;

namespace Godoodads.Clip.Core;

/// <summary>
/// Moves what an <c>AudioEffectCapture</c> holds into a <see cref="PcmRing"/>, in the mixer's order
/// (brief godooclip §4.3). The capture effect keeps the oldest frames once its buffer is full and discards
/// every later mix, so after a freeze the buffered frames come <em>before</em> the discarded ones: buffered
/// frames are appended first, then the discards as silence. The discard counter is read after draining;
/// once the buffer is empty, a mix that runs meanwhile is pushed, not discarded, so the order holds.
/// </summary>
public sealed class AudioPull
{
    readonly Func<int> _available;
    readonly Func<int, Vector2[]> _getBuffer;
    readonly Func<long> _discarded;
    long _discardedSeen;

    /// <param name="available">The effect's <c>GetFramesAvailable</c>.</param>
    /// <param name="getBuffer">The effect's <c>GetBuffer</c>.</param>
    /// <param name="discarded">The effect's <c>GetDiscardedFrames</c>, a running count.</param>
    public AudioPull(Func<int> available, Func<int, Vector2[]> getBuffer, Func<long> discarded)
    {
        _available = available;
        _getBuffer = getBuffer;
        _discarded = discarded;
        _discardedSeen = discarded();
    }

    /// <summary>Appends the buffered frames, then the newly discarded ones as silence. Returns the frames added.</summary>
    public long Drain(PcmRing ring)
    {
        long added = 0;
        int available = _available();
        if (available > 0)
        {
            var frames = _getBuffer(available);
            ring.Append(frames);
            added += frames.Length;
        }
        long discarded = _discarded();
        if (discarded > _discardedSeen)
        {
            ring.AppendSilence(discarded - _discardedSeen);
            added += discarded - _discardedSeen;
        }
        // A counter that went back (an effect re-created by the engine) starts over from its new value.
        _discardedSeen = discarded;
        return added;
    }
}
