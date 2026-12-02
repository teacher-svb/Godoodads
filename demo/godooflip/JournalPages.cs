using System.Collections.Generic;
using Godot;

namespace Godoodads.Demo.Flip;

/// <summary>
/// The journal's content as game data, turned into page Controls in code (brief godooflip §7 M4: text
/// pages built in code). The demo adds each page as a child of its FlipBook; a page added at run time
/// becomes the last page (§4.1).
/// </summary>
public static partial class JournalPages
{
    /// <summary>One journal entry: a dated heading and BBCode text.</summary>
    public readonly record struct Entry(string Date, string Title, string Text);

    /// <summary>The entries the journal starts with; a <c>null</c> entry is the map page.</summary>
    public static readonly IReadOnlyList<Entry?> Start = new Entry?[]
    {
        new("3 March", "Departure", "We left the harbour at first light, the hold full of rope, flour and [i]far too many[/i] lamps. The cartographer insists the river bends north past the third falls."),
        new("4 March", "Rain", "Rain all day. The ledger is damp; I copy the numbers again.\n\n[color=#7a2a20]Supplies: 14 days.[/color]"),
        new("6 March", "The old bridge", "The bridge on the old map is gone, only two stone piers left standing in the current. We go round by the mill and lose half a day."),
        null,
        new("9 March", "Three lines", "[u]Found[/u]: a stone marked with three deep lines, facing east. The guide will not touch it and will not say why."),
        new("11 March", "Falls", "The second falls are louder than any of us expected. We carry the boats over the rocks; Ilse counts every crate twice."),
        new("12 March", "Camp", "A dry night at last. The cartographer redraws the bend in the river and is, for once, quiet about it."),
        new("14 March", "North", "The river turns north, as promised. Tomorrow we look for the third falls.\n\n[right][i]— to be continued[/i][/right]"),
        new("15 March", "Fog", "Fog until noon. We drift and listen for the water."),
    };

    private static readonly Color Ink = new(0.2f, 0.15f, 0.1f);

    /// <summary>The page Control for <paramref name="entry"/> (null: the map) as page <paramref name="number"/>.</summary>
    public static Control Page(Entry? entry, int number) => entry is { } e ? TextPage(e, number) : MapPage(number);

    private static Control TextPage(Entry entry, int number)
    {
        var margin = Margins(new MarginContainer { Name = $"Page{number}", MouseFilter = Control.MouseFilterEnum.Ignore });
        var column = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        column.AddThemeConstantOverride("separation", 10);
        margin.AddChild(column);

        var date = new Label { Text = entry.Date.ToUpperInvariant() };
        date.AddThemeColorOverride("font_color", Ink.Lightened(0.35f));
        date.AddThemeFontSizeOverride("font_size", 14);
        column.AddChild(date);

        var title = new Label { Text = entry.Title };
        title.AddThemeColorOverride("font_color", Ink);
        title.AddThemeFontSizeOverride("font_size", 26);
        column.AddChild(title);

        var text = new RichTextLabel
        {
            BbcodeEnabled = true,
            Text = entry.Text,
            ScrollActive = false,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        text.AddThemeColorOverride("default_color", Ink);
        foreach (var size in new[] { "normal_font_size", "bold_font_size", "italics_font_size" })
            text.AddThemeFontSizeOverride(size, 18);
        text.AddThemeConstantOverride("line_separation", 6);
        column.AddChild(text);

        column.AddChild(Number(number));
        return margin;
    }

    private static Control MapPage(int number)
    {
        var margin = Margins(new MarginContainer { Name = $"Page{number}", MouseFilter = Control.MouseFilterEnum.Ignore });
        var column = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        margin.AddChild(column);
        column.AddChild(new Map { SizeFlagsVertical = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore });
        column.AddChild(Number(number));
        return margin;
    }

    private static MarginContainer Margins(MarginContainer margin)
    {
        foreach (var side in new[] { "left", "right", "top", "bottom" })
            margin.AddThemeConstantOverride($"margin_{side}", 34);
        return margin;
    }

    private static Label Number(int number)
    {
        var label = new Label { Text = number.ToString(), HorizontalAlignment = HorizontalAlignment.Center };
        label.AddThemeColorOverride("font_color", Ink.Lightened(0.3f));
        label.AddThemeFontSizeOverride("font_size", 14);
        return label;
    }

    /// <summary>The river map, drawn in code: coast, river with falls, the route and the marked stone.</summary>
    private sealed partial class Map : Control
    {
        public override void _Notification(int what)
        {
            if (what == NotificationResized)
                QueueRedraw();
        }

        public override void _Draw()
        {
            var s = Size;
            Vector2 P(float x, float y) => new(x * s.X, y * s.Y);
            var ink = Ink;
            var water = new Color(0.25f, 0.4f, 0.6f);

            DrawString(ThemeDB.FallbackFont, P(0, 0.06f), "The river, as far as we know it", HorizontalAlignment.Left, -1, 18, ink);
            // Coast along the bottom, river winding north.
            DrawPolyline(new[] { P(0, 0.9f), P(0.2f, 0.86f), P(0.35f, 0.92f), P(0.55f, 0.88f), P(0.8f, 0.93f), P(1, 0.89f) }, ink, 2, true);
            var river = new[] { P(0.45f, 0.9f), P(0.4f, 0.75f), P(0.55f, 0.62f), P(0.48f, 0.48f), P(0.62f, 0.36f), P(0.58f, 0.22f), P(0.72f, 0.12f) };
            DrawPolyline(river, water, 4, true);
            // Falls as ticks across the river.
            foreach (var at in new[] { river[2], river[4] })
                for (int i = -1; i <= 1; i++)
                    DrawLine(at + new Vector2(-10, i * 5), at + new Vector2(10, i * 5), water.Darkened(0.3f), 2, true);
            // The route, dashed, beside the river.
            DrawDashedLine(P(0.5f, 0.86f), P(0.36f, 0.66f), ink, 2, 6, true);
            DrawDashedLine(P(0.36f, 0.66f), P(0.42f, 0.44f), ink, 2, 6, true);
            DrawDashedLine(P(0.42f, 0.44f), P(0.52f, 0.3f), ink, 2, 6, true);
            // The marked stone.
            var stone = P(0.3f, 0.52f);
            DrawLine(stone + new Vector2(-8, -8), stone + new Vector2(8, 8), new Color(0.55f, 0.15f, 0.1f), 3, true);
            DrawLine(stone + new Vector2(-8, 8), stone + new Vector2(8, -8), new Color(0.55f, 0.15f, 0.1f), 3, true);
            DrawString(ThemeDB.FallbackFont, stone + new Vector2(-30, 26), "three lines", HorizontalAlignment.Left, -1, 14, ink);
            // North arrow.
            var n = P(0.86f, 0.2f);
            DrawColoredPolygon(new[] { n + new Vector2(0, -26), n + new Vector2(8, 6), n + new Vector2(-8, 6) }, ink);
            DrawString(ThemeDB.FallbackFont, n + new Vector2(-5, 26), "N", HorizontalAlignment.Left, -1, 16, ink);
        }
    }
}
