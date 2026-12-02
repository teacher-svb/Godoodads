namespace Godoodads.Tests.Flip;

using Godot;
using GdUnit4;
using Godoodads.Flip;
using static GdUnit4.Assertions;

// Brief godooflip §4.4: the book keeps working while the tree is paused.
[TestSuite]
public class FlipBookTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void A_new_book_processes_while_paused()
    {
        var book = new FlipBook();
        AssertThat(book.ProcessMode).IsEqual(Node.ProcessModeEnum.Always);
        book.Free();
    }

    private static FlipBook RoundTrip(FlipBook book)
    {
        var root = new Control { Name = "Root" };
        book.Name = "Book";
        root.AddChild(book);
        book.Owner = root;
        var packed = new PackedScene();
        AssertThat(packed.Pack(root)).IsEqual(Error.Ok);
        const string file = "user://flip_book_roundtrip.tscn";
        AssertThat(ResourceSaver.Save(packed, file)).IsEqual(Error.Ok);
        root.Free();
        var loaded = ResourceLoader.Load<PackedScene>(file, null, ResourceLoader.CacheMode.Ignore).Instantiate();
        var reloaded = loaded.GetNode<FlipBook>("Book");
        loaded.RemoveChild(reloaded);
        loaded.Free();
        return reloaded;
    }

    [TestCase]
    [RequireGodotRuntime]
    public void A_saved_book_keeps_its_style_and_process_mode()
    {
        var reloaded = RoundTrip(new FlipBook { Style = new FlipBookStyle() });
        AssertThat(reloaded.Style).IsNotNull();
        AssertThat(reloaded.ProcessMode).IsEqual(Node.ProcessModeEnum.Always);
        reloaded.Free();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Every_process_mode_the_user_picks_survives_a_save_and_reload()
    {
        foreach (var mode in new[] { Node.ProcessModeEnum.Inherit, Node.ProcessModeEnum.Pausable, Node.ProcessModeEnum.WhenPaused, Node.ProcessModeEnum.Disabled })
        {
            var reloaded = RoundTrip(new FlipBook { ProcessMode = mode });
            AssertThat(reloaded.ProcessMode).OverrideFailureMessage(mode.ToString()).IsEqual(mode);
            reloaded.Free();
        }
    }
}
