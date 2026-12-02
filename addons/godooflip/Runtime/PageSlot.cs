using Godot;
using Godoodads.Flip.Core;

namespace Godoodads.Flip;

/// <summary>
/// One of the book's four page slots (brief godooflip §4.1): an off-screen <see cref="SubViewport"/> that
/// draws one page, on paper, into a texture. It renders only when needed:
/// <list type="bullet">
/// <item>inactive (the turning slots between turns): never;</item>
/// <item>active: for <see cref="SettleFrames"/> frames after its content, paper or size changed, or after
/// <see cref="Refresh"/>, then not at all. A page that was just attached or changed needs a frame or two
/// to lay out (text shaping, containers), so a single render can catch it half drawn;</item>
/// <item>active with a live page (a Control in the group <see cref="LiveGroup"/>): every frame.</item>
/// </list>
/// The book owns the page Controls: the slot attaches and detaches them but never frees them, so a page
/// keeps its state as it moves between slots and the book's holder.
/// </summary>
public partial class PageSlot : SubViewport
{
    /// <summary>Put a page Control in this group to have it redrawn every frame while it shows.</summary>
    public const string LiveGroup = "godooflip_live";

    private readonly ColorRect _paperColour = new() { MouseFilter = Control.MouseFilterEnum.Ignore };
    private readonly TextureRect _paperTexture = new()
    {
        MouseFilter = Control.MouseFilterEnum.Ignore,
        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
        StretchMode = TextureRect.StretchModeEnum.Scale,
    };
    /// <summary>Frames a slot keeps rendering after a change, so the page's layout can settle.</summary>
    public const int SettleFrames = 3;

    private Control _content;
    private bool _active;
    private int _settle = SettleFrames;

    public PageSlot()
    {
        Disable3D = true;
        TransparentBg = true;
        GuiDisableInput = true; // pages get no input in v1 (§9)
        RenderTargetClearMode = ClearMode.Always;
        RenderTargetUpdateMode = UpdateMode.Disabled;
        ProcessMode = ProcessModeEnum.Always; // counts settle frames while the tree is paused
        AddChild(_paperColour);
        AddChild(_paperTexture);
        SetPaper(null, Colors.Transparent);
        Fit();
    }

    /// <summary>The face this slot shows, for <c>FlipBook.RefreshPage</c>.</summary>
    public Face Face { get; private set; } = Face.None;

    /// <summary>The page shown, or null; a page that moved to another slot no longer counts.</summary>
    public Control Content => Holds(_content) ? _content : null;

    /// <summary>True when the slot shows on screen and may render.</summary>
    public bool Active
    {
        get => _active;
        set
        {
            _active = value;
            Apply();
        }
    }

    /// <summary>True when the content redraws every frame while the slot is active.</summary>
    public bool IsLive => Holds(_content) && _content.IsInGroup(LiveGroup);

    /// <summary>Paper drawn behind the page: a texture over a colour. Covers use none (null, transparent).</summary>
    public void SetPaper(Texture2D texture, Color colour)
    {
        _paperTexture.Texture = texture;
        _paperTexture.Visible = texture != null;
        _paperColour.Color = colour;
        _paperColour.Visible = colour.A > 0;
        Refresh();
    }

    /// <summary>
    /// Shows <paramref name="content"/> (null for an empty slot) and returns the Control it showed before,
    /// detached. Take a page off the slot (move it elsewhere) before this: detaching clears its scene owner.
    /// </summary>
    public Control Show(Face face, Control content)
    {
        var previous = content != null && Holds(_content) && _content == content ? null : Detach();
        Face = face;
        _content = content;
        if (content != null && content.GetParent() != this)
        {
            // Reparent keeps the page's scene owner and unique names; a remove and add would clear them.
            if (content.GetParent() == null)
                AddChild(content);
            else
                content.Reparent(this, keepGlobalTransform: false);
            content.Visible = true; // the editor hides pages it does not show (FlipBook's editor view)
            FitContent();
        }
        if (content != null)
        {
            var refit = new Callable(this, MethodName.OnContentMinimumSizeChanged);
            if (!content.IsConnected(Control.SignalName.MinimumSizeChanged, refit))
                content.Connect(Control.SignalName.MinimumSizeChanged, refit);
        }
        Refresh();
        return previous;
    }

