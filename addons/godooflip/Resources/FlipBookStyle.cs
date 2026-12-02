using Godot;
using Godoodads.Flip.Core;

namespace Godoodads.Flip;

/// <summary>
/// The look of a <see cref="FlipBook"/>: sizes, curl, shadow, covers and sounds (brief godooflip §5).
/// One style can be shared by several books. M2 adds the settings as their cards need them.
/// </summary>
[Tool]
[GlobalClass]
public partial class FlipBookStyle : Resource
{
    /// <summary>Seconds for one turn at normal speed.</summary>
    [ExportGroup("Turning")]
    [Export(PropertyHint.Range, "0.1,3,0.05,suffix:s")]
    public float TurnDuration { get; set; } = 0.7f;

    /// <summary>How much faster a hurried turn runs: one with more turns waiting behind it (§4.4).</summary>
    [Export(PropertyHint.Range, "1,10,0.1,suffix:×")]
    public float HurrySpeed { get; set; } = 2.5f;

    /// <summary>
    /// Frames per second of the turn's animation: 0 moves the page every frame; above 0 it moves in steps,
    /// like hand-made pixel animation (pair it with a low <see cref="GridColumns"/> / <see cref="GridRows"/>).
    /// A turn takes as long either way.
    /// </summary>
    [Export(PropertyHint.Range, "0,60,1,suffix:fps")]
    public float TurnFramesPerSecond { get; set; }

    /// <summary>Total bend over the page's width halfway through a turn, in radians (§4.2). Covers stay rigid.</summary>
    [Export(PropertyHint.Range, "0,3,0.05,suffix:rad")]
    public float PeakBend { get; set; } = TurnShape.Default.PeakBend;

    /// <summary>How far behind the trailing corner starts, as a share of the turn.</summary>
    [Export(PropertyHint.Range, "0,0.9,0.05")]
    public float RowDelay { get; set; } = TurnShape.Default.RowDelay;

    [Export]
    public CurlMode Curl { get; set; } = TurnShape.Default.Curl;

    /// <summary>How far the page's height above the book lifts it on screen.</summary>
    [Export(PropertyHint.Range, "0,0.5,0.01")]
    public float Lift { get; set; } = TurnShape.Default.Lift;

    /// <summary>Cells across and down the turning page; more give a smoother curl.</summary>
    [Export(PropertyHint.Range, "2,64,1")]
    public int GridColumns { get; set; } = PageGrid.DefaultColumns;

    [Export(PropertyHint.Range, "2,64,1")]
    public int GridRows { get; set; } = PageGrid.DefaultRows;

    public TurnShape Shape => new(PeakBend, RowDelay, Curl, Lift);

    /// <summary>
    /// Darkening along the spine edge of the turning page while it is in the air (§4.2): from the spine (0)
    /// to the band's edge (1); the colour's alpha is the darkness. Empty: no spine shadow.
    /// </summary>
    [ExportGroup("Shading")]
    [Export]
    public Gradient SpineShadow { get; set; } = DefaultSpineShadow();

    /// <summary>Width of the spine shadow band, as a share of the page width.</summary>
    [Export(PropertyHint.Range, "0,1,0.01")]
    public float SpineShadowWidth { get; set; } = 0.2f;

    /// <summary>How strongly the curl is lit by its bend (§4.2); 0 is flat.</summary>
    [Export(PropertyHint.Range, "0,1,0.01")]
    public float CurlShading { get; set; } = 0.4f;

    /// <summary>Light direction for the curl shading, tilted from the viewer towards the right page.</summary>
    [Export(PropertyHint.Range, "-80,80,1,radians_as_degrees")]
    public float LightAngle { get; set; } = Mathf.DegToRad(25);

    /// <summary>Shadow the turning page casts on the resting pages (§4.2); alpha is its strength, 0 turns it off.</summary>
    [Export]
    public Color CastShadowColour { get; set; } = new(0, 0, 0, 0.3f);

    /// <summary>How far the cast shadow falls beside the page, per unit of the page's height above the book.</summary>
    [Export(PropertyHint.Range, "-1,1,0.01")]
    public float CastShadowOffset { get; set; } = 0.3f;

    public static Gradient DefaultSpineShadow() => new()
    {
        Offsets = new[] { 0f, 1f },
        Colors = new[] { new Color(0, 0, 0, 0.45f), new Color(0, 0, 0, 0) },
    };

    /// <summary>Paper drawn behind every content page, so transparent page content sits on paper (§4.1).</summary>
    [ExportGroup("Paper")]
    [Export]
    public Texture2D PaperTexture { get; set; }

    /// <summary>Paper colour, under the paper texture. Transparent shows the page behind through transparent content.</summary>
    [Export]
    public Color PaperColour { get; set; } = new(0.95f, 0.92f, 0.84f);

