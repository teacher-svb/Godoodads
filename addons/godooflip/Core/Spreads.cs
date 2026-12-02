using System;

namespace Godoodads.Flip.Core;

public enum FaceKind
{
    /// <summary>Nothing: the empty side next to a closed book.</summary>
    None,
    FrontCoverOutside,
    FrontCoverInside,
    Page,
    /// <summary>The back of the last page when the page count is odd.</summary>
    Blank,
    BackCoverInside,
    BackCoverOutside,
}

/// <summary>One side of a sheet: a cover side, a content page (1-based <see cref="Page"/>), a blank or nothing.</summary>
public readonly record struct Face(FaceKind Kind, int Page = 0)
{
    public static Face None => new(FaceKind.None);
    public static Face Blank => new(FaceKind.Blank);
    public static Face Content(int page) => new(FaceKind.Page, page);

    public bool IsCover => Kind is FaceKind.FrontCoverOutside or FaceKind.FrontCoverInside
        or FaceKind.BackCoverInside or FaceKind.BackCoverOutside;

    public override string ToString() => Kind == FaceKind.Page ? $"Page {Page}" : Kind.ToString();
}

/// <summary>
/// What a book of <see cref="PageCount"/> content pages shows (brief godooflip §4.1). Spread 0 is the
/// closed front cover. Spread 1 shows the inside front cover and page 1; spread j shows pages 2j − 2
/// and 2j − 1. The last open spread has the inside back cover on the right, and page N or (for odd N)
/// a blank on the left. The spread after it is the closed back cover.
/// </summary>
public sealed class Spreads
{
    public Spreads(int pageCount)
    {
        if (pageCount < 0)
            throw new ArgumentOutOfRangeException(nameof(pageCount), "A book cannot have a negative page count.");
        PageCount = pageCount;
    }

    public int PageCount { get; }

    /// <summary>The first open spread: inside front cover and page 1.</summary>
    public const int FirstOpen = 1;

    /// <summary>The last open spread: ⌈N/2⌉ + 1.</summary>
    public int LastOpen => (PageCount + 1) / 2 + 1;

    public const int ClosedFront = 0;

    public int ClosedBack => LastOpen + 1;

    /// <summary>All spreads, closed ones included.</summary>
    public int Count => ClosedBack + 1;

    public bool IsValid(int spread) => spread >= ClosedFront && spread <= ClosedBack;

    public bool IsClosed(int spread) => spread == ClosedFront || spread == ClosedBack;

    public Face Left(int spread)
    {
        Check(spread);
        if (spread == ClosedFront)
            return Face.None;
        if (spread == ClosedBack)
            return new Face(FaceKind.BackCoverOutside);
        if (spread == FirstOpen)
            return new Face(FaceKind.FrontCoverInside);
        int page = 2 * spread - 2;
        return page <= PageCount ? Face.Content(page) : Face.Blank;
    }

    public Face Right(int spread)
    {
        Check(spread);
        if (spread == ClosedFront)
            return new Face(FaceKind.FrontCoverOutside);
        if (spread == ClosedBack)
            return Face.None;
        if (spread == LastOpen)
            return new Face(FaceKind.BackCoverInside);
        return Face.Content(2 * spread - 1);
    }

    /// <summary>
    /// The sheet between spread <paramref name="from"/> and the next one: its front is the right side of
    /// <paramref name="from"/>, its back the left side of the next spread.
    /// </summary>
    public (Face Front, Face Back) Sheet(int from)
    {
        CheckSheet(from);
        return (Right(from), Left(from + 1));
    }

    /// <summary>True when the sheet after <paramref name="from"/> is a cover, which turns rigid.</summary>
    public bool IsCoverSheet(int from)
    {
        CheckSheet(from);
        return from == ClosedFront || from == LastOpen;
    }

    /// <summary>
    /// What shows under the sheet after <paramref name="from"/> while it turns, either way: the left side
    /// of <paramref name="from"/> and the right side of the next spread.
    /// </summary>
    public (Face Left, Face Right) Under(int from)
    {
        CheckSheet(from);
        return (Left(from), Right(from + 1));
    }

    /// <summary>The open spread that shows content page <paramref name="page"/> (1-based).</summary>
    public int SpreadOfPage(int page)
    {
        if (page < 1 || page > PageCount)
            throw new ArgumentOutOfRangeException(nameof(page), $"Page {page} is not in a book of {PageCount} pages.");
        return page / 2 + 1;
    }

    private void Check(int spread)
    {
        if (!IsValid(spread))
            throw new ArgumentOutOfRangeException(nameof(spread), $"Spread {spread} is not in a book with {Count} spreads.");
    }

    private void CheckSheet(int from)
    {
        if (from < ClosedFront || from >= ClosedBack)
            throw new ArgumentOutOfRangeException(nameof(from), $"No sheet follows spread {from} in a book with {Count} spreads.");
    }
}
