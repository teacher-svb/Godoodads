using System;
using Godot;
using Godoodads.Flip.Core;

namespace Godoodads.Flip;

/// <summary>
/// A book that turns curled pages (brief godooflip §2). It is a <see cref="Control"/>, so it sits in the
/// game's own UI: the left page fills its left half and the right page its right half. It never reads
/// input, never adds a camera, and keeps working while the tree is paused: <see cref="Node.ProcessMode"/>
/// defaults to Always.
/// <para>
/// Give it pages with <see cref="PageList"/> in the inspector or <see cref="Pages"/> in code, then call
/// <see cref="Next"/>, <see cref="Previous"/>, <see cref="GoToPage"/>, <see cref="Open"/> or
/// <see cref="Close"/>. Calls during a turn are queued (§4.4). In the editor it draws a placeholder.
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

    private FlipBookStyle _style;
    private FlipBookPageList _pageList;
    private IFlipBookPages _pages;
    private int _startSpread = Spreads.FirstOpen;

    // Built at run time only (not in the editor).
    private PageCache _cache;
    private TurnQueue _queue;
    private PageSlot _leftSlot, _rightSlot, _frontSlot, _backSlot;
    private TextureRect _left, _right;
    private TurningPage _turning;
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
            _style = value;
            Rebuild();
        }
    }

    /// <summary>Content pages from a resource. Ignored while <see cref="Pages"/> is set from code.</summary>
    [Export]
    public FlipBookPageList PageList
    {
        get => _pageList;
        set
        {
            _pageList = value;
            Rebuild();
        }
    }

    /// <summary>The spread the book opens on: 0 is the closed front cover, 1 the first open spread.</summary>
    [Export(PropertyHint.Range, "0,1000,1")]
    public int StartSpread
    {
        get => _startSpread;
        set => _startSpread = Math.Max(0, value);
    }

    /// <summary>Content pages from code. Setting it rebuilds the book on the same spread where possible.</summary>
    public IFlipBookPages Pages
    {
        get => _pages ?? _pageList;
        set
        {
            _pages = value;
            Rebuild();
        }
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

    public Spreads Spreads => _queue?.Spreads ?? new Spreads(Pages?.PageCount ?? 0);

    /// <summary>The spread the book rests on, or turns from.</summary>
    public int CurrentSpread => _queue?.Current ?? Math.Clamp(_startSpread, 0, Spreads.ClosedBack);

    public bool IsTurning => _queue?.Active != null;

    public bool IsOpen => !Spreads.IsClosed(CurrentSpread);

    private readonly FlipBookStyle _defaultStyle = new();

    private FlipBookStyle EffectiveStyle => _style ?? _defaultStyle;

    private Vector2 PageSize => new(Size.X / 2, Size.Y);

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

    private bool Call(Func<TurnQueue, bool> call)
    {
        if (!_built)
            return false;
        bool accepted = call(_queue);
        StartNextTurn();
        return accepted;
    }

    // ---- Building ---------------------------------------------------------------------------

    public override void _Ready()
    {
        if (Engine.IsEditorHint())
            return;
        Build();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationResized)
        {
            QueueRedraw();
            if (_built)
                Layout();
        }
    }

    public override void _ExitTree()
    {
        _tween?.Kill();
        _tween = null;
    }

    private void Build()
    {
        _cache = new PageCache();
        _leftSlot = AddSlot("LeftSlot");
        _rightSlot = AddSlot("RightSlot");
        _frontSlot = AddSlot("TurningFrontSlot");
        _backSlot = AddSlot("TurningBackSlot");
        _left = AddPage("LeftPage", _leftSlot);
        _right = AddPage("RightPage", _rightSlot);
        _turning = new TurningPage { Name = "TurningPage", Visible = false, ZIndex = 1 };
        _turning.SetFaces(_frontSlot.GetTexture(), _backSlot.GetTexture());
        AddChild(_turning, @internal: InternalMode.Back);
        _built = true;
        QueueRedraw(); // drop the placeholder
        Rebuild();
    }

    private PageSlot AddSlot(string name)
    {
        var slot = new PageSlot { Name = name };
        AddChild(slot, @internal: InternalMode.Back);
        return slot;
    }

    private TextureRect AddPage(string name, PageSlot slot)
    {
        var page = new TextureRect
        {
            Name = name,
            Texture = slot.GetTexture(),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        AddChild(page, @internal: InternalMode.Back);
        return page;
    }

    /// <summary>Starts over with the current source and style, on the same spread where it still exists.</summary>
    private void Rebuild()
    {
        if (!_built)
            return;
        _tween?.Kill();
        _tween = null;
        var spreads = new Spreads(Pages?.PageCount ?? 0);
        int spread = Math.Clamp(_queue?.Current ?? _startSpread, Spreads.ClosedFront, spreads.ClosedBack);
        _queue = new TurnQueue(spreads, spread);
        foreach (var slot in Slots())
            slot.Detach();
        _cache.Reset(Pages, EffectiveStyle);
        var style = EffectiveStyle;
        _turning.Build(Math.Max(style.GridColumns, 1), Math.Max(style.GridRows, 1));
        Layout();
        Rest();
    }

    private void Layout()
    {
        var page = PageSize;
        _left.Position = Vector2.Zero;
        _left.Size = page;
        _right.Position = new Vector2(page.X, 0);
        _right.Size = page;
        _turning.Position = new Vector2(page.X, 0);
        _turning.PageSize = page;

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
        _frontSlot.Active = false;
        _backSlot.Active = false;
        _frontSlot.Detach();
        _backSlot.Detach();
        ShowFace(_leftSlot, spreads.Left(spread));
        ShowFace(_rightSlot, spreads.Right(spread));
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
        _turning.SetShape(spreads.IsCoverSheet(turn.Sheet) ? TurnShape.Rigid(style.Lift) : style.Shape);
        _turning.Direction = turn.Direction;
        _turning.Progress = 0f;
        _turning.Visible = true;
    }

    private void ShowFace(PageSlot slot, Face face)
    {
        if (slot.Face == face && slot.Content == _cache.Get(face))
        {
            slot.Active = true;
            return;
        }
        bool paper = PageCache.OnPaper(face);
        var style = EffectiveStyle;
        slot.SetPaper(paper ? style.PaperTexture : null, paper ? style.PaperColour : Colors.Transparent);
        slot.Show(face, _cache.Get(face));
        slot.Active = true;
    }

    private PageSlot[] Slots() => new[] { _leftSlot, _rightSlot, _frontSlot, _backSlot };

    // ---- Turning ----------------------------------------------------------------------------

    private void StartNextTurn()
    {
        if (_queue.StartNext() is not { } turn)
            return;
        EmitSignal(SignalName.TurnStarted, turn.From, turn.To);
        if (turn.Instant)
        {
            FinishTurn();
            return;
        }
        ShowTurn(turn);
        var style = EffectiveStyle;
        float duration = style.TurnDuration / (turn.Hurried ? Math.Max(style.HurrySpeed, 1f) : 1f);
        _tween = CreateTween();
        _tween.TweenMethod(Callable.From<float>(p => _turning.Progress = p), 0f, 1f, duration)
            .SetTrans(Tween.TransitionType.Sine)
            .SetEase(Tween.EaseType.InOut);
        _tween.TweenCallback(Callable.From(FinishTurn));
    }

    private void FinishTurn()
    {
        _tween = null;
        _queue.Finish();
        Rest();
        EmitSignal(SignalName.TurnFinished, _queue.Current);
        StartNextTurn();
    }

    // ---- Editor placeholder -----------------------------------------------------------------

    public override void _ValidateProperty(Godot.Collections.Dictionary property)
    {
        if (property["name"].AsStringName() == PropertyName.StoredProcessMode)
            property["usage"] = (int)PropertyUsageFlags.Storage;
    }

    public override void _Draw()
    {
        if (_built)
            return;
        var rect = new Rect2(Vector2.Zero, Size);
        DrawRect(rect, PaperColour);
        DrawRect(rect, SpineColour, filled: false, width: 2);
        float spineX = Size.X / 2;
        DrawLine(new Vector2(spineX, 0), new Vector2(spineX, Size.Y), SpineColour, 2);
    }
}