    /// <summary>
    /// Thickness of one content sheet on screen, in pixels (§4.1 Thickness): each half's stack shows as a
    /// band of paper edges this many pixels per sheet. 0 is a flat book.
    /// </summary>
    [ExportGroup("Thickness")]
    [Export(PropertyHint.Range, "0,4,0.05,or_greater,suffix:px")]
    public float SheetThickness
    {
        get => _sheetThickness;
        set
        {
            _sheetThickness = value;
            EmitChanged(); // the editor lays its page view out again
        }
    }

    private float _sheetThickness = 0.6f;

    /// <summary>Colour of the stacks' paper edges.</summary>
    [Export]
    public Color StackEdgeColour { get; set; } = new(0.84f, 0.8f, 0.7f);

    /// <summary>Colour of the lines between the sheets' edges.</summary>
    [Export]
    public Color StackLineColour { get; set; } = new(0.7f, 0.65f, 0.55f);

    public static readonly Color DefaultCoverColour = new(0.36f, 0.2f, 0.14f);

    /// <summary>Cover sides (§4.3). A side without a texture is drawn in <see cref="CoverColour"/>.</summary>
    [ExportGroup("Covers")]
    [Export]
    public Texture2D FrontCoverOutside { get; set; }

    [Export]
    public Texture2D FrontCoverInside { get; set; }

    [Export]
    public Texture2D BackCoverInside { get; set; }

    [Export]
    public Texture2D BackCoverOutside { get; set; }

    [Export]
    public Color CoverColour { get; set; } = DefaultCoverColour;

    /// <summary>How far the covers reach past the pages at the top, bottom and outer side, in pixels.</summary>
    [Export(PropertyHint.Range, "0,64,1,or_greater,suffix:px")]
    public float CoverOverhang
    {
        get => _coverOverhang;
        set
        {
            _coverOverhang = value;
            EmitChanged(); // the editor lays its page view out again
        }
    }

    private float _coverOverhang = 8f;

    /// <summary>Thickness of a cover board on screen, in pixels: shows as a band under each cover.</summary>
    [Export(PropertyHint.Range, "0,32,1,or_greater,suffix:px")]
    public float CoverThickness
    {
        get => _coverThickness;
        set
        {
            _coverThickness = value;
            EmitChanged();
        }
    }

    private float _coverThickness = 4f;

    /// <summary>
    /// Width of the spine joining the covers, in pixels (§4.3): the boards sit this far apart and the spine
    /// strip fills the gap; the pages meet over it, so it shows above and below them and in its edge band.
    /// </summary>
    [Export(PropertyHint.Range, "0,64,1,or_greater,suffix:px")]
    public float SpineWidth
    {
        get => _spineWidth;
        set
        {
            _spineWidth = value;
            EmitChanged();
        }
    }

    private float _spineWidth = 12f;

    /// <summary>The spine's colour, under <see cref="SpineTexture"/>.</summary>
    [Export]
    public Color SpineColour { get; set; } = new(0.28f, 0.15f, 0.1f);

    /// <summary>The spine's texture, stretched over the strip; empty uses <see cref="SpineColour"/>.</summary>
    [Export]
    public Texture2D SpineTexture { get; set; }

    public CoverFace.Look SpineLook => new(SpineTexture, SpineColour);

    /// <summary>Colour of the cover boards' edges.</summary>
    [Export]
    public Color CoverEdgeColour { get; set; } = new(0.22f, 0.12f, 0.08f);

    /// <summary>What <paramref name="side"/> of a cover shows: its texture, else the cover colour.</summary>
    public CoverFace.Look CoverLook(FaceKind side) => new(side switch
    {
        FaceKind.FrontCoverOutside => FrontCoverOutside,
        FaceKind.FrontCoverInside => FrontCoverInside,
        FaceKind.BackCoverInside => BackCoverInside,
        FaceKind.BackCoverOutside => BackCoverOutside,
        _ => null,
    }, CoverColour);

    /// <summary>Played when a page turns (§4.5). The addon ships no sounds; empty plays nothing.</summary>
    [ExportGroup("Sounds")]
    [Export]
    public AudioStream PageTurnSound { get; set; }

    /// <summary>Played when a turn leaves the closed front or back cover.</summary>
    [Export]
    public AudioStream CoverOpenSound { get; set; }

    /// <summary>Played when a turn closes the book.</summary>
    [Export]
    public AudioStream CoverCloseSound { get; set; }

    /// <summary>Audio bus the book plays on.</summary>
    [Export]
    public StringName SoundBus { get; set; } = "Master";

    /// <summary>The stream for <paramref name="sound"/>, or null.</summary>
    public AudioStream Stream(TurnSound sound) => sound switch
    {
        TurnSound.Page => PageTurnSound,
        TurnSound.CoverOpen => CoverOpenSound,
        TurnSound.CoverClose => CoverCloseSound,
        _ => null,
    };
}
