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
    private TextureRect _left, _right;
    private TurningPage _turning;
    private StackEdge _leftEdge, _rightEdge;
    private int _stackLeft, _stackRight; // content sheets under each half right now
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

    /// <summary>Height reserved above the pages for the thickest stack, so the book never jumps (§4.1 Thickness).</summary>
    private float StackReserve(int pageCount) => StackHeight(new PageStack(new Spreads(pageCount)).Sheets);

    /// <summary>
    /// The height of a stack of <paramref name="sheets"/> content sheets, snapped to whole screen pixels:
    /// a page at a fractional offset or height would blur its text (§6.3 wants pages pixel-identical at 1:1).
    /// </summary>
    private float StackHeight(int sheets)
    {
        float height = sheets * Math.Max(EffectiveStyle.SheetThickness, 0f);
        float scale = IsInsideTree() ? Math.Abs(GetGlobalTransformWithCanvas().Scale.Y) : 1f;
        if (scale <= 0f)
            scale = 1f;
        return MathF.Round(height * scale) / scale;
    }

    private Vector2 PageSize => new(Size.X / 2, Math.Max(Size.Y - StackReserve(_cache?.PageCount ?? PageChildren().Count), 1f));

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
        _left = AddPage("LeftPage", _leftSlot);
        _right = AddPage("RightPage", _rightSlot);
        _leftEdge = new StackEdge { Name = "LeftStackEdge" };
        _rightEdge = new StackEdge { Name = "RightStackEdge" };
        AddChild(_leftEdge, @internal: InternalMode.Back);
        AddChild(_rightEdge, @internal: InternalMode.Back);
        _turning = new TurningPage { Name = "TurningPage", Visible = false, ZIndex = 1 };
        _turning.SetFaces(_frontSlot.GetTexture(), _backSlot.GetTexture());
        AddChild(_turning, @internal: InternalMode.Back);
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
        int? landed = _queue?.Active?.To;
        var style = EffectiveStyle;
        _cache.Reset(pages, style); // parks the pages first: detaching them would clear their owner
        foreach (var slot in Slots())
            slot.Detach();
        var spreads = new Spreads(_cache.PageCount);
        int spread = Math.Clamp(landed ?? _queue?.Current ?? _startSpread, Spreads.ClosedFront, spreads.ClosedBack);
        _queue = new TurnQueue(spreads, spread);
        _turning.Build(Math.Max(style.GridColumns, 1), Math.Max(style.GridRows, 1));
        Rest(); // lays the book out on its stacks
        if (landed != null)
            EmitSignal(SignalName.TurnFinished, _queue.Current);
    }

    private void Layout()
    {
        var page = PageSize;
        var style = EffectiveStyle;
        float reserve = StackReserve(_cache.PageCount);
        // Each half's top page sits higher by its stack; the stack's edges show below it (§4.1 Thickness).
        float left = StackHeight(_stackLeft), right = StackHeight(_stackRight);
        _left.Position = new Vector2(0, reserve - left);
        _left.Size = page;
        _right.Position = new Vector2(page.X, reserve - right);
        _right.Size = page;
        _leftEdge.Position = new Vector2(0, reserve - left + page.Y);
        _leftEdge.Size = new Vector2(page.X, left);
        _rightEdge.Position = new Vector2(page.X, reserve - right + page.Y);
        _rightEdge.Size = new Vector2(page.X, right);
        _leftEdge.Visible = left > 0;
        _rightEdge.Visible = right > 0;
        _leftEdge.SetColours(style.StackEdgeColour, style.StackLineColour);
        _rightEdge.SetColours(style.StackEdgeColour, style.StackLineColour);
        _turning.Position = new Vector2(page.X, reserve); // the book's base; the shader lifts it onto the stacks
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
        var stack = new PageStack(spreads);
        _stackLeft = stack.Left(spread);
        _stackRight = stack.Right(spread);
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
        (_stackLeft, _stackRight) = stack.Under(turn.Sheet);
        Layout();
        var (start, end) = stack.TurnHeights(turn);
        _turning.SetStacks(StackHeight(start), StackHeight(end), StackHeight(_stackLeft), StackHeight(_stackRight));
        _turning.SetShape(spreads.IsCoverSheet(turn.Sheet) ? TurnShape.Rigid(style.Lift) : style.Shape);
        _turning.SetShading(style.SpineShadow, style.SpineShadowWidth, style.CurlShading, style.LightAngle);
        _turning.SetCastShadow(style.CastShadowColour, style.CastShadowOffset);
        _turning.SetShadowExtent(under.Kind == FaceKind.None ? 0f : -1f, over.Kind == FaceKind.None ? 0f : 1f);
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
        _tween.TweenMethod(Callable.From<float>(t => _turning.Progress = TurnTiming.Progress(t, duration, fps)), 0f, 1f, duration);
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
        float reserve = StackReserve(pages.Count);
        var half = new Vector2(Size.X / 2, Math.Max(Size.Y - reserve, 1f)); // the page rect at run time, on a flat stack
        for (int i = 0; i < pages.Count; i++)
        {
            bool shown = pages[i] == _editorPage;
            if (pages[i].Visible != shown)
                pages[i].Visible = shown;
            if (!shown)
                continue;
            bool right = (i + 1) % 2 == 1; // page 1 is the first right-hand page
            pages[i].Position = new Vector2(right ? half.X : 0, reserve);
            pages[i].Size = half;
        }
    }
#endif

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