    // Godot grows a Control to its minimum size but never shrinks it back. A page laid out before it has
    // a width (an autowrapping Label asks for a huge height) would stay that tall, so fit it again.
    private void OnContentMinimumSizeChanged()
    {
        if (!Holds(_content) || _content.Size == (Vector2)LayoutSize)
            return;
        FitContent();
        Refresh();
    }

    /// <summary>
    /// Removes the content without freeing it and returns it; null when the slot was empty or its page has
    /// since moved to another slot.
    /// </summary>
    public Control Detach()
    {
        var previous = _content;
        _content = null;
        Face = Face.None;
        if (previous != null && IsInstanceValid(previous))
        {
            var refit = new Callable(this, MethodName.OnContentMinimumSizeChanged);
            if (previous.IsConnected(Control.SignalName.MinimumSizeChanged, refit))
                previous.Disconnect(Control.SignalName.MinimumSizeChanged, refit);
        }
        if (!Holds(previous))
            return null;
        RemoveChild(previous);
        return previous;
    }

    private bool Holds(Control content) => content != null && IsInstanceValid(content) && content.GetParent() == this;

    /// <summary>Sets the page's size, laid out and rendered at the same size.</summary>
    public void SetPageSize(Vector2I size) => SetPageSize(size, size);

    /// <summary>
    /// Lays the page out at <paramref name="pageSize"/> (the book's units) and renders it at
    /// <paramref name="pixels"/>, which should match the page's size on screen for sharp text (§6.3).
    /// </summary>
    public void SetPageSize(Vector2I pageSize, Vector2I pixels)
    {
        pageSize = new Vector2I(Mathf.Max(pageSize.X, 1), Mathf.Max(pageSize.Y, 1));
        pixels = new Vector2I(Mathf.Max(pixels.X, 1), Mathf.Max(pixels.Y, 1));
        if (pixels == Size && pageSize == LayoutSize)
            return;
        Size = pixels;
        bool scaled = pageSize != pixels;
        Size2DOverride = scaled ? pageSize : Vector2I.Zero;
        Size2DOverrideStretch = scaled;
        Fit();
        Refresh();
    }

    /// <summary>The size pages are laid out at.</summary>
    public Vector2I LayoutSize => Size2DOverride == Vector2I.Zero ? Size : Size2DOverride;

    /// <summary>Draws the page again (for <see cref="SettleFrames"/> frames) the next time the slot is active.</summary>
    public void Refresh()
    {
        _settle = SettleFrames;
        Apply();
    }

    /// <summary>True while the slot still owes renders after a change.</summary>
    public bool Settling => _settle > 0;

    public override void _Process(double delta)
    {
        if (!_active || _settle <= 0)
            return;
        // A minimum set before the page entered the tree changes without minimum_size_changed, so fit
        // the page again while its layout settles too.
        if (Holds(_content) && _content.Size != (Vector2)LayoutSize)
            FitContent();
        // This runs before the frame is drawn, so the first call follows the first render.
        _settle--;
        if (_settle == 0)
            Apply();
    }

    private void Apply()
    {
        // Renders owed while inactive stay owed until the slot is active again.
        RenderTargetUpdateMode = _active && (IsLive || _settle > 0) ? UpdateMode.Always : UpdateMode.Disabled;
    }

    private void Fit()
    {
        var size = (Vector2)LayoutSize;
        _paperColour.Size = size;
        _paperTexture.Size = size;
        FitContent();
    }

    private void FitContent()
    {
        if (_content == null)
            return;
        _content.Position = Vector2.Zero;
        _content.Size = LayoutSize;
    }
}
