namespace Godoodads.Tests.Flip;

using System.Threading.Tasks;
using Godot;
using GdUnit4;
using Godoodads.Flip;
using Godoodads.Flip.Core;
using static GdUnit4.Assertions;

// Brief godooflip §4.1: a page slot renders only when it shows and something changed, for a few frames
// so the page can lay out. Headless rendering draws nothing, so these check the update mode the slot
// asks for; demo/godooflip/tools/slot_check.tscn checks the rendering itself in a window.
[TestSuite]
public class PageSlotTests
{
    private static SceneTree Tree => (SceneTree)Engine.GetMainLoop();

    private static SubViewport.UpdateMode Mode(PageSlot slot) => slot.RenderTargetUpdateMode;

    private static async Task Frames(int count)
    {
        for (int i = 0; i < count; i++)
            await Tree.ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
    }

    private static PageSlot InTree()
    {
        var slot = new PageSlot();
        Tree.Root.AddChild(slot);
        return slot;
    }

    private static void Done(PageSlot slot, params Control[] pages)
    {
        slot.Detach(); // freeing a slot frees the page still in it
        Tree.Root.RemoveChild(slot);
        slot.Free();
        foreach (var page in pages)
            page.Free();
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task An_inactive_slot_never_renders()
    {
        var slot = InTree();
        AssertThat(Mode(slot)).IsEqual(SubViewport.UpdateMode.Disabled);
        var page = new Control();
        slot.Show(Face.Content(1), page);
        slot.Refresh();
        slot.SetPageSize(new Vector2I(300, 400));
        await Frames(PageSlot.SettleFrames + 2);
        AssertThat(Mode(slot)).IsEqual(SubViewport.UpdateMode.Disabled);
        AssertThat(slot.Settling).IsTrue(); // still owed
        Done(slot, page);
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task An_active_slot_renders_while_it_settles_then_stops()
    {
        var slot = InTree();
        var page = new Control();
        slot.Show(Face.Content(1), page);
        slot.Active = true;
        AssertThat(Mode(slot)).IsEqual(SubViewport.UpdateMode.Always);
        await Frames(PageSlot.SettleFrames + 1);
        AssertThat(Mode(slot)).IsEqual(SubViewport.UpdateMode.Disabled);
        AssertThat(slot.Settling).IsFalse();

        // A refresh while inactive is owed until the slot shows again.
        slot.Active = false;
        slot.Refresh();
        await Frames(PageSlot.SettleFrames + 1);
        AssertThat(Mode(slot)).IsEqual(SubViewport.UpdateMode.Disabled);
        slot.Active = true;
        AssertThat(Mode(slot)).IsEqual(SubViewport.UpdateMode.Always);
        await Frames(PageSlot.SettleFrames + 1);
        AssertThat(Mode(slot)).IsEqual(SubViewport.UpdateMode.Disabled);
        Done(slot, page);
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task A_live_page_renders_every_frame_while_it_shows()
    {
        var slot = InTree();
        slot.Active = true;
        var page = new Control();
        page.AddToGroup(PageSlot.LiveGroup);
        slot.Show(Face.Content(2), page);
        AssertThat(slot.IsLive).IsTrue();
        await Frames(PageSlot.SettleFrames + 2);
        AssertThat(Mode(slot)).IsEqual(SubViewport.UpdateMode.Always);
        slot.Active = false;
        AssertThat(Mode(slot)).IsEqual(SubViewport.UpdateMode.Disabled);
        slot.Active = true;
        AssertThat(Mode(slot)).IsEqual(SubViewport.UpdateMode.Always);

        // Replacing it with a plain page draws that while it settles, then stops.
        var plain = new Control();
        var previous = slot.Show(Face.Content(3), plain);
        AssertThat(previous).IsSame(page);
        await Frames(PageSlot.SettleFrames + 1);
        AssertThat(Mode(slot)).IsEqual(SubViewport.UpdateMode.Disabled);
        Done(slot, page, plain);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void The_slot_attaches_pages_but_never_frees_them()
    {
        var slot = new PageSlot();
        var page = new Control();
        slot.SetPageSize(new Vector2I(320, 450));
        slot.Show(Face.Content(5), page);
        AssertThat(page.GetParent()).IsSame(slot);
        AssertThat(page.Size).IsEqual(new Vector2(320, 450));
        AssertThat(slot.Face).IsEqual(Face.Content(5));

        // Moving a page to another slot takes it out of the first.
        var other = new PageSlot();
        other.Show(Face.Content(5), page);
        AssertThat(page.GetParent()).IsSame(other);
        AssertThat(slot.Detach()).IsNull(); // the first slot no longer holds it
        AssertThat(other.Detach()).IsSame(page);
        AssertThat(GodotObject.IsInstanceValid(page)).IsTrue();
        AssertThat(other.Face).IsEqual(Face.None);
        slot.Free();
        other.Free();
        page.Free();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void A_page_is_laid_out_at_the_page_size_and_rendered_at_the_screen_size()
    {
        var slot = new PageSlot();
        var page = new Control();
        slot.Show(Face.Content(1), page);
        slot.SetPageSize(new Vector2I(400, 560), new Vector2I(800, 1120));
        AssertThat(slot.Size).IsEqual(new Vector2I(800, 1120));
        AssertThat(slot.LayoutSize).IsEqual(new Vector2I(400, 560));
        AssertThat(page.Size).IsEqual(new Vector2(400, 560));
        AssertThat(slot.Size2DOverrideStretch).IsTrue();
        slot.SetPageSize(new Vector2I(400, 560));
        AssertThat(slot.Size2DOverrideStretch).IsFalse();
        slot.Detach();
        slot.Free();
        page.Free();
    }
}
