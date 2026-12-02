using Godot;
using Godoodads.Flip;
using Godoodads.Flip.Core;

namespace Godoodads.Demo.Flip;

/// <summary>
/// Test bench for the board's manual checks: a FlipBook whose child nodes are a journal (formatted text
/// and one drawn page), Back / Next / Open / Close buttons, and a pause toggle that pauses the tree.
/// The arrow keys and Escape work through the book's input actions. *Pixel look* steps the turn at 12 fps
/// on a 6 × 3 grid. The sounds are made in code here, so
/// the repo holds no sound files.
/// </summary>
public partial class TestBench : Control
{
    public override void _Ready()
    {
        var book = GetNode<FlipBook>("%FlipBook");
        var style = book.Style ?? new FlipBookStyle();
        style.PageTurnSound ??= DemoSounds.Rustle(0.28f, seed: 1);
        style.CoverOpenSound ??= DemoSounds.Thump(0.18f, 0.5f);
        style.CoverCloseSound ??= DemoSounds.Thump(0.22f, 0.8f);
        style.SheetThickness = 3; // the journal has only 4 sheets: thick paper, so the stacks show
        book.Style = style;
        var status = GetNode<Label>("%Status");

        void Show() => status.Text = $"Spread {book.CurrentSpread} of {book.Spreads.Count - 1}" + (GetTree().Paused ? "   (tree paused)" : "");
        book.TurnFinished += _ => Show();
        Show();

        GetNode<Button>("%Back").Pressed += () => book.Previous();
        GetNode<Button>("%Next").Pressed += () => book.Next();
        GetNode<Button>("%Open").Pressed += () => book.Open();
        GetNode<Button>("%CloseFront").Pressed += () => book.Close(toFront: true);
        GetNode<Button>("%CloseBack").Pressed += () => book.Close(toFront: false);
        GetNode<CheckButton>("%Pixel").Toggled += on =>
        {
            style.TurnFramesPerSecond = on ? 12 : 0;
            style.GridColumns = on ? 6 : PageGrid.DefaultColumns;
            style.GridRows = on ? 3 : PageGrid.DefaultRows;
            book.Style = style; // rebuilds the grid
        };
        GetNode<CheckButton>("%Pause").Toggled += on =>
        {
            GetTree().Paused = on;
            Show();
        };
    }
}
