namespace Godoodads.Tests.Flip;

using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using Godoodads.Flip;
using Godoodads.Flip.Core;
using static GdUnit4.Assertions;

// Brief godooflip §4.4: Opened and Closed(toFront) when a turn opens or closes the book.
[TestSuite]
[RequireGodotRuntime]
public class OpenCloseSignalTests
{
    private static SceneTree Tree => (SceneTree)Engine.GetMainLoop();

    private static (FlipBook Book, List<string> Events) MakeBook(int start)
    {
        var book = AutoFree(new FlipBook { Size = new Vector2(800, 560), StartSpread = start, Style = new FlipBookStyle { TurnDuration = 0.03f } });
        for (int i = 1; i <= 6; i++)
            book.AddChild(new Label());
        Tree.Root.AddChild(book);
        var events = new List<string>();
        book.Opened += () => events.Add("opened");
        book.Closed += toFront => events.Add(toFront ? "closed front" : "closed back");
        return (book, events);
    }

    private static async Task Settle(FlipBook book)
    {
        ulong end = Time.GetTicksMsec() + 3000;
        while (book.IsTurning && Time.GetTicksMsec() < end)
            await Tree.ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
        AssertThat(book.IsTurning).IsFalse();
    }

    [TestCase]
    public async Task Opening_and_closing_either_side_signal_once()
    {
        var (book, events) = MakeBook(start: 0);
        book.Next();
        await Settle(book);
        AssertThat(events.ToArray()).ContainsExactly("opened");
        book.Next();
        book.Previous(); // turns between open spreads: nothing
        await Settle(book);
        AssertThat(events.Count).IsEqual(1);
        book.Close(toFront: false); // page by page to the back
        await Settle(book);
        AssertThat(events.ToArray()).ContainsExactly("opened", "closed back");
        book.Previous(); // opens from the back
        await Settle(book);
        book.Close(toFront: true);
        await Settle(book);
        AssertThat(events.ToArray()).ContainsExactly("opened", "closed back", "opened", "closed front");
        Tree.Root.RemoveChild(book);
    }

    [TestCase]
    public async Task Instant_jumps_signal_too()
    {
        var (book, events) = MakeBook(start: 2);
        book.GoToSpread(Spreads.ClosedFront, animated: false);
        await Settle(book);
        book.GoToSpread(3, animated: false);
        await Settle(book);
        AssertThat(events.ToArray()).ContainsExactly("closed front", "opened");
        Tree.Root.RemoveChild(book);
    }
}
