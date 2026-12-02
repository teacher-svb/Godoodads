namespace Godoodads.Tests.Flip;

using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using Godoodads.Flip;
using Godoodads.Flip.Core;
using static GdUnit4.Assertions;

// Brief godooflip §4.1: the book's child Controls are its pages, and the cache that shows them and covers.
[TestSuite]
public class PageChildrenTests
{
    private static SceneTree Tree => (SceneTree)Engine.GetMainLoop();

    private static FlipBook MakeBook(int pages)
    {
        var book = AutoFree(new FlipBook
        {
            Size = new Vector2(800, 560),
            Style = new FlipBookStyle { TurnDuration = 0.05f },
        });
        for (int i = 1; i <= pages; i++)
            book.AddChild(new Label { Name = $"Page{i}", Text = $"Day {i}" });
        return book;
    }

    private static PageSlot Slot(FlipBook book, string name) =>
        book.GetChildren(includeInternal: true).OfType<PageSlot>().Single(s => s.Name == name);

    private static async Task Settle(FlipBook book)
    {
        ulong end = Time.GetTicksMsec() + 3000;
        while (book.IsTurning && Time.GetTicksMsec() < end)
            await Tree.ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
        AssertThat(book.IsTurning).IsFalse();
    }

    private static ImageTexture Texture() =>
        ImageTexture.CreateFromImage(Image.CreateEmpty(8, 8, false, Image.Format.Rgba8));

