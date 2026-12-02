namespace Godoodads.Tests.Flip;

using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using Godoodads.Flip;
using Godoodads.Flip.Core;
using static GdUnit4.Assertions;

// Brief godooflip §4.4: the book turns through its queue, also while the tree is paused.
[TestSuite]
public class FlipBookTurnTests
{
    private static SceneTree Tree => (SceneTree)Engine.GetMainLoop();

    private static FlipBook MakeBook(int pages, int start = Spreads.FirstOpen)
    {
        var book = AutoFree(new FlipBook
        {
            Size = new Vector2(800, 560),
            StartSpread = start,
            Style = new FlipBookStyle { TurnDuration = 0.1f },
        });
        for (int i = 1; i <= pages; i++)
            book.AddChild(new Label { Name = $"Page{i}", Text = $"Page {i}" });
        Tree.Root.AddChild(book);
        return book;
    }

    private static async Task Settle(FlipBook book, double timeout = 3)
    {
        ulong end = Time.GetTicksMsec() + (ulong)(timeout * 1000);
        while (book.IsTurning && Time.GetTicksMsec() < end)
            await Tree.ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
        AssertThat(book.IsTurning).OverrideFailureMessage("the turn did not land").IsFalse();
    }

    private static void RemoveAndFree(FlipBook book, int page)
    {
        var control = book.GetPage(page);
        AssertThat(book.RemovePage(control)).IsTrue();
        control.Free();
    }

    private static PageSlot Slot(FlipBook book, string name) =>
        book.GetChildren(includeInternal: true).OfType<PageSlot>().Single(s => s.Name == name);

    [TestCase]
    [RequireGodotRuntime]
    public async Task A_next_during_a_turn_waits_and_lands()
    {
        var book = MakeBook(6);
        int finished = 0;
        book.TurnFinished += _ => finished++;
        AssertThat(book.Next()).IsTrue();
        AssertThat(book.IsTurning).IsTrue();
        AssertThat(book.Next()).IsTrue();
        await Settle(book);
        AssertThat(finished).IsEqual(2);
        AssertThat(book.CurrentSpread).IsEqual(3);
        AssertThat(Slot(book, "LeftSlot").Face).IsEqual(Face.Content(4));
        AssertThat(Slot(book, "RightSlot").Face).IsEqual(Face.Content(5));
        AssertThat(Slot(book, "TurningFrontSlot").Active).IsFalse();
        Tree.Root.RemoveChild(book);
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task During_a_turn_the_sheet_is_in_the_air_and_the_next_pages_lie_under_it()
    {
        var book = MakeBook(6);
        book.Next(); // spread 1 → 2: sheet of pages 1 and 2
        AssertThat(Slot(book, "TurningFrontSlot").Face).IsEqual(Face.Content(1));
        AssertThat(Slot(book, "TurningBackSlot").Face).IsEqual(Face.Content(2));
        AssertThat(Slot(book, "LeftSlot").Face).IsEqual(new Face(FaceKind.FrontCoverInside));
        AssertThat(Slot(book, "RightSlot").Face).IsEqual(Face.Content(3));
        await Settle(book);

        book.Previous(); // back again: the same sheet, turning the other way
        AssertThat(Slot(book, "TurningFrontSlot").Face).IsEqual(Face.Content(1));
        AssertThat(Slot(book, "TurningBackSlot").Face).IsEqual(Face.Content(2));
        await Settle(book);
        AssertThat(book.CurrentSpread).IsEqual(1);
        Tree.Root.RemoveChild(book);
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task Turns_run_while_the_tree_is_paused()
    {
        var book = MakeBook(4);
        try
        {
            Tree.Paused = true;
            book.Next();
            await Settle(book);
            AssertThat(book.CurrentSpread).IsEqual(2);
        }
        finally
        {
            Tree.Paused = false;
            Tree.Root.RemoveChild(book);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task Instant_go_to_and_new_pages_keep_the_book_consistent()
    {
        var book = MakeBook(10);
        AssertThat(book.GoToPage(7, animated: false)).IsTrue();
        await Settle(book);
        AssertThat(book.CurrentSpread).IsEqual(4);
        AssertThat(Slot(book, "RightSlot").Face).IsEqual(Face.Content(7));

        while (book.PageCount > 3) // the book stays on the nearest spread that still exists
            RemoveAndFree(book, book.PageCount);
        AssertThat(book.CurrentSpread).IsEqual(book.Spreads.ClosedBack);
        while (book.PageCount > 0)
            RemoveAndFree(book, 1);
        AssertThat(book.GoToPage(1)).IsFalse();
        Tree.Root.RemoveChild(book);
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task A_stepped_framerate_holds_each_pose_and_lands()
    {
        var book = MakeBook(4);
        book.Style = new FlipBookStyle { TurnDuration = 0.5f, TurnFramesPerSecond = 4 }; // 2 steps
        var turning = book.Turning;
        book.Next();
        var seen = new System.Collections.Generic.HashSet<float>();
        ulong end = Time.GetTicksMsec() + 3000;
        while (book.IsTurning && Time.GetTicksMsec() < end)
        {
            seen.Add(MathF.Round(turning.Progress, 4));
            await Tree.ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
        }
        AssertThat(book.IsTurning).IsFalse();
        AssertThat(book.CurrentSpread).IsEqual(2);
        foreach (float p in seen)
            AssertThat(p is 0f or 0.5f or 1f).OverrideFailureMessage($"progress {p} between steps").IsTrue();
        AssertThat(seen.Contains(0.5f)).IsTrue();
        Tree.Root.RemoveChild(book);
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task At_rest_no_slot_renders_and_a_refresh_renders_only_its_page()
    {
        // Brief §8 No wasted redraws.
        var book = MakeBook(6);
        book.GoToPage(3, animated: false); // spread 2: pages 2 and 3
        await Settle(book);
        var slots = book.GetChildren(includeInternal: true).OfType<PageSlot>().ToArray();
        for (int i = 0; i <= PageSlot.SettleFrames; i++)
            await Tree.ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
        foreach (var slot in slots)
            AssertThat(slot.RenderTargetUpdateMode).OverrideFailureMessage($"{slot.Name} at rest").IsEqual(SubViewport.UpdateMode.Disabled);

        book.RefreshPage(3);
        var right = Slot(book, "RightSlot");
        AssertThat(right.RenderTargetUpdateMode).IsEqual(SubViewport.UpdateMode.Always);
        foreach (var slot in slots.Where(s => s != right))
            AssertThat(slot.RenderTargetUpdateMode).OverrideFailureMessage($"{slot.Name} after refreshing page 3").IsEqual(SubViewport.UpdateMode.Disabled);
        int frames = 0;
        while (right.RenderTargetUpdateMode == SubViewport.UpdateMode.Always && frames < 20)
        {
            await Tree.ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
            frames++;
        }
        AssertThat(frames).IsEqual(PageSlot.SettleFrames); // 3 frames, then it stops
        book.RefreshPage(5); // not showing: nothing renders
        foreach (var slot in slots)
            AssertThat(slot.RenderTargetUpdateMode).OverrideFailureMessage($"{slot.Name} after refreshing a hidden page").IsEqual(SubViewport.UpdateMode.Disabled);
        Tree.Root.RemoveChild(book);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void A_book_outside_the_tree_ignores_calls()
    {
        var book = AutoFree(new FlipBook());
        AssertThat(book.Next()).IsFalse();
        AssertThat(book.IsTurning).IsFalse();
    }
}
