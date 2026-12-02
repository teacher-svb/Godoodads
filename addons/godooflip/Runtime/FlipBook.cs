using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Godoodads.Flip.Core;

namespace Godoodads.Flip;

/// <summary>
/// A book that turns curled pages (brief godooflip §2). It is a <see cref="Control"/>, so it sits in the
/// game's own UI: the left page fills its left half and the right page its right half. It reads no input
/// unless <see cref="NextAction"/>, <see cref="PreviousAction"/> or <see cref="CloseAction"/> is set (it
/// then marks those actions' presses handled), never adds a camera, and keeps working while the tree is
/// paused: <see cref="Node.ProcessMode"/> defaults to Always.
/// <para>
/// Its child Controls are the content pages, 1 to N in tree order (§4.1). Call <see cref="Next"/>,
/// <see cref="Previous"/>, <see cref="GoToPage"/>, <see cref="Open"/> or <see cref="Close"/>. Calls
/// during a turn are queued (§4.4).
/// </para>
/// <para>
/// At run time the book moves its pages under a hidden internal holder and into its page slots while
/// they show, so a page's node path changes: keep references to pages rather than paths. A Control added
/// to the book at run time becomes the last page. In the editor it draws a placeholder and shows only the
/// page selected in the Scene tree, at its place on the open book.
/// </para>
/// </summary>
[Tool]
[GlobalClass]
[Icon("res://addons/godooflip/Editor/flip_book.svg")]
public partial class FlipBook : Control
{
    private static readonly Color PaperColour = new(0.93f, 0.9f, 0.82f);
    private static readonly Color SpineColour = new(0.45f, 0.3f, 0.2f);

    [Signal]
    public delegate void TurnStartedEventHandler(int fromSpread, int toSpread);

    [Signal]
    public delegate void TurnFinishedEventHandler(int spread);

    /// <summary>A turn landed on an open spread from a closed one (§4.4).</summary>
    [Signal]
    public delegate void OpenedEventHandler();

    /// <summary>A turn landed on a closed spread: on the front cover, or on the back when <c>toFront</c> is false (§4.4).</summary>
    [Signal]
    public delegate void ClosedEventHandler(bool toFront);

    /// <summary>The close input action was pressed (§4.4). The book runs its close animation; it never frees itself.</summary>
    [Signal]
    public delegate void CloseRequestedEventHandler();

    private FlipBookStyle _style;
    private int _startSpread = Spreads.FirstOpen;

    // Built at run time only (not in the editor).
    private PageCache _cache;
    private Control _holder;
    private bool _adoptQueued;
    private TurnQueue _queue;
    private PageSlot _leftSlot, _rightSlot, _frontSlot, _backSlot;
    private Control _root; // everything drawn; slides sideways to centre a closed book (§4.3)
    private BookHalf _leftHalf, _rightHalf;
    private CoverFace _spine;
    private StackEdge _spineEdge;
    private Pile _pileLeft, _pileRight; // what lies on each half right now
    private bool _turningCover;
    private float _offsetFrom, _offsetTo; // the slide at the turn's start and end (equal at rest)
    private bool _spineSwing; // a cover turning: the spine strip runs from the lying board to its hinge
    private float _spineHingeFrom, _spineHingeTo, _spineFixed; // x in the book, for _spineSwing
    private float _progress;               // the turn's eased progress, 0 at rest
    private StackEdge _liftFrom, _liftTo;  // the turning sheet's own edge where it lifts off and lands
    private ImageTexture _coverColourTexture;
    private Color _coverColourTextureColour;
    private TurningPage _turning;
    private AudioStreamPlayer _sound;
    private Tween _tween;
    private bool _built;

    public FlipBook()
    {
        // Keep turning while the tree is paused (§4.4).
        ProcessMode = ProcessModeEnum.Always;
    }

    /// <summary>A floor for containers; Custom Minimum Size adds to it (a constructor must not set that, see CONVENTIONS).</summary>
    public override Vector2 _GetMinimumSize() => new(64, 40);

    [Export]
    public FlipBookStyle Style
    {
        get => _style;
        set
        {
#if TOOLS
            EditorWatchStyle(_style, value);
#endif
            _style = value;
            Rebuild();
#if TOOLS
            if (Engine.IsEditorHint() && IsInsideTree())
                ApplyEditorView();
#endif
        }
    }

    private StringName _nextAction = new(""), _previousAction = new(""), _closeAction = new("");

    /// <summary>Input action that turns to the next spread. Empty: none. With no action set the book reads no input (§4.4).</summary>
    [ExportGroup("Input")]
    [Export]
    public StringName NextAction
    {
        get => _nextAction;
        set
        {
            _nextAction = value ?? new StringName("");
            UpdateInputProcessing();
        }
    }

