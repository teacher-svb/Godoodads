using Godot;
using Godoodads.Flip;

namespace Godoodads.Demo.Flip;

/// <summary>
/// Test bench for the board's manual checks: a FlipBook with a journal built in code (formatted text
/// and one drawn page), Back / Next / Open / Close buttons, and a pause toggle that pauses the tree.
/// </summary>
public partial class TestBench : Control
{
    private sealed class Journal : IFlipBookPages
    {
        private static readonly string[] Entries =
        {
            "[b]Day 1.[/b] We left the harbour at first light. The [i]cartographer[/i] insists the river bends north.",
            "[b]Day 2.[/b] Rain. The ledger is damp; I copy the numbers again.\n\n[color=#7a2a20]Supplies: 14 days.[/color]",
            null, // a drawn page
            "[b]Day 4.[/b] The bridge on the old map is gone. We go round by the mill.",
            "[b]Day 5.[/b] [u]Found[/u]: a stone marked with three lines. The guide will not touch it.",
            "[b]Day 6.[/b] Fast clicking test: every page should land, none skipped.",
            "[b]Day 7.[/b] The last page. An odd page count leaves a blank facing the back cover.",
        };

        public int PageCount => Entries.Length;

        public Control CreatePage(int page)
        {
            string text = Entries[page - 1];
            if (text == null)
                return new Sketch();
            var label = new RichTextLabel
            {
                BbcodeEnabled = true,
                Text = text + $"\n\n[right][i]{page}[/i][/right]",
                ScrollActive = false,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            label.AddThemeColorOverride("default_color", new Color(0.18f, 0.14f, 0.1f));
            label.AddThemeFontSizeOverride("normal_font_size", 20);
            label.AddThemeFontSizeOverride("bold_font_size", 20);
            label.AddThemeFontSizeOverride("italics_font_size", 20);
            label.AddThemeConstantOverride("line_separation", 6);
            var margin = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
            foreach (var side in new[] { "left", "right", "top", "bottom" })
                margin.AddThemeConstantOverride($"margin_{side}", 32);
            margin.AddChild(label);
            return margin;
        }
    }

    /// <summary>A page drawn in code: a small map.</summary>
    private sealed partial class Sketch : Control
    {
        public override void _Draw()
        {
            var ink = new Color(0.25f, 0.2f, 0.15f);
            var c = Size / 2;
            DrawArc(c, Size.X * 0.3f, 0, Mathf.Tau, 48, ink, 2, true);
            DrawPolyline(new[] { c + new Vector2(-150, 120), c + new Vector2(-40, 30), c + new Vector2(20, 60), c + new Vector2(140, -110) }, new Color(0.2f, 0.35f, 0.6f), 4, true);
            DrawString(ThemeDB.FallbackFont, new Vector2(32, 52), "Day 3: the river", HorizontalAlignment.Left, -1, 20, ink);
        }
    }

    public override void _Ready()
    {
        var book = GetNode<FlipBook>("%FlipBook");
        book.Pages = new Journal();
        var status = GetNode<Label>("%Status");

        void Show() => status.Text = $"Spread {book.CurrentSpread} of {book.Spreads.Count - 1}" + (GetTree().Paused ? "   (tree paused)" : "");
        book.TurnFinished += _ => Show();
        Show();

        GetNode<Button>("%Back").Pressed += () => book.Previous();
        GetNode<Button>("%Next").Pressed += () => book.Next();
        GetNode<Button>("%Open").Pressed += () => book.Open();
        GetNode<Button>("%CloseFront").Pressed += () => book.Close(toFront: true);
        GetNode<Button>("%CloseBack").Pressed += () => book.Close(toFront: false);
        GetNode<CheckButton>("%Pause").Toggled += on =>
        {
            GetTree().Paused = on;
            Show();
        };
    }
}
