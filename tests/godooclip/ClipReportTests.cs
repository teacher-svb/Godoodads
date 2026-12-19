namespace Godoodads.Tests.Clip;

using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using Godoodads.Clip;
using static GdUnit4.Assertions;

// Brief godooclip §4.4 and §8 (M2): the popup works with the keyboard and the ui_* actions a controller
// sends, and a report without a buffered clip leaves nothing behind.
[TestSuite]
[RequireGodotRuntime]
public class ClipReportTests
{
    private static SceneTree Tree => (SceneTree)Engine.GetMainLoop();

    static async Task Frame() => await Tree.ToSignal(Tree, SceneTree.SignalName.ProcessFrame);

    static async Task Key(Key key, bool ctrl = false, bool shift = false)
    {
        foreach (bool pressed in new[] { true, false })
            Input.ParseInputEvent(new InputEventKey
            {
                Keycode = key, PhysicalKeycode = key, Pressed = pressed, CtrlPressed = ctrl, ShiftPressed = shift,
            });
        Input.FlushBufferedEvents();
        await Frame();
    }

    static async Task Action(string action)
    {
        foreach (bool pressed in new[] { true, false })
            Input.ParseInputEvent(new InputEventAction { Action = action, Pressed = pressed, Strength = pressed ? 1 : 0 });
        Input.FlushBufferedEvents();
        await Frame();
    }

    static async Task<(ClipReportPopup popup, List<string> sent)> OpenPopup()
    {
        var popup = AutoFree(new ClipReportPopup());
        Tree.Root.AddChild(popup);
        var sent = new List<string>();
        popup.Submitted += m => sent.Add(m);
        popup.Open();
        await Frame();
        return (popup, sent);
    }

    [TestCase]
    public async Task OpensWithFocusInTheTextAndTabMovesFocus()
    {
        var (popup, sent) = await OpenPopup();
        AssertThat(popup.IsOpen).IsTrue();
        AssertThat(popup.Text.HasFocus()).IsTrue();
        await Key(Godot.Key.Tab);
        AssertThat(popup.NoMessageButton.HasFocus()).IsTrue();
        AssertThat(popup.Text.Text).IsEqual(""); // Tab moved focus, it typed nothing
        await Key(Godot.Key.Tab, shift: true);
        AssertThat(popup.Text.HasFocus()).IsTrue();
        AssertThat(sent.Count).IsEqual(0);
        Tree.Root.RemoveChild(popup);
    }

    [TestCase]
    public async Task CtrlEnterSendsTheText()
    {
        var (popup, sent) = await OpenPopup();
        popup.Text.Text = "The door did not open.";
        await Key(Godot.Key.Enter, ctrl: true);
        AssertThat(sent).ContainsExactly("The door did not open.");
        AssertThat(popup.CloseButton.HasFocus()).IsTrue();
        AssertThat(popup.Text.Visible).IsFalse();
        // Escape now closes.
        int closed = 0;
        popup.Closed += () => closed++;
        await Key(Godot.Key.Escape);
        AssertThat(popup.IsOpen).IsFalse();
        AssertThat(closed).IsEqual(1);
        Tree.Root.RemoveChild(popup);
    }

    [TestCase]
    public async Task AnEarlierCloseTimerLeavesAReopenedPopupOpen()
    {
        var (popup, sent) = await OpenPopup();
        await Key(Godot.Key.Escape);
        popup.ShowSaved("user://playtest/a", Error.Ok); // report A done: its 2 s close timer starts
        popup.Open();                                   // report B at once
        await Key(Godot.Key.Escape);                    // B sent, still saving
        await Tree.ToSignal(Tree.CreateTimer(2.3), SceneTreeTimer.SignalName.Timeout);
        AssertThat(popup.IsOpen).IsTrue();              // A's timer did not close B's popup
        AssertThat(sent.Count).IsEqual(2);
        Tree.Root.RemoveChild(popup);
    }

    [TestCase]
    public async Task CancelSendsNoMessageAndKeepsTheReport()
    {
        var (popup, sent) = await OpenPopup();
        popup.Text.Text = "half typed";
        await Action("ui_cancel"); // Escape, or B on a controller
        AssertThat(sent).ContainsExactly("");
        AssertThat(popup.IsOpen).IsTrue(); // still shows the save state until the report is written
        Tree.Root.RemoveChild(popup);
    }

