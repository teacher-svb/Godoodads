using System;

namespace Godoodads.Flip.Core;

/// <summary>
/// The book's thickness (brief godooflip §4.1): how many content sheets lie under each half on a spread,
/// and where a turning sheet lies before and after its turn. Heights here are in sheets; the runtime
/// multiplies them by the style's sheet thickness. Covers are not counted.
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

    /// <summary>
    /// The stacks under the sheet after spread <paramref name="from"/> while it turns, either way: the left
    /// stack of <paramref name="from"/> and the right stack of the next spread (the sheet itself is in the
    /// air). Matches <see cref="Spreads.Under"/>.
    /// </summary>
    public (int Left, int Right) Under(int from)
    {
        Spreads.Sheet(from); // checks the sheet exists
        return (Left(from), Right(from + 1));
    }

    /// <summary>
    /// The height the sheet after spread <paramref name="from"/> lies at, as the top of its stack: on the
    /// right before a forward turn (the right stack of <paramref name="from"/>, itself included) and on the
    /// left after it (the left stack of the next spread). A cover lies on all the content sheets or on none.
    /// </summary>
    public (int Right, int Left) SheetHeights(int from)
    {
        Spreads.Sheet(from);
        return (Right(from), Left(from + 1));
    }

    /// <summary>Where the turning sheet starts and lands for <paramref name="turn"/>, in sheets.</summary>
    public (int Start, int End) TurnHeights(Turn turn)
    {
        var (right, left) = SheetHeights(turn.Sheet);
        return turn.Direction == TurnDirection.Forward ? (right, left) : (left, right);
    }

    private void Check(int spread)
    {
        if (!Spreads.IsValid(spread))
            throw new ArgumentOutOfRangeException(nameof(spread), $"Spread {spread} is not in a book with {Spreads.Count} spreads.");
    }
}
