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

    /// <summary>Paper drawn behind every content page, so transparent page content sits on paper (§4.1).</summary>
    [ExportGroup("Paper")]
    [Export]
    public Texture2D PaperTexture { get; set; }

    /// <summary>Paper colour, under the paper texture. Transparent shows the page behind through transparent content.</summary>
    [Export]
    public Color PaperColour { get; set; } = new(0.95f, 0.92f, 0.84f);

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
}