    [TestCase]
    public async Task DownOnTheLastLineReachesTheButtons()
    {
        var (popup, sent) = await OpenPopup();
        popup.Text.Text = "one\ntwo";
        popup.Text.SetCaretLine(0);
        await Key(Godot.Key.Down); // keyboard: to line 2, the text box keeps focus
        AssertThat(popup.Text.HasFocus()).IsTrue();
        AssertThat(popup.Text.GetCaretLine()).IsEqual(1);
        await Key(Godot.Key.Down); // keyboard, last line: to the buttons
        AssertThat(popup.SendButton.HasFocus()).IsTrue();
        await Action("ui_up");
        AssertThat(popup.Text.HasFocus()).IsTrue();
        popup.Text.SetCaretLine(0);
        await Action("ui_down"); // controller: leaves at once
        AssertThat(popup.SendButton.HasFocus()).IsTrue();
        await Action("ui_up");
        AssertThat(popup.Text.HasFocus()).IsTrue();
        await Action("ui_down");
        await Action("ui_accept"); // A on Send
        AssertThat(sent).ContainsExactly("one\ntwo");
        Tree.Root.RemoveChild(popup);
    }

    [TestCase]
    public async Task ReportWithoutAClipLeavesNothing()
    {
        var reporter = AutoFree(new ClipReporter());
        Tree.Root.AddChild(reporter);
        await Frame();
        string root = ProjectSettings.GlobalizePath("user://playtest");
        int before = DirAccess.DirExistsAbsolute(root) ? DirAccess.GetDirectoriesAt(root).Length : 0;

        AssertThat(reporter.Report()).IsEqual(Error.Unavailable);
        AssertThat(reporter.SendReport("x")).IsEqual(Error.Unavailable);
        AssertThat(reporter.IsReporting).IsFalse();
        AssertThat(reporter.Popup).IsNull();
        int after = DirAccess.DirExistsAbsolute(root) ? DirAccess.GetDirectoriesAt(root).Length : 0;
        AssertThat(after).IsEqual(before);

        reporter.SetReportText("level", "Cave 2");
        reporter.SetReportText("level", ""); // removed again
        Tree.Root.RemoveChild(reporter);
    }

    [TestCase]
    public async Task RecordsOnlyWhenEnabledOrStarted()
    {
        // godooclip/enabled is off by default (and in this project): the autoload starts no recorder.
        AssertThat(ProjectSettings.GetSetting(Godoodads.Clip.Core.ClipSettings.EnabledKey, false).AsBool()).IsFalse();
        var reporter = AutoFree(new ClipReporter());
        Tree.Root.AddChild(reporter);
        await Frame();
        AssertThat(reporter.IsRecording).IsFalse();
        AssertThat(reporter.Recorder).IsNull();
        AssertThat(reporter.Report()).IsEqual(Error.Unavailable);

        reporter.StartRecording();
        reporter.StartRecording(); // twice: still one recorder
        AssertThat(reporter.IsRecording).IsTrue();
        AssertThat(reporter.GetChildCount()).IsEqual(1);
        await Frame();
        AssertThat(reporter.StopRecording()).IsEqual(Error.Ok);
        AssertThat(reporter.Recorder).IsNull();
        AssertThat(reporter.GetChildCount()).IsEqual(0);
        AssertThat(reporter.StopRecording()).IsEqual(Error.Ok);
        Tree.Root.RemoveChild(reporter);
    }

    // clp-m3-recorder-failure: a recorder that stops by itself (its encoder failed) turns IsRecording off, says
    // why, and StartRecording() replaces it. Headless runs have no renderer, so Fail is called directly.
    [TestCase]
    public async Task AFailedRecorderIsReportedAndReplaced()
    {
        var reporter = AutoFree(new ClipReporter());
        Tree.Root.AddChild(reporter);
        var failures = new List<string>();
        reporter.RecordingFailed += failures.Add;
        reporter.StartRecording();
        await Frame();
        var failed = reporter.Recorder;
        AssertThat(reporter.IsRecording).IsTrue();

        failed.Fail("godooclip: the JPEG encoder stopped (x); not recording.");
        AssertThat(reporter.IsRecording).IsFalse();
        AssertThat(failed.FailureMessage).IsEqual("godooclip: the JPEG encoder stopped (x); not recording.");
        await Frame(); // the signal is deferred
        AssertThat(failures).ContainsExactly("godooclip: the JPEG encoder stopped (x); not recording.");
        AssertThat(reporter.Recorder).IsSame(failed);          // kept: a report could still save its clip
        AssertThat(reporter.Report()).IsEqual(Error.Unavailable); // its ring is empty here: nothing to save

        reporter.StartRecording();
        AssertThat(reporter.Recorder).IsNotSame(failed);
        AssertThat(reporter.IsRecording).IsTrue();
        AssertThat(reporter.GetChildCount()).IsEqual(1);
        await Frame();
        AssertThat(GodotObject.IsInstanceValid(failed)).IsFalse(); // freed
        AssertThat(failures).HasSize(1);
        AssertThat(reporter.StopRecording()).IsEqual(Error.Ok);
        Tree.Root.RemoveChild(reporter);
    }
}
