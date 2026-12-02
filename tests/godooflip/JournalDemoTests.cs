namespace Godoodads.Tests.Flip;

using System.Threading.Tasks;
using Godot;
using GdUnit4;
using Godoodads.Demo.Flip;
using static GdUnit4.Assertions;

// Brief godooflip §7 M4: the journal demo opens a reading panel over a paused game and resumes it after the book closes.
[TestSuite]
[RequireGodotRuntime]
public class JournalDemoTests
{
    private static SceneTree Tree => (SceneTree)Engine.GetMainLoop();

    private static async Task Until(System.Func<bool> done, double seconds = 4)
    {
        ulong end = Time.GetTicksMsec() + (ulong)(seconds * 1000);
        while (!done() && Time.GetTicksMsec() < end)
            await Tree.ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
    }

    [TestCase]
    public async Task Reading_pauses_the_game_and_closing_resumes_it()
    {
        var demo = AutoFree(ResourceLoader.Load<PackedScene>("res://demo/godooflip/journal_demo.tscn").Instantiate<JournalDemo>());
        try
        {
            Tree.Root.AddChild(demo);
            await Tree.ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
            int pages = JournalPages.Start.Count;
            AssertThat(demo.Book.PageCount).IsEqual(pages);
            AssertThat(demo.IsReading).IsFalse();

            demo.OpenJournal();
            AssertThat(demo.IsReading).IsTrue();
            AssertThat(Tree.Paused).IsTrue();
            AssertThat(demo.Book.IsTurning).IsTrue(); // the cover opens while the game is paused
            await Until(() => !demo.Book.IsTurning);
            AssertThat(demo.Book.IsOpen).IsTrue();

            demo.AddEntry(); // a page from the game while reading
            await Until(() => demo.Book.PageCount > pages);
            AssertThat(demo.Book.PageCount).IsEqual(pages + 1);
            AssertThat(demo.Book.IsOpen).IsTrue();

            demo.CloseJournal();
            AssertThat(demo.IsReading).IsTrue(); // until the book has closed
            await Until(() => !demo.IsReading);
            AssertThat(demo.IsReading).IsFalse();
            AssertThat(Tree.Paused).IsFalse();
            AssertThat(GodotObject.IsInstanceValid(demo.Book)).IsTrue(); // the book never frees itself
        }
        finally
        {
            Tree.Paused = false;
            if (demo.IsInsideTree())
                Tree.Root.RemoveChild(demo);
        }
    }
}
