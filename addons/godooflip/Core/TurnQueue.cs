using System;
using System.Collections.Generic;

namespace Godoodads.Flip.Core;

/// <summary>
/// One turn from spread <see cref="From"/> to the next or previous spread <see cref="To"/>, or an
/// instant jump. A hurried turn runs faster because more turns follow it.
/// </summary>
public readonly record struct Turn(int From, int To, bool Hurried, bool Instant)
{
    public TurnDirection Direction => To > From ? TurnDirection.Forward : TurnDirection.Backward;

    /// <summary>The spread before the sheet that turns (see <see cref="Spreads.Sheet"/>).</summary>
    public int Sheet => Math.Min(From, To);
}

/// <summary>
/// Calls to turn pages, queued so fast clicking never skips or breaks a page (brief godooflip §4.4).
/// The runtime calls <see cref="StartNext"/> when idle and <see cref="Finish"/> when a turn lands.
/// Commands resolve against the spread the book is on when their turn comes, not when they were made.
/// <para>
/// Next and Previous stay within the open spreads: Next on the closed front cover opens the book, and
/// Previous on the closed back cover opens it at the end, but neither closes it. Only Close does.
/// </para>
/// </summary>
public sealed class TurnQueue
{
    public const int DefaultCapacity = 3;

    private enum Kind { Next, Previous, Open, Target }

    private readonly record struct Command(Kind Kind, int Target, bool Animated);

    private readonly List<Command> _pending = new();

    public TurnQueue(Spreads spreads, int startSpread = Spreads.ClosedFront, int capacity = DefaultCapacity)
    {
        Spreads = spreads ?? throw new ArgumentNullException(nameof(spreads));
        if (!spreads.IsValid(startSpread))
            throw new ArgumentOutOfRangeException(nameof(startSpread));
        if (capacity < 1)
            throw new ArgumentOutOfRangeException(nameof(capacity), "The queue must hold at least one call.");
        Current = startSpread;
        Capacity = capacity;
    }

    public Spreads Spreads { get; }

    /// <summary>The spread the book rests on, or turns from while <see cref="Active"/> is set.</summary>
    public int Current { get; private set; }

    /// <summary>The turn in progress, if any.</summary>
    public Turn? Active { get; private set; }

    public int Capacity { get; }

    /// <summary>Calls waiting for their turn.</summary>
    public int Pending => _pending.Count;

    public bool Next() => Enqueue(new Command(Kind.Next, 0, true));

    public bool Previous() => Enqueue(new Command(Kind.Previous, 0, true));

    /// <summary>Opens a closed book: at the first open spread from the front, at the last from the back.</summary>
    public bool Open() => Enqueue(new Command(Kind.Open, 0, true));

    /// <summary>Turns to the closed front or back cover, page by page.</summary>
    public bool Close(bool toFront, bool animated = true) =>
        Enqueue(new Command(Kind.Target, toFront ? Spreads.ClosedFront : Spreads.ClosedBack, animated));

    /// <summary>
    /// Goes to <paramref name="spread"/> (clamped to the book): page by page, or as one instant jump
    /// when <paramref name="animated"/> is false.
    /// </summary>
    public bool GoTo(int spread, bool animated) =>
        Enqueue(new Command(Kind.Target, Math.Clamp(spread, Spreads.ClosedFront, Spreads.ClosedBack), animated));

    /// <summary>Drops every waiting call. A turn in progress still lands.</summary>
    public void Clear() => _pending.Clear();

    /// <summary>
    /// When idle, starts the turn for the first waiting call and returns it. Calls with nothing to do
    /// (Next on the last open spread) are dropped. Returns null when busy or nothing is waiting.
    /// </summary>
    public Turn? StartNext()
    {
        if (Active != null)
            return null;
        while (_pending.Count > 0)
        {
            var command = _pending[0];
            int target = Resolve(command);
            if (target == Current)
            {
                _pending.RemoveAt(0);
                continue;
            }
            if (!command.Animated)
            {
                _pending.RemoveAt(0);
                Active = new Turn(Current, target, Hurried: false, Instant: true);
                return Active;
            }
            int to = Current + Math.Sign(target - Current);
            if (to == target)
                _pending.RemoveAt(0);
            else
                _pending[0] = command with { Kind = Kind.Target, Target = target };
            Active = new Turn(Current, to, Hurried: MoreFollow(to), Instant: false);
            return Active;
        }
        return null;
    }

    /// <summary>Lands the active turn: the book now rests on its target spread.</summary>
    public void Finish()
    {
        if (Active is not { } turn)
            throw new InvalidOperationException("No turn is in progress.");
        Current = turn.To;
        Active = null;
    }

    private bool Enqueue(Command command)
    {
        if (_pending.Count >= Capacity)
            return false;
        _pending.Add(command);
        return true;
    }

    /// <summary>
    /// True when a waiting call will still move the book after it reaches <paramref name="spread"/>.
    /// Calls that will do nothing (Next on the last open spread) are skipped, as StartNext drops them.
    /// </summary>
    private bool MoreFollow(int spread)
    {
        foreach (var command in _pending)
        {
            if (Resolve(command, spread) != spread)
                return true;
        }
        return false;
    }

    /// <summary>The spread a call leads to from <see cref="Current"/>; Current itself means nothing to do.</summary>
    private int Resolve(Command command) => Resolve(command, Current);

    private int Resolve(Command command, int current)
    {
        int front = Spreads.ClosedFront, back = Spreads.ClosedBack;
        int first = Spreads.FirstOpen, last = Spreads.LastOpen;
        return command.Kind switch
        {
            Kind.Next => current == front ? first : current >= last ? current : current + 1,
            Kind.Previous => current == back ? last : current <= first ? current : current - 1,
            Kind.Open => current == front ? first : current == back ? last : current,
            _ => command.Target,
        };
    }
}
