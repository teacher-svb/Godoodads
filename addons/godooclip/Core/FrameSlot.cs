namespace Godoodads.Clip.Core;

/// <summary>
/// Holds the newest captured frame for the writer thread (brief godooclip §4.2): frames that arrive faster
/// than they are sent replace the waiting one, never queue. Thread-safe.
/// </summary>
public sealed class FrameSlot<T> where T : class
{
    readonly object _gate = new();
    T _frame;
    long _replaced;

    /// <summary>Waiting frames that a newer one replaced before the writer took them.</summary>
    public long Replaced { get { lock (_gate) return _replaced; } }

    public void Put(T frame)
    {
        lock (_gate)
        {
            if (_frame != null) _replaced++;
            _frame = frame;
        }
    }

    /// <summary>Takes the waiting frame, or returns null when none came since the last take.</summary>
    public T Take()
    {
        lock (_gate)
        {
            var frame = _frame;
            _frame = null;
            return frame;
        }
    }
}
