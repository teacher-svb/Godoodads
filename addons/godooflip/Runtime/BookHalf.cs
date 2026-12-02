using Godot;
using Godoodads.Flip.Core;

namespace Godoodads.Flip;

/// <summary>
/// One half of the book as a pile (brief godooflip §4.1 Thickness, §4.3), drawn bottom up: its cover
/// board with the board's edge below it, the content sheets' edges, the top page, and on a closed book the
/// other cover's board on top. Heights lift things up the screen; every edge shows as a band below its layer.
/// </summary>
public partial class BookHalf : Control
{
    private readonly CoverFace _board = new() { Name = "Board" };
    private readonly StackEdge _boardEdge = new() { Name = "BoardEdge", Lines = false };
    private readonly StackEdge _sheetEdge = new() { Name = "SheetEdge" };
    private readonly TextureRect _page = new()
    {
        Name = "Page",
        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
        StretchMode = TextureRect.StretchModeEnum.Scale,
        MouseFilter = MouseFilterEnum.Ignore,
    };
    // The sheets' edges and the top page, clipped to where paper may show (cut at the board's edge when
    // the spine strip does not show).
    private readonly Control _paper = new() { Name = "Paper", ClipContents = true, MouseFilter = MouseFilterEnum.Ignore };
    private readonly StackEdge _topEdge = new() { Name = "TopBoardEdge", Lines = false };
    private readonly CoverFace _top = new() { Name = "TopBoard" };

    public BookHalf()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        foreach (var part in new Control[] { _board, _boardEdge, _paper, _topEdge, _top })
            AddChild(part);
        _paper.AddChild(_sheetEdge);
        _paper.AddChild(_page);
    }

    /// <summary>The rect of the page on top, for tests; empty when the top face is a cover.</summary>
    public Rect2 PageRect => _page.Visible ? new Rect2(_paper.Position + _page.Position, _page.Size) : new Rect2();

    /// <summary>Where paper may show on this half, for tests.</summary>
    public Rect2 PaperClip => new(_paper.Position, _paper.Size);

    /// <summary>The rect of the top cover board, for tests; empty when there is none.</summary>
    public Rect2 TopBoardRect => _top.Visible ? new Rect2(_top.Position, _top.Size) : new Rect2();

    /// <summary>The bottom board's rect, for tests; empty when there is none.</summary>
    public Rect2 BoardRect => _board.Visible ? new Rect2(_board.Position, _board.Size) : new Rect2();

    /// <summary>The sheet edges' band, for tests; empty when there are no sheets.</summary>
    public Rect2 SheetEdgeRect => _sheetEdge.Visible ? new Rect2(_paper.Position + _sheetEdge.Position, _sheetEdge.Size) : new Rect2();

    /// <summary>
    /// Lays the half out. <paramref name="heights"/> gives the snapped tops of the board, the sheets and the
    /// top board; <paramref name="page"/> is the slot texture shown on top when the pile has sheets. Paper
    /// is cut <paramref name="inset"/> from the middle: the board's edge when the spine strip is not there
    /// to fill the gap (a closed book, a cover turning).
    /// </summary>
    public void Lay(BookLayout layout, bool right, Pile pile, (float Board, float Sheets, float Top) heights,
        Texture2D page, CoverFace.Look board, CoverFace.Look top, FlipBookStyle style, float inset = 0f)
    {
        _paper.Position = new Vector2(right ? layout.SpineX + inset : 0f, 0f);
        _paper.Size = new Vector2(right ? layout.Size.X - layout.SpineX - inset : layout.SpineX - inset, layout.Size.Y);
        bool hasBoard = pile.Boards >= 1;
        bool hasSheets = pile.Sheets > 0;
        bool hasTop = pile.Boards >= 2;

        // Bottom board, inside up: its face shows round the sheets (the overhang), or whole with no sheets.
        Place(_board, layout.Cover(right, heights.Board), hasBoard);
        _board.Show(board);
        PlaceEdge(_boardEdge, layout.Cover(right, heights.Board), heights.Board, hasBoard && heights.Board > 0);
        _boardEdge.SetColours(style.CoverEdgeColour, style.CoverEdgeColour);

        // The sheets: their edges below the top page.
        var pageRect = layout.Page(right, heights.Sheets);
        pageRect.Position -= _paper.Position; // in the clip's space
        PlaceEdge(_sheetEdge, pageRect, heights.Sheets - heights.Board, hasSheets && heights.Sheets > heights.Board);
        _sheetEdge.SetColours(style.StackEdgeColour, style.StackLineColour);
        Place(_page, pageRect, hasSheets && !hasTop); // under a closed cover it cannot show
        _page.Texture = page;

        // A closed book: the other cover on top, outside up.
        Place(_top, layout.Cover(right, heights.Top), hasTop);
        _top.Show(top);
        PlaceEdge(_topEdge, layout.Cover(right, heights.Top), heights.Top - heights.Sheets, hasTop && heights.Top > heights.Sheets);
        _topEdge.SetColours(style.CoverEdgeColour, style.CoverEdgeColour);
    }

    private static void Place(Control part, Rect2 rect, bool visible)
    {
        part.Visible = visible;
        part.Position = rect.Position;
        part.Size = rect.Size;
    }

    /// <summary>The edge of a layer lying in <paramref name="rect"/>: a band under it, <paramref name="thickness"/> tall.</summary>
    private static void PlaceEdge(Control edge, Rect2 rect, float thickness, bool visible)
    {
        edge.Visible = visible;
        edge.Position = new Vector2(rect.Position.X, rect.End.Y);
        edge.Size = new Vector2(rect.Size.X, Mathf.Max(thickness, 0f));
    }
}

/// <summary>A cover side: its texture stretched over it, or the cover colour (§4.3).</summary>
public partial class CoverFace : Control
{
    /// <summary>What a cover side shows: a texture, else a colour.</summary>
    public readonly record struct Look(Texture2D Texture, Color Colour);

    private Look _look;

    public CoverFace()
    {
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public Look Current => _look;

    public void Show(Look look)
    {
        if (look == _look)
            return;
        _look = look;
        QueueRedraw();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationResized)
            QueueRedraw();
    }

    public override void _Draw()
    {
        var rect = new Rect2(Vector2.Zero, Size);
        if (_look.Texture != null)
            DrawTextureRect(_look.Texture, rect, tile: false);
        else
            DrawRect(rect, _look.Colour);
    }
}