    [TestCase]
    [RequireGodotRuntime]
    public void Child_controls_are_the_pages_in_tree_order()
    {
        var book = MakeBook(3);
        var timer = new Timer { Name = "NotAPage" };
        book.AddChild(timer);
        book.MoveChild(timer, 1);
        AssertThat(book.PageCount).IsEqual(3);
        AssertThat(book.GetPage(2).Name.ToString()).IsEqual("Page2");

        Tree.Root.AddChild(book);
        AssertThat(book.PageCount).IsEqual(3);
        AssertThat(book.GetPage(1).Name.ToString()).IsEqual("Page1");
        AssertThat(book.GetPage(3).Name.ToString()).IsEqual("Page3");
        AssertThat(book.GetPage(0)).IsNull();
        AssertThat(book.GetPage(4)).IsNull();
        // At run time the pages leave the book's own children; other nodes stay.
        AssertThat(book.GetChildren().ToArray()).ContainsExactly(timer);
        Tree.Root.RemoveChild(book);
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task A_page_keeps_its_instance_through_turns()
    {
        var book = MakeBook(6);
        var one = book.GetPage(1);
        Tree.Root.AddChild(book);
        AssertThat(Slot(book, "RightSlot").Content).IsSame(one);
        AssertThat(one.Visible).IsTrue();

        book.Next();
        AssertThat(Slot(book, "TurningFrontSlot").Content).IsSame(one);
        await Settle(book);
        AssertThat(Slot(book, "LeftSlot").Content).IsSame(book.GetPage(2));
        AssertThat(one.GetParent()).IsNotNull(); // parked, not freed
        AssertThat(GodotObject.IsInstanceValid(one)).IsTrue();

        book.Previous();
        await Settle(book);
        AssertThat(Slot(book, "RightSlot").Content).IsSame(one);
        Tree.Root.RemoveChild(book);
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task A_control_added_at_run_time_becomes_the_last_page()
    {
        var book = MakeBook(4);
        Tree.Root.AddChild(book);
        book.GoToPage(3, animated: false);
        int spread = book.CurrentSpread;

        var added = new Label { Name = "Page5", Text = "Day 5" };
        book.AddChild(added);
        AssertThat(book.PageCount).IsEqual(4); // adopted once the caller is done adding (deferred)
        ulong end = Time.GetTicksMsec() + 1000;
        while (book.PageCount == 4 && Time.GetTicksMsec() < end)
            await Tree.ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
        AssertThat(book.PageCount).IsEqual(5);
        AssertThat(book.GetPage(5)).IsSame(added);
        AssertThat(book.CurrentSpread).IsEqual(spread);
        AssertThat(book.GetChildren().Count).IsEqual(0);
        Tree.Root.RemoveChild(book);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void A_removed_page_is_detached_not_freed()
    {
        var book = MakeBook(4);
        Tree.Root.AddChild(book);
        var one = book.GetPage(1); // shows on the right of spread 1
        AssertThat(book.RemovePage(one)).IsTrue();
        AssertThat(one.GetParent()).IsNull();
        AssertThat(one.IsQueuedForDeletion()).IsFalse();
        AssertThat(book.PageCount).IsEqual(3);
        AssertThat(Slot(book, "RightSlot").Content).IsSame(book.GetPage(1));
        AssertThat(book.RemovePage(one)).IsFalse();
        one.Free();
        Tree.Root.RemoveChild(book);
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task Pages_keep_their_owner_and_unique_names_through_turns_and_rebuilds()
    {
        // As a scene with pages built inline: the scene root owns the pages and the nodes inside them.
        var root = AutoFree(new Control { Name = "Scene" });
        var book = new FlipBook { Name = "Book", Size = new Vector2(800, 560), Style = new FlipBookStyle { TurnDuration = 0.05f } };
        root.AddChild(book);
        book.Owner = root;
        for (int i = 1; i <= 4; i++)
        {
            var page = new MarginContainer { Name = $"Day{i}", UniqueNameInOwner = true };
            book.AddChild(page);
            page.Owner = root;
            var title = new Label { Name = "Title", Text = $"Day {i}" };
            page.AddChild(title);
            title.Owner = root;
            title.UniqueNameInOwner = i == 1;
        }
        Tree.Root.AddChild(root);

        void AssertOwned(string when)
        {
            for (int i = 1; i <= 4; i++)
            {
                var page = book.GetPage(i);
                AssertThat(page.Owner).OverrideFailureMessage($"Day{i} owner {when}").IsSame(root);
                AssertThat(page.GetNode("Title").Owner).OverrideFailureMessage($"Day{i}/Title owner {when}").IsSame(root);
                AssertThat(root.GetNodeOrNull($"%Day{i}")).OverrideFailureMessage($"%Day{i} {when}").IsSame(page);
            }
            AssertThat(root.GetNodeOrNull("%Title")).OverrideFailureMessage($"%Title {when}").IsSame(book.GetPage(1).GetNode("Title"));
        }

        AssertOwned("after build");
        book.Next();
        AssertOwned("mid-turn");
        await Settle(book);
        AssertOwned("after a turn");
        book.Previous();
        book.Style = new FlipBookStyle { TurnDuration = 0.05f }; // rebuild mid-turn
        AssertOwned("after a rebuild");
        Tree.Root.RemoveChild(root);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void A_rebuild_mid_turn_lands_the_turn()
    {
        var book = MakeBook(6);
        Tree.Root.AddChild(book);
        var finished = new System.Collections.Generic.List<int>();
        book.TurnFinished += spread => finished.Add(spread);
        book.Next();
        book.Next(); // waiting, dropped by the rebuild
        book.Style = new FlipBookStyle { TurnDuration = 0.05f };
        AssertThat(book.IsTurning).IsFalse();
        AssertThat(book.CurrentSpread).IsEqual(2);
        AssertThat(finished.ToArray()).ContainsExactly(2);
        Tree.Root.RemoveChild(book);
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task A_book_taken_out_of_the_tree_mid_turn_lands_when_it_comes_back()
    {
        var book = MakeBook(6);
        Tree.Root.AddChild(book);
        book.Next();
        Tree.Root.RemoveChild(book);
        for (int i = 0; i < 6; i++)
            await Tree.ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
        AssertThat(book.IsTurning).IsTrue(); // halted outside the tree
        Tree.Root.AddChild(book);
        await Settle(book);
        AssertThat(book.CurrentSpread).IsEqual(2);
        Tree.Root.RemoveChild(book);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Every_face_of_every_spread_and_sheet_can_be_shown()
    {
        var holder = AutoFree(new Control());
        var pages = Enumerable.Range(1, 5).Select(i => (Control)new Label { Text = $"Day {i}" }).ToList();
        var cache = new PageCache(holder);
        cache.Reset(pages, new FlipBookStyle { FrontCoverOutside = Texture() });
        AssertThat(holder.GetChildCount()).IsEqual(5);
        var spreads = new Spreads(cache.PageCount);

        for (int s = 0; s < spreads.Count; s++)
        {
            foreach (var face in new[] { spreads.Left(s), spreads.Right(s) })
            {
                bool expected = face.Kind is not (FaceKind.None or FaceKind.Blank);
                AssertThat(cache.Get(face) != null).OverrideFailureMessage($"{face} on spread {s}").IsEqual(expected);
            }
        }
        for (int s = 0; s < spreads.ClosedBack; s++)
        {
            var (front, back) = spreads.Sheet(s);
            AssertThat(cache.Get(front)).OverrideFailureMessage($"sheet {s} front").IsNotNull();
            if (back.Kind != FaceKind.Blank)
                AssertThat(cache.Get(back)).OverrideFailureMessage($"sheet {s} back").IsNotNull();
        }

        AssertThat(cache.Get(Face.Content(3))).IsSame(pages[2]);
        AssertThat(cache.Get(new Face(FaceKind.FrontCoverOutside))).IsInstanceOf<TextureRect>();
        AssertThat(cache.Get(new Face(FaceKind.BackCoverOutside))).IsInstanceOf<ColorRect>(); // no texture: cover colour
        AssertThat(PageCache.OnPaper(Face.Blank)).IsTrue();
        AssertThat(PageCache.OnPaper(new Face(FaceKind.FrontCoverInside))).IsFalse();
        cache.ClearCovers();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Pages_are_parked_and_covers_freed_when_they_leave()
    {
        var holder = AutoFree(new Control());
        var slot = AutoFree(new Control());
        var pages = Enumerable.Range(1, 4).Select(i => (Control)new Label { Text = $"Day {i}" }).ToList();
        var cache = new PageCache(holder);
        cache.Reset(pages, null);
        var two = cache.Get(Face.Content(2));
        holder.RemoveChild(two);
        slot.AddChild(two); // as a page slot would
        var cover = cache.Get(new Face(FaceKind.FrontCoverInside));

        cache.Keep(new[] { Face.Content(3) });
        AssertThat(two.GetParent()).IsSame(holder);
        AssertThat(two.IsQueuedForDeletion()).IsFalse();
        AssertThat(GodotObject.IsInstanceValid(cover)).IsFalse();
        AssertThat(cache.CachedCovers.Count).IsEqual(0);
    }
}
