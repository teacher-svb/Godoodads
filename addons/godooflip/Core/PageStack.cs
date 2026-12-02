using System;

namespace Godoodads.Flip.Core;

/// <summary>A pile of layers on one half of the book: cover boards and content sheets.</summary>
public readonly record struct Pile(int Boards, int Sheets)
{
    public static readonly Pile Empty = new(0, 0);

    /// <summary>The pile's height: boards × board thickness + sheets × sheet thickness.</summary>
    public float Height(float board, float sheet) => Boards * board + Sheets * sheet;
}

/// <summary>
/// The book's thickness (brief godooflip §4.1 Thickness, §4.3): what lies on each half of a spread, and
/// where a turning sheet lies before and after its turn.
/// <para>
/// Each half is a pile. On an open spread: that side's cover board (inside up) and the content sheets
/// turned to it. Closed on the front: nothing on the left; on the right the back board, every sheet and
/// the front board on top. Closed on the back: the mirror. The runtime turns piles into heights with the
/// style's board and sheet thickness.
/// </para>
/// </summary>
public sealed class PageStack
{
    public PageStack(Spreads spreads) => Spreads = spreads;

    public Spreads Spreads { get; }

    /// <summary>Content sheets in the book: ⌈N/2⌉.</summary>
    public int Sheets => Spreads.LastOpen - Spreads.FirstOpen;

    /// <summary>Content sheets turned to the left on <paramref name="spread"/>; none on the closed front cover, all on the closed back.</summary>
    public int Left(int spread)
    {
        Check(spread);
        return Math.Clamp(spread - Spreads.FirstOpen, 0, Sheets);
    }

    /// <summary>Content sheets still on the right on <paramref name="spread"/>.</summary>
    public int Right(int spread) => Sheets - Left(spread);

    /// <summary>The piles on both halves of <paramref name="spread"/>.</summary>
    public (Pile Left, Pile Right) Piles(int spread)
    {
        Check(spread);
        if (spread == Spreads.ClosedFront)
            return (Pile.Empty, new Pile(2, Sheets));
        if (spread == Spreads.ClosedBack)
            return (new Pile(2, Sheets), Pile.Empty);
        return (new Pile(1, Left(spread)), new Pile(1, Right(spread)));
    }

    /// <summary>
    /// The piles under the sheet after spread <paramref name="from"/> while it turns, either way: the left
    /// pile of <paramref name="from"/> and the right pile of the next spread (the sheet itself is in the
    /// air). Matches <see cref="Spreads.Under"/>.
    /// </summary>
    public (Pile Left, Pile Right) Under(int from)
    {
        Spreads.Sheet(from); // checks the sheet exists
        return (Piles(from).Left, Piles(from + 1).Right);
    }

    /// <summary>
    /// The piles the sheet after spread <paramref name="from"/> tops, itself included: on the right before a
    /// forward turn (the right pile of <paramref name="from"/>) and on the left after it (the left pile of
    /// the next spread). The front cover tops the closed book's full pile and lands on nothing but itself;
    /// the back cover the mirror.
    /// </summary>
    public (Pile Right, Pile Left) SheetPiles(int from)
    {
        Spreads.Sheet(from);
        return (Piles(from).Right, Piles(from + 1).Left);
    }

    /// <summary>The piles the turning sheet tops when <paramref name="turn"/> starts and when it lands.</summary>
    public (Pile Start, Pile End) TurnPiles(Turn turn)
    {
        var (right, left) = SheetPiles(turn.Sheet);
        return turn.Direction == TurnDirection.Forward ? (right, left) : (left, right);
    }

    /// <summary>The tallest pile on any spread, so the book can reserve room for it: the closed book.</summary>
    public Pile Tallest => new(2, Sheets);

    private void Check(int spread)
    {
        if (!Spreads.IsValid(spread))
            throw new ArgumentOutOfRangeException(nameof(spread), $"Spread {spread} is not in a book with {Spreads.Count} spreads.");
    }
}
