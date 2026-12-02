namespace Godoodads.Tests.Flip;

using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using Godoodads.Flip;
using Godoodads.Flip.Core;
using static GdUnit4.Assertions;

// Brief godooflip §4.5: the book plays the style's sounds on its own player, and they overlap.
[TestSuite]
[RequireGodotRuntime]
public class FlipBookSoundTests
{
    private static SceneTree Tree => (SceneTree)Engine.GetMainLoop();

    private static AudioStreamWav Beep(float seconds = 0.1f) => new()
    {
        Format = AudioStreamWav.FormatEnum.Format8Bits,
        MixRate = 8000,
        Data = new byte[(int)(8000 * seconds)],
    };

    private static async Task Settle(FlipBook book)
    {
        ulong end = Time.GetTicksMsec() + 3000;
        while (book.IsTurning && Time.GetTicksMsec() < end)
            await Tree.ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
        AssertThat(book.IsTurning).IsFalse();
    }

    private static AudioStreamPlayer Player(FlipBook book) =>
        book.GetChildren(includeInternal: true).OfType<AudioStreamPlayer>().Single();

    private static FlipBook MakeBook(FlipBookStyle style, int pages, int start = Spreads.FirstOpen)
    {
        var book = AutoFree(new FlipBook { Size = new Vector2(800, 560), Style = style, StartSpread = start });
        for (int i = 1; i <= pages; i++)
            book.AddChild(new Label { Text = $"Page {i}" });
        Tree.Root.AddChild(book);
        return book;
    }

    [TestCase]
    public async Task Each_turn_plays_its_sound_on_the_style_bus()
    {
        var style = new FlipBookStyle
        {
            TurnDuration = 0.05f,
            PageTurnSound = Beep(),
            CoverOpenSound = Beep(),
            CoverCloseSound = Beep(),
        };
        var book = MakeBook(style, 6, start: 0);
        var player = Player(book);
        AssertThat(player.ProcessMode).IsEqual(Node.ProcessModeEnum.Always);

        book.Next(); // opens the front cover
        AssertThat(book.LastSound).IsEqual(TurnSound.CoverOpen);
        AssertThat(player.Playing).IsTrue();
        AssertThat(book.SoundPlayback.IsStreamPlaying(book.LastSoundVoice)).IsTrue();
        AssertThat(player.Bus.ToString()).IsEqual("Master");
        await Settle(book);

        book.Next();
        AssertThat(book.LastSound).IsEqual(TurnSound.Page);
        await Settle(book);

        book.Close(toFront: true); // page back to 1, then the cover shuts
        await Settle(book);
        AssertThat(book.LastSound).IsEqual(TurnSound.CoverClose);

        long voice = book.LastSoundVoice;
        book.GoToSpread(3, animated: false); // instant: silent
        await Settle(book);
        AssertThat(book.LastSoundVoice).IsEqual(voice);
        Tree.Root.RemoveChild(book);
    }

    [TestCase]
    public async Task Hurried_turns_do_not_cut_off_the_sound_before()
    {
        var style = new FlipBookStyle { TurnDuration = 0.05f, PageTurnSound = Beep(2f) };
        var book = MakeBook(style, 10);
        book.GoToSpread(4); // three hurried turns
        long first = book.LastSoundVoice;
        await Tree.ToSignal(book, FlipBook.SignalName.TurnFinished);
        await Tree.ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
        AssertThat(book.LastSoundVoice).IsNotEqual(first);
        AssertThat(book.SoundPlayback.IsStreamPlaying(first)).OverrideFailureMessage("the first turn's sound was cut off").IsTrue();
        AssertThat(book.SoundPlayback.IsStreamPlaying(book.LastSoundVoice)).IsTrue();
        await Settle(book);
        Tree.Root.RemoveChild(book);
    }

    [TestCase]
    public async Task With_the_tree_paused_the_book_opens_slides_and_plays_its_sound()
    {
        // Brief §8 Pause: everything M3 added (cover turn, slide, sound) keeps running while paused.
        var style = new FlipBookStyle { TurnDuration = 0.05f, CoverOpenSound = Beep(1f), PageTurnSound = Beep(1f) };
        var book = MakeBook(style, 4, start: 0);
        try
        {
            Tree.Paused = true;
            AssertThat(book.Offset).IsNotEqual(0f); // closed: centred on the cover
            book.Next();
            AssertThat(book.SoundPlayback.IsStreamPlaying(book.LastSoundVoice)).IsTrue();
            await Settle(book);
            AssertThat(book.CurrentSpread).IsEqual(1);
            AssertThat(book.Offset).IsEqual(0f); // the slide ran too
            AssertThat(Player(book).Playing).IsTrue();
            book.Next();
            await Settle(book);
            AssertThat(book.CurrentSpread).IsEqual(2);
            AssertThat(book.LastSound).IsEqual(TurnSound.Page);
        }
        finally
        {
            Tree.Paused = false;
            Tree.Root.RemoveChild(book);
        }
    }

    [TestCase]
    public async Task A_style_without_sounds_plays_nothing()
    {
        var book = MakeBook(new FlipBookStyle { TurnDuration = 0.05f }, 2);
        book.Next();
        AssertThat(book.LastSoundVoice).IsEqual(AudioStreamPlaybackPolyphonic.InvalidId);
        AssertThat(Player(book).Playing).IsFalse();
        await Settle(book);
        Tree.Root.RemoveChild(book);
    }
}