    /// <summary>Input action that turns to the previous spread. Empty: none.</summary>
    [Export]
    public StringName PreviousAction
    {
        get => _previousAction;
        set
        {
            _previousAction = value ?? new StringName("");
            UpdateInputProcessing();
        }
    }

    /// <summary>Input action that emits <see cref="CloseRequested"/> and closes the book to the front. Empty: none.</summary>
    [Export]
    public StringName CloseAction
    {
        get => _closeAction;
        set
        {
            _closeAction = value ?? new StringName("");
            UpdateInputProcessing();
        }
    }

    /// <summary>The spread the book opens on: 0 is the closed front cover, 1 the first open spread.</summary>
    [ExportGroup("")]
    [Export(PropertyHint.Range, "0,1000,1")]
    public int StartSpread
    {
        get => _startSpread;
        set => _startSpread = Math.Max(0, value);
    }

    /// <summary>
    /// <see cref="Node.ProcessMode"/> + 1, stored in scenes and hidden from the inspector. A scene skips
    /// process_mode when it equals the engine's default, Inherit, and the constructor would then turn it
    /// back into Always on load. Godot takes this property's default as 0 (it cannot evaluate a getter),
    /// and the value is never 0, so it is always saved, and it reads ProcessMode live, so it cannot go
    /// stale when code sets ProcessMode.
    /// </summary>
    [Export]
    private int StoredProcessMode
    {
        get => (int)ProcessMode + 1;
        set
        {
            if (value > 0)
                ProcessMode = (ProcessModeEnum)(value - 1);
        }
    }

    public Spreads Spreads => _queue?.Spreads ?? new Spreads(PageCount);

    /// <summary>The number of content pages, N.</summary>
    public int PageCount => _built ? _cache.PageCount : PageChildren().Count;

    /// <summary>Content page <paramref name="page"/> (1 to N), or null.</summary>
    public Control GetPage(int page)
    {
        if (_built)
            return _cache.Get(Face.Content(page));
        var pages = PageChildren();
        return page >= 1 && page <= pages.Count ? pages[page - 1] : null;
    }

    /// <summary>
    /// Takes <paramref name="page"/> out of the book without freeing it; the caller owns it then. The book
    /// stays on its spread where that still exists. Use this rather than freeing a page that may show.
    /// </summary>
    public bool RemovePage(Control page)
    {
        if (!_built)
        {
            if (page == null || page.GetParent() != this)
                return false;
            RemoveChild(page);
            return true;
        }
        if (!_cache.Remove(page))
            return false;
        Rebuild();
        return true;
    }

    /// <summary>The spread the book rests on, or turns from.</summary>
    public int CurrentSpread => _queue?.Current ?? Math.Clamp(_startSpread, 0, Spreads.ClosedBack);

    public bool IsTurning => _queue?.Active != null;

    public bool IsOpen => !Spreads.IsClosed(CurrentSpread);

    private readonly FlipBookStyle _defaultStyle = new();

    private FlipBookStyle EffectiveStyle => _style ?? _defaultStyle;

    /// <summary>
    /// <paramref name="length"/> snapped to whole screen pixels: a page at a fractional offset or height would
    /// blur its text (§6.3 wants pages pixel-identical at 1:1).
    /// </summary>
    private float Snap(float length)
    {
        float scale = IsInsideTree() ? Math.Abs(GetGlobalTransformWithCanvas().Scale.Y) : 1f;
        if (scale <= 0f)
            scale = 1f;
        return MathF.Round(Math.Max(length, 0f) * scale) / scale;
    }

    /// <summary>The height of a pile on screen: boards × cover thickness + sheets × sheet thickness, snapped.</summary>
    private float PileHeight(Pile pile)
    {
        var style = EffectiveStyle;
        return Snap(pile.Height(Math.Max(style.CoverThickness, 0f), Math.Max(style.SheetThickness, 0f)));
    }

    /// <summary>The tops of a pile's bottom board, its sheets and its top board (§4.1 Thickness).</summary>
    private (float Board, float Sheets, float Top) PileHeights(Pile pile)
    {
        int board = Math.Min(pile.Boards, 1);
        return (PileHeight(new Pile(board, 0)), PileHeight(new Pile(board, pile.Sheets)), PileHeight(pile));
    }

    /// <summary>Where the parts go for a book of <paramref name="pageCount"/> pages, with room for the closed book's pile.</summary>
    private BookLayout Geometry(int pageCount) =>
        new(Size, Snap(EffectiveStyle.CoverOverhang), PileHeight(new PageStack(new Spreads(pageCount)).Tallest),
            2 * Snap(EffectiveStyle.SpineWidth / 2)); // even, so each board sits a whole pixel count off the middle

