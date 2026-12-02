namespace Godoodads.Tests.Flip;

using System.Threading.Tasks;
using Godot;
using GdUnit4;
using Godoodads.Flip;
using static GdUnit4.Assertions;

// Brief godooflip §4.4 and §8 No takeover: input is off unless actions are set.
[TestSuite]
[RequireGodotRuntime]
public class FlipBookInputTests
{
    private const string NextAction = "godooflip_test_next";
    private const string PreviousAction = "godooflip_test_previous";
    private const string CloseAction = "godooflip_test_close";

    private static SceneTree Tree => (SceneTree)Engine.GetMainLoop();

    [BeforeTest]
    public void AddActions()
    {
        AddAction(NextAction, Key.Right);
        AddAction(PreviousAction, Key.Left);
        AddAction(CloseAction, Key.Escape);
    }

    [AfterTest]
    public void RemoveActions()
    {
        foreach (var action in new[] { NextAction, PreviousAction, CloseAction })
            if (InputMap.HasAction(action))
                InputMap.EraseAction(action);
        Tree.Paused = false;
    }

    private static void AddAction(string action, Key key)
    {
        if (!InputMap.HasAction(action))
            InputMap.AddAction(action);
        InputMap.ActionAddEvent(action, new InputEventKey { Keycode = key });
    }

    private static InputEventKey KeyPress(Key key, bool echo = false) =>
        new() { Keycode = key, Pressed = true, Echo = echo };

    private static FlipBook MakeBook(bool withActions)
    {
        var book = AutoFree(new FlipBook
        {
            Size = new Vector2(800, 560),
            Style = new FlipBookStyle { TurnDuration = 0.05f },
        });
        if (withActions)
        {
            book.NextAction = NextAction;
            book.PreviousAction = PreviousAction;
            book.CloseAction = CloseAction;
        }
        for (int i = 1; i <= 6; i++)
            book.AddChild(new Label { Text = $"Page {i}" });
        Tree.Root.AddChild(book);
        return book;
    }

    private static async Task Settle(FlipBook book)
    {
        ulong end = Time.GetTicksMsec() + 3000;
        while (book.IsTurning && Time.GetTicksMsec() < end)
            await Tree.ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
        AssertThat(book.IsTurning).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Without_actions_the_book_reads_no_input()
    {
        var book = MakeBook(withActions: false);
        AssertThat(book.IsProcessingUnhandledInput()).IsFalse();
        Tree.Root.PushInput(KeyPress(Key.Right));
        AssertThat(book.IsTurning).IsFalse();
        Tree.Root.RemoveChild(book);
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task Actions_turn_the_book_also_while_paused()
    {
        var book = MakeBook(withActions: true);
        AssertThat(book.IsProcessingUnhandledInput()).IsTrue();
        Tree.Paused = true;

        Tree.Root.PushInput(KeyPress(Key.Right));
        AssertThat(book.IsTurning).IsTrue();
        await Settle(book);
        AssertThat(book.CurrentSpread).IsEqual(2);

        Tree.Root.PushInput(KeyPress(Key.Left));
        await Settle(book);
        AssertThat(book.CurrentSpread).IsEqual(1);
        Tree.Root.RemoveChild(book);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Echoes_and_a_hidden_book_do_nothing()
    {
        var book = MakeBook(withActions: true);
        Tree.Root.PushInput(KeyPress(Key.Right, echo: true));
        AssertThat(book.IsTurning).IsFalse();

        book.Visible = false;
        Tree.Root.PushInput(KeyPress(Key.Right));
        AssertThat(book.IsTurning).IsFalse();
        Tree.Root.RemoveChild(book);
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task Close_requests_and_closes_but_never_leaves_the_tree()
    {
        var book = MakeBook(withActions: true);
        int requested = 0;
        book.CloseRequested += () => requested++;
        Tree.Root.PushInput(KeyPress(Key.Escape));
        AssertThat(requested).IsEqual(1);
        await Settle(book);
        AssertThat(book.CurrentSpread).IsEqual(0);
        AssertThat(book.IsInsideTree()).IsTrue();
        AssertThat(GodotObject.IsInstanceValid(book)).IsTrue();
        Tree.Root.RemoveChild(book);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Clearing_the_actions_turns_input_off()
    {
        var book = MakeBook(withActions: true);
        book.NextAction = "";
        book.PreviousAction = null;
        AssertThat(book.IsProcessingUnhandledInput()).IsTrue(); // the close action is still set
        book.CloseAction = "";
        AssertThat(book.IsProcessingUnhandledInput()).IsFalse();
        Tree.Root.RemoveChild(book);
    }
}