    // ---- Calls (§4.4) -----------------------------------------------------------------------

    /// <summary>Turns to the next spread. Opens a closed front cover; never closes the book.</summary>
    public bool Next() => Call(q => q.Next());

    /// <summary>Turns to the previous spread. Opens a closed back cover; never closes the book.</summary>
    public bool Previous() => Call(q => q.Previous());

    public bool Open() => Call(q => q.Open());

    public bool Close(bool toFront = true) => Call(q => q.Close(toFront));

    /// <summary>Goes to the spread that shows content page <paramref name="page"/> (1-based, clamped).</summary>
    public bool GoToPage(int page, bool animated = true)
    {
        var spreads = Spreads;
        if (spreads.PageCount == 0)
            return false;
        int spread = spreads.SpreadOfPage(Math.Clamp(page, 1, spreads.PageCount));
        return GoToSpread(spread, animated);
    }

    public bool GoToSpread(int spread, bool animated = true) => Call(q => q.GoTo(spread, animated));

    /// <summary>Redraws content page <paramref name="page"/> once, wherever it shows. Call after changing it.</summary>
    public void RefreshPage(int page)
    {
        foreach (var slot in Slots())
            if (slot?.Face == Face.Content(page))
                slot.Refresh();
    }

    // ---- Input (§4.4): off unless an action is set ------------------------------------------

    private static bool IsSet(StringName action) => action != null && !action.IsEmpty;

    private void UpdateInputProcessing() =>
        SetProcessUnhandledInput(!Engine.IsEditorHint() && (IsSet(_nextAction) || IsSet(_previousAction) || IsSet(_closeAction)));

    private static bool Pressed(InputEvent e, StringName action) =>
        IsSet(action) && InputMap.HasAction(action) && e.IsActionPressed(action, allowEcho: false);

    public override void _UnhandledInput(InputEvent e)
    {
        if (!IsVisibleInTree() || e.IsEcho())
            return;
        if (Pressed(e, _nextAction))
            Next();
        else if (Pressed(e, _previousAction))
            Previous();
        else if (Pressed(e, _closeAction))
        {
            EmitSignal(SignalName.CloseRequested);
            Close(toFront: true);
        }
        else
            return;
        GetViewport().SetInputAsHandled();
    }

    private bool Call(Func<TurnQueue, bool> call)
    {
        if (!_built)
            return false;
        bool accepted = call(_queue);
        StartNextTurn();
        return accepted;
    }

    // ---- Building ---------------------------------------------------------------------------

    public override void _EnterTree()
    {
        var entered = new Callable(this, MethodName.OnChildEnteredTree);
        if (!IsConnected(Node.SignalName.ChildEnteredTree, entered))
            Connect(Node.SignalName.ChildEnteredTree, entered);
#if TOOLS
        EditorEnterTree();
#endif
    }

    public override void _Ready()
    {
        UpdateInputProcessing(); // Godot turns unhandled input on before _Ready because it is overridden
        if (Engine.IsEditorHint())
        {
#if TOOLS
            ApplyEditorView();
#endif
            return;
        }
        Build();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationResized)
        {
            QueueRedraw();
            if (_built)
                Layout();
#if TOOLS
            else if (Engine.IsEditorHint())
                ApplyEditorView();
#endif
        }
    }

    public override void _ExitTree()
    {
        // The turn's tween is bound to the book: it halts while the book is out of the tree and goes on
        // when it comes back, so a book parked mid-turn (in a closed panel, or as a page of another book)
        // still lands. It is killed with the book.
#if TOOLS
        EditorExitTree();
#endif
    }

    /// <summary>The book's own child Controls: its content pages before <see cref="Build"/> moves them.</summary>
    private List<Control> PageChildren() => GetChildren(includeInternal: false).OfType<Control>().ToList();

    private void OnChildEnteredTree(Node node)
    {
#if TOOLS
        if (Engine.IsEditorHint())
        {
            if (node is Control page && node.GetParent() == this)
                ApplyEditorView();
            return;
        }
#endif
        // Adopt Controls added at run time once the caller is done adding them.
        if (!_built || _adoptQueued)
            return;
        _adoptQueued = true;
        CallDeferred(MethodName.AdoptChildren);
    }

    private void AdoptChildren()
    {
        _adoptQueued = false;
        var added = PageChildren();
        if (added.Count > 0)
            Rebuild(_cache.Pages.Concat(added).ToList());
    }

    private void Build()
    {
        _holder = new Control { Name = "Pages", Visible = false, MouseFilter = MouseFilterEnum.Ignore };
        AddChild(_holder, @internal: InternalMode.Back);
        _cache = new PageCache(_holder);
        _leftSlot = AddSlot("LeftSlot");
        _rightSlot = AddSlot("RightSlot");
        _frontSlot = AddSlot("TurningFrontSlot");
        _backSlot = AddSlot("TurningBackSlot");
        _root = new Control { Name = "Book", MouseFilter = MouseFilterEnum.Ignore };
        AddChild(_root, @internal: InternalMode.Back);
        // The spine lies between the boards, under the pages that meet over it (§4.3).
        _spine = new CoverFace { Name = "Spine" };
        _spineEdge = new StackEdge { Name = "SpineEdge", Lines = false };
        _root.AddChild(_spine);
        _root.AddChild(_spineEdge);
        // The turning sheet's own edge band: the mesh has no thickness, so its band stays where it lifted
        // off and fades in where it lands, instead of popping at both ends of the turn.
        _liftFrom = new StackEdge { Name = "LiftFromEdge", Visible = false };
        _liftTo = new StackEdge { Name = "LiftToEdge", Visible = false };
        _leftHalf = new BookHalf { Name = "LeftHalf" };
        _rightHalf = new BookHalf { Name = "RightHalf" };
        _root.AddChild(_leftHalf);
        _root.AddChild(_rightHalf);
        _root.AddChild(_liftFrom);
        _root.AddChild(_liftTo);
        _turning = new TurningPage { Name = "TurningPage", Visible = false, ZIndex = 1 };
        _root.AddChild(_turning);
        // Plays while the tree is paused (§4.4). A polyphonic stream, so a new turn's sound does not cut off
        // the last one (setting a player's Stream stops all its voices).
        _sound = new AudioStreamPlayer
        {
            Name = "Sound",
            ProcessMode = ProcessModeEnum.Always,
            Stream = new AudioStreamPolyphonic { Polyphony = SoundVoices },
        };
        AddChild(_sound, @internal: InternalMode.Back);
        _built = true;
        QueueRedraw(); // drop the placeholder
        Rebuild(PageChildren());
    }

    private PageSlot AddSlot(string name)
    {
        var slot = new PageSlot { Name = name };
        AddChild(slot, @internal: InternalMode.Back);
        return slot;
    }

    /// <summary>The book's halves, for tests.</summary>
    internal BookHalf LeftHalf => _leftHalf;
    internal BookHalf RightHalf => _rightHalf;

    /// <summary>The spine strip, for tests; empty when it does not show.</summary>
    internal Rect2 SpineRect => _spine != null && _spine.Visible ? new Rect2(_spine.Position, _spine.Size) : new Rect2();

    /// <summary>The page in the air, for tests.</summary>
    internal TurningPage Turning => _turning;

    /// <summary>The turning sheet's edge band where it lifted off and where it lands, for tests; empty when hidden.</summary>
    internal Rect2 LiftFromRect => _liftFrom.Visible ? new Rect2(_liftFrom.Position, _liftFrom.Size) : new Rect2();
    internal Rect2 LiftToRect => _liftTo.Visible ? new Rect2(_liftTo.Position, _liftTo.Size) : new Rect2();

    /// <summary>How far the book is slid sideways right now (§4.3), for tests.</summary>
    internal float Offset => _root?.Position.X ?? 0f;

    /// <summary>Starts over with the current pages and style, on the same spread where it still exists.</summary>
    private void Rebuild()
    {
        if (_built)
            Rebuild(_cache.Pages.ToList());
    }

    /// <summary>
    /// Starts over with <paramref name="pages"/>, on the same spread where it still exists. A turn in
    /// progress lands at once on its target (with <see cref="TurnFinished"/>); waiting calls are dropped.
    /// </summary>
    private void Rebuild(List<Control> pages)
    {
        if (!_built)
            return;
        _tween?.Kill();
        _tween = null;
        var landing = _queue?.Active;
        int? landed = landing?.To;
        var style = EffectiveStyle;
        _cache.Reset(pages); // parks the pages first: detaching them would clear their owner
        foreach (var slot in Slots())
            slot.Detach();
        var spreads = new Spreads(_cache.PageCount);
        int spread = Math.Clamp(landed ?? _queue?.Current ?? _startSpread, Spreads.ClosedFront, spreads.ClosedBack);
        _queue = new TurnQueue(spreads, spread);
        _turning.Build(Math.Max(style.GridColumns, 1), Math.Max(style.GridRows, 1));
        Rest(); // lays the book out on its stacks
        if (landing is { } turn)
            Landed(turn.From, _queue.Current);
    }

    private void Layout()
    {
        var style = EffectiveStyle;
        var book = Geometry(_cache.PageCount);
        var page = book.PageSize;
        _root.Size = Size;
        // The spine, between the boards, while both halves have one (open, or a page turning).
        float board = PileHeight(new Pile(1, 0));
        var strip = book.SpineStrip(board);
        bool spine = _pileLeft.Boards >= 1 && _pileRight.Boards >= 1 && book.Spine > 0;
        // Each half is a pile: board, sheets, top page, and the other cover on a closed book (§4.1, §4.3).
        // Without the spine strip, the paper is cut at the board's edge instead of reaching the middle.
        float inset = spine ? 0f : book.HalfSpine;
        _leftHalf.Lay(book, right: false, _pileLeft, PileHeights(_pileLeft), _leftSlot.GetTexture(),
            style.CoverLook(FaceKind.FrontCoverInside), style.CoverLook(FaceKind.BackCoverOutside), style, inset);
        _rightHalf.Lay(book, right: true, _pileRight, PileHeights(_pileRight), _rightSlot.GetTexture(),
            style.CoverLook(FaceKind.BackCoverInside), style.CoverLook(FaceKind.FrontCoverOutside), style, inset);
        _spine.Visible = spine;
        _spine.Position = strip.Position;
        _spine.Size = strip.Size;
        _spine.Show(style.SpineLook);
        _spineEdge.Visible = spine && board > 0;
        _spineEdge.Position = new Vector2(strip.Position.X, strip.End.Y);
        _spineEdge.Size = new Vector2(strip.Size.X, board);
        _spineEdge.SetColours(style.CoverEdgeColour, style.CoverEdgeColour);
        // A cover turns on its own edge of the strip, so its hinge crosses the strip (§4.3). While it turns,
        // only one half has a board: the strip shows from that board's edge to the hinge, else the book is
        // see-through there. ApplyProgress follows the hinge.
        _spineSwing = !spine && _turningCover && book.Spine > 0 && _queue.Active is { Instant: false }
            && (_pileLeft.Boards >= 1 || _pileRight.Boards >= 1);
        if (_spineSwing)
        {
            float side = _queue.Active.Value.Direction == TurnDirection.Forward ? 1f : -1f;
            _spineHingeFrom = book.SpineX + side * book.HalfSpine;
            _spineHingeTo = book.SpineX - side * book.HalfSpine;
            _spineFixed = book.SpineX + (_pileRight.Boards >= 1 ? book.HalfSpine : -book.HalfSpine);
        }
        // The turning sheet at the book's base, against the spine; the shader lifts it onto the piles.
        _turning.Position = new Vector2(book.SpineX, _turningCover ? book.CoverTop : book.PageTop);
        _turning.PageSize = _turningCover ? book.CoverSize : page;
        LayTurnExtras(book, style);

        // Render at the page's size on screen, so text stays sharp on a scaled book (§6.3).
        var scale = GetGlobalTransformWithCanvas().Scale.Abs();
        var layout = (Vector2I)page.Round();
        var pixels = (Vector2I)(page * scale).Round();
        foreach (var slot in Slots())
            slot.SetPageSize(layout, pixels);
    }

    // ---- Showing pages ----------------------------------------------------------------------

    /// <summary>The book at rest on <see cref="CurrentSpread"/>: two pages, no turning page.</summary>
    private void Rest()
    {
        var spreads = _queue.Spreads;
        int spread = _queue.Current;
        _turning.Visible = false;
        _turningCover = false;
        _progress = 0f;
        (_pileLeft, _pileRight) = new PageStack(spreads).Piles(spread);
        Layout();
        ShowFace(_leftSlot, spreads.Left(spread));
        ShowFace(_rightSlot, spreads.Right(spread));
        ClearSlot(_frontSlot);
        ClearSlot(_backSlot);
        _cache.Keep(new[] { spreads.Left(spread), spreads.Right(spread) });
    }

    /// <summary>The book during <paramref name="turn"/>: the sheet in the air, the pages it uncovers below.</summary>
    private void ShowTurn(Turn turn)
    {
        var spreads = _queue.Spreads;
        var (front, back) = spreads.Sheet(turn.Sheet);
        var (under, over) = spreads.Under(turn.Sheet);
        // Take the sheet's faces off the resting slots first: a Control shows in one slot at a time.
        ShowFace(_frontSlot, front);
        ShowFace(_backSlot, back);
        ShowFace(_leftSlot, under);
        ShowFace(_rightSlot, over);
        _frontSlot.Active = true;
        _backSlot.Active = true;
        _cache.Keep(new[] { front, back, under, over });

        var style = EffectiveStyle;
        var stack = new PageStack(spreads);
        (_pileLeft, _pileRight) = stack.Under(turn.Sheet);
        _turningCover = spreads.IsCoverSheet(turn.Sheet);
        _progress = 0f;
        Layout();
        var (start, end) = stack.TurnPiles(turn);
        _turning.SetStacks(PileHeight(start), PileHeight(end), PileHeight(_pileLeft), PileHeight(_pileRight));
        // Covers are drawn from the style at cover size; pages come from their slots (§4.3).
        if (_turningCover)
            _turning.SetFaces(CoverTexture(front.Kind), CoverTexture(back.Kind));
        else
            _turning.SetFaces(_frontSlot.GetTexture(), _backSlot.GetTexture());
        var book = Geometry(_cache.PageCount);
        // A cover turns on its own edge of the spine: from one side of the strip to the other.
        float hinge = _turningCover ? book.HalfSpine : 0f;
        float side = turn.Direction == TurnDirection.Forward ? 1f : -1f;
        _turning.SetHinge(side * hinge, -side * hinge);
        _turning.SetShape(_turningCover ? TurnShape.Rigid(style.Lift) : style.Shape);
        _turning.SetShading(style.SpineShadow, style.SpineShadowWidth, style.CurlShading, style.LightAngle);
        _turning.SetCastShadow(style.CastShadowColour, style.CastShadowOffset);
        _turning.SetShadowExtent(_pileLeft == Pile.Empty ? 0f : -1f, _pileRight == Pile.Empty ? 0f : 1f);
        _turning.Direction = turn.Direction;
        _turning.Progress = 0f;
        _turning.Visible = true;
    }

    /// <summary>
    /// What depends on the turn and on the size, so a resize mid-turn keeps it right: the slide's ends
    /// (§4.3: a closed book is centred on its cover, snapped to whole pixels at rest) and the turning
    /// sheet's own edge band where it lifts off and where it lands.
    /// </summary>
    private void LayTurnExtras(BookLayout book, FlipBookStyle style)
    {
        var spreads = _queue.Spreads;
        _liftFrom.Visible = _liftTo.Visible = false;
        if (_queue.Active is not { Instant: false } turn)
        {
            _offsetFrom = _offsetTo = SnapSigned(book.Offset(spreads, _queue.Current));
            ApplyProgress();
            return;
        }
        _offsetFrom = SnapSigned(book.Offset(spreads, turn.From));
        _offsetTo = SnapSigned(book.Offset(spreads, turn.To));
        var (start, end) = new PageStack(spreads).TurnPiles(turn);
        bool startRight = turn.Direction == TurnDirection.Forward;
        LayLiftBand(_liftFrom, book, style, startRight, start);
        LayLiftBand(_liftTo, book, style, !startRight, end);
        ApplyProgress();
    }

    /// <summary>The turning sheet's band on one side: under its rect at the top of <paramref name="pile"/>, as thick as the sheet.</summary>
    private void LayLiftBand(StackEdge band, BookLayout book, FlipBookStyle style, bool right, Pile pile)
    {
        float top = PileHeight(pile);
        float below = PileHeight(right ? _pileRight : _pileLeft);
        var rect = _turningCover ? book.Cover(right, top) : book.Page(right, top);
        band.Position = new Vector2(rect.Position.X, rect.End.Y);
        band.Size = new Vector2(rect.Size.X, Math.Max(top - below, 0f));
        band.Lines = !_turningCover;
        if (_turningCover)
            band.SetColours(style.CoverEdgeColour, style.CoverEdgeColour);
        else
            band.SetColours(style.StackEdgeColour, style.StackLineColour);
    }

    /// <summary>Applies <see cref="_progress"/>: the slide, and the lift bands fading out as the sheet lifts and in as it lands.</summary>
    private void ApplyProgress()
    {
        _root.Position = new Vector2(Mathf.Lerp(_offsetFrom, _offsetTo, _progress), 0);
        bool turning = _queue?.Active is { Instant: false };
        float from = Mathf.Clamp(1f - 4f * _progress, 0f, 1f), to = Mathf.Clamp(4f * _progress - 3f, 0f, 1f);
        _liftFrom.Visible = turning && from > 0f && _liftFrom.Size.Y > 0f;
        _liftTo.Visible = turning && to > 0f && _liftTo.Size.Y > 0f;
        _liftFrom.Modulate = new Color(1, 1, 1, from);
        _liftTo.Modulate = new Color(1, 1, 1, to);
        if (_spineSwing && turning)
        {
            // A rigid cover's hinge moves linearly with progress (flip_bend.gdshaderinc hinge_x, straight curl).
            float hinge = Mathf.Lerp(_spineHingeFrom, _spineHingeTo, _progress);
            float left = Math.Min(hinge, _spineFixed), width = Math.Abs(hinge - _spineFixed);
            _spine.Visible = width > 0f;
            _spine.Position = new Vector2(left, _spine.Position.Y);
            _spine.Size = new Vector2(width, _spine.Size.Y);
            _spineEdge.Visible = _spine.Visible && _spineEdge.Size.Y > 0f;
            _spineEdge.Position = new Vector2(left, _spineEdge.Position.Y);
            _spineEdge.Size = new Vector2(width, _spineEdge.Size.Y);
        }
    }

    /// <summary><see cref="Snap"/> for a signed length.</summary>
    private float SnapSigned(float length) => Math.Sign(length) * Snap(Math.Abs(length));

    private void ShowFace(PageSlot slot, Face face)
    {
        if (slot.Face == face && slot.Content == _cache.Get(face))
        {
            slot.Active = true;
            return;
        }
        bool paper = PageCache.OnPaper(face);
        var style = EffectiveStyle;
        var content = _cache.Get(face);
        if (slot.Content is { } old && old != content)
            _cache.Release(old); // a page goes back to the holder, keeping its owner
        slot.SetPaper(paper ? style.PaperTexture : null, paper ? style.PaperColour : Colors.Transparent);
        slot.Show(face, content);
        slot.Active = true;
    }

    /// <summary>Empties a slot and stops it rendering; a page in it goes back to the holder.</summary>
    private void ClearSlot(PageSlot slot)
    {
        if (slot.Content is { } old)
            _cache.Release(old);
        slot.Detach();
        slot.Active = false;
    }

    private PageSlot[] Slots() => new[] { _leftSlot, _rightSlot, _frontSlot, _backSlot };

    /// <summary>A cover side as a texture for the turning mesh: its own, or a texture of the cover colour.</summary>
    private Texture2D CoverTexture(FaceKind side)
    {
        var look = EffectiveStyle.CoverLook(side);
        if (look.Texture != null)
            return look.Texture;
        if (_coverColourTexture == null || _coverColourTextureColour != look.Colour)
        {
            var image = Image.CreateEmpty(1, 1, false, Image.Format.Rgba8);
            image.Fill(look.Colour);
            _coverColourTexture = ImageTexture.CreateFromImage(image);
            _coverColourTextureColour = look.Colour;
        }
        return _coverColourTexture;
    }

    // ---- Turning ----------------------------------------------------------------------------

    private void StartNextTurn()
    {
        if (_queue.StartNext() is not { } turn)
            return;
        EmitSignal(SignalName.TurnStarted, turn.From, turn.To);
        PlaySound(TurnSounds.For(turn, _queue.Spreads));
        if (turn.Instant)
        {
            FinishTurn();
            return;
        }
        ShowTurn(turn);
        var style = EffectiveStyle;
        float duration = style.TurnDuration / (turn.Hurried ? Math.Max(style.HurrySpeed, 1f) : 1f);
        _tween = CreateTween();
        float fps = style.TurnFramesPerSecond;
        // Linear time; Core eases it, in steps when the style sets a framerate.
        _tween.TweenMethod(Callable.From<float>(t =>
        {
            _progress = TurnTiming.Progress(t, duration, fps);
            _turning.Progress = _progress;
            ApplyProgress();
        }), 0f, 1f, duration);
        _tween.TweenCallback(Callable.From(FinishTurn));
    }

    private const int SoundVoices = 4;

    /// <summary>The last sound started and its voice id on <see cref="SoundPlayback"/> (for tests).</summary>
    internal TurnSound LastSound { get; private set; }
    internal long LastSoundVoice { get; private set; } = AudioStreamPlaybackPolyphonic.InvalidId;
    internal AudioStreamPlaybackPolyphonic SoundPlayback => _sound?.GetStreamPlayback() as AudioStreamPlaybackPolyphonic;

    private void PlaySound(TurnSound sound)
    {
        var stream = EffectiveStyle.Stream(sound);
        if (stream == null || !_sound.IsInsideTree())
            return;
        var bus = EffectiveStyle.SoundBus ?? "Master";
        _sound.Bus = bus;
        if (!_sound.Playing)
            _sound.Play(); // the polyphonic stream; voices start on its playback
        if (SoundPlayback is not { } playback)
            return;
        LastSound = sound;
        LastSoundVoice = playback.PlayStream(stream, bus: bus);
    }

    private void FinishTurn()
    {
        _tween = null;
        int from = _queue.Active?.From ?? _queue.Current;
        _queue.Finish();
        Rest();
        Landed(from, _queue.Current);
        StartNextTurn();
    }

    /// <summary>Signals a landing: <see cref="TurnFinished"/>, and <see cref="Opened"/> or <see cref="Closed"/> when it opened or closed the book.</summary>
    private void Landed(int from, int to)
    {
        EmitSignal(SignalName.TurnFinished, to);
        var spreads = _queue.Spreads;
        bool wasClosed = spreads.IsValid(from) && spreads.IsClosed(from);
        bool isClosed = spreads.IsClosed(to);
        if (wasClosed && !isClosed)
            EmitSignal(SignalName.Opened);
        else if (!wasClosed && isClosed)
            EmitSignal(SignalName.Closed, to == Spreads.ClosedFront);
    }

    // ---- Editor placeholder -----------------------------------------------------------------

    public override void _ValidateProperty(Godot.Collections.Dictionary property)
    {
        if (property["name"].AsStringName() == PropertyName.StoredProcessMode)
            property["usage"] = (int)PropertyUsageFlags.Storage;
    }

#if TOOLS
    // ---- Editor view: only the selected page shows, like a TabContainer's tabs ---------------

    private Control _editorPage;

    private void EditorEnterTree()
    {
        if (!Engine.IsEditorHint())
            return;
        var selection = EditorInterface.Singleton.GetSelection();
        var changed = new Callable(this, MethodName.OnEditorSelectionChanged);
        if (!selection.IsConnected(EditorSelection.SignalName.SelectionChanged, changed))
            selection.Connect(EditorSelection.SignalName.SelectionChanged, changed);
        var exiting = new Callable(this, MethodName.OnEditorChildExiting);
        if (!IsConnected(Node.SignalName.ChildExitingTree, exiting))
            Connect(Node.SignalName.ChildExitingTree, exiting);
        EditorWatchStyle(null, _style);
    }

    /// <summary>A removed page changes the page count, and so the stack reserve: lay out once it is gone.</summary>
    private void OnEditorChildExiting(Node node) => CallDeferred(MethodName.ApplyEditorView);

    /// <summary>The page rect depends on the style's sheet thickness: follow its edits in the editor.</summary>
    private void EditorWatchStyle(FlipBookStyle previous, FlipBookStyle next)
    {
        if (!Engine.IsEditorHint())
            return;
        var changed = new Callable(this, MethodName.ApplyEditorView);
        if (previous != null && previous.IsConnected(Resource.SignalName.Changed, changed))
            previous.Disconnect(Resource.SignalName.Changed, changed);
        if (next != null && !next.IsConnected(Resource.SignalName.Changed, changed))
            next.Connect(Resource.SignalName.Changed, changed);
    }

    private void EditorExitTree()
    {
        if (!Engine.IsEditorHint())
            return;
        EditorWatchStyle(_style, null);
        var selection = EditorInterface.Singleton.GetSelection();
        var changed = new Callable(this, MethodName.OnEditorSelectionChanged);
        if (selection.IsConnected(EditorSelection.SignalName.SelectionChanged, changed))
            selection.Disconnect(EditorSelection.SignalName.SelectionChanged, changed);
    }

    /// <summary>Shows the page that holds the selected node; keeps the last one when the selection is elsewhere.</summary>
    private void OnEditorSelectionChanged()
    {
        foreach (var node in EditorInterface.Singleton.GetSelection().GetSelectedNodes())
        {
            for (Node n = node; n != null; n = n.GetParent())
            {
                if (n.GetParent() == this && n is Control page)
                {
                    if (page != _editorPage)
                    {
                        _editorPage = page;
                        ApplyEditorView();
                    }
                    return;
                }
            }
        }
    }

    /// <summary>Hides every page but the selected one, which fills its half of the open book (odd pages right).</summary>
    private void ApplyEditorView()
    {
        if (!IsInsideTree())
            return;
        var pages = PageChildren();
        var book = Geometry(pages.Count);
        float board = PileHeight(new Pile(1, 0)); // a page lying on its cover board: its run-time rect, on a thin stack
        for (int i = 0; i < pages.Count; i++)
        {
            bool shown = pages[i] == _editorPage;
            if (pages[i].Visible != shown)
                pages[i].Visible = shown;
            if (!shown)
                continue;
            bool right = (i + 1) % 2 == 1; // page 1 is the first right-hand page
            var rect = book.Page(right, board);
            pages[i].Position = rect.Position;
            pages[i].Size = rect.Size;
        }
        QueueRedraw();
    }
#endif

    public override void _Draw()
    {
        if (_built)
            return;
        // Placeholder: the open book on bare boards, so its size can be laid out (§5).
        var style = EffectiveStyle;
        var book = Geometry(PageChildren().Count);
        float board = PileHeight(new Pile(1, 0));
        foreach (bool right in new[] { false, true })
        {
            DrawRect(book.Cover(right, board), style.CoverColour);
            DrawRect(book.Page(right, board), PaperColour);
        }
        DrawLine(new Vector2(book.SpineX, 0), new Vector2(book.SpineX, Size.Y), SpineColour, 2);
    }
}
