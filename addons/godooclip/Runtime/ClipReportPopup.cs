using Godot;

namespace Godoodads.Clip;

/// <summary>
/// The default report popup (brief godooclip §4.4): asks the playtester for a message while the clip is
/// saved, then shows the report folder. Built in code on its own <see cref="CanvasLayer"/> and processed
/// while the tree is paused.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>Keyboard: Tab and Shift+Tab move focus (the text box does not take Tab), Ctrl+Enter sends, Escape
/// closes without a message (the clip is kept).</item>
/// <item>Controller: the <c>ui_*</c> actions. Down leaves the text box for the buttons (the keyboard's Down
/// only from the last line), and B
/// (<c>ui_cancel</c>) closes without a message. Text needs a keyboard or the OS's virtual keyboard, shown
/// where the platform has one.</item>
/// </list>
/// </remarks>
public partial class ClipReportPopup : CanvasLayer
{
    /// <summary>The playtester sent the popup: <paramref name="message"/> is empty for "No message".</summary>
    [Signal]
    public delegate void SubmittedEventHandler(string message);

    /// <summary>The popup closed (after sending, or when the report it showed was finished).</summary>
    [Signal]
    public delegate void ClosedEventHandler();

    const double CloseAfterSeconds = 2;

    Label _state, _folder;
    TextEdit _text;
    Button _send, _noMessage, _close;
    bool _submitted;
    int _opened; // counts Open() calls, so a close timer only closes the popup it was started for

    public TextEdit Text => _text;
    public Button SendButton => _send;
    public Button NoMessageButton => _noMessage;
    public Button CloseButton => _close;
    public bool IsOpen => Visible;

    public ClipReportPopup()
    {
        Layer = 128;
        ProcessMode = ProcessModeEnum.Always;
        Visible = false;

        // A dim backdrop keeps the text readable over any game.
        var backdrop = new ColorRect { Color = new Color(0, 0, 0, 0.55f), MouseFilter = Control.MouseFilterEnum.Stop };
        backdrop.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(backdrop);
        var center = new CenterContainer();
        center.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(center);
        var panel = new PanelContainer();
        center.AddChild(panel);
        var margin = new MarginContainer();
        foreach (var side in new[] { "left", "right", "top", "bottom" })
            margin.AddThemeConstantOverride($"margin_{side}", 16);
        panel.AddChild(margin);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 10);
        margin.AddChild(box);

        box.AddChild(new Label { Text = "Report what happened" });
        _state = new Label { Modulate = new Color(1, 1, 1, 0.7f) };
        box.AddChild(_state);
        _text = new TextEdit
        {
            CustomMinimumSize = new Vector2(520, 160),
            PlaceholderText = "What happened? What did you expect?",
            WrapMode = TextEdit.LineWrappingMode.Boundary,
            TabInputMode = false,
        };
        box.AddChild(_text);

        var buttons = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.End };
        buttons.AddThemeConstantOverride("separation", 8);
        box.AddChild(buttons);
        _noMessage = new Button { Text = "No message" };
        _send = new Button { Text = "Send  (Ctrl+Enter)" };
        _close = new Button { Text = "Close", Visible = false };
        buttons.AddChild(_noMessage);
        buttons.AddChild(_send);
        buttons.AddChild(_close);
        _folder = new Label { Visible = false, AutowrapMode = TextServer.AutowrapMode.Arbitrary, CustomMinimumSize = new Vector2(520, 0) };
        box.AddChild(_folder);

        _send.Pressed += () => Submit(_text.Text);
        _noMessage.Pressed += () => Submit("");
        _close.Pressed += Close;
    }

    public override void _Ready()
    {
        // Up from the buttons goes back to the text box.
        _send.FocusNeighborTop = _send.GetPathTo(_text);
        _noMessage.FocusNeighborTop = _noMessage.GetPathTo(_text);
    }

    /// <summary>Shows the popup with an empty message and focus in the text box.</summary>
    public void Open()
    {
        _submitted = false;
        _opened++;
        _text.Text = "";
        _text.Editable = true;
        _text.Visible = _send.Visible = _noMessage.Visible = true;
        _close.Visible = _folder.Visible = false;
        SetClipState("Saving the last seconds of play…");
        Visible = true;
        _text.GrabFocus();
        if (DisplayServer.HasFeature(DisplayServer.Feature.VirtualKeyboard))
            DisplayServer.VirtualKeyboardShow("", new Rect2());
    }

    /// <summary>The line under the title: the clip's save state.</summary>
    public void SetClipState(string text) => _state.Text = text;

    /// <summary>The report is written: shows where, and closes after a moment (or on Close).</summary>
    public void ShowSaved(string folder, Error error)
    {
        _folder.Text = error == Error.Ok
            ? $"Saved to {ProjectSettings.GlobalizePath(folder)}"
            : $"Saved with problems ({error}) to {ProjectSettings.GlobalizePath(folder)}";
        _folder.Visible = true;
        _close.Visible = true;
        _close.GrabFocus();
        int opened = _opened;
        GetTree().CreateTimer(CloseAfterSeconds, processAlways: true).Timeout += () =>
        {
            if (IsInstanceValid(this) && _submitted && _opened == opened) Close();
        };
    }

    public void Close()
    {
        if (!Visible) return;
        Visible = false;
        if (DisplayServer.HasFeature(DisplayServer.Feature.VirtualKeyboard))
            DisplayServer.VirtualKeyboardHide();
        EmitSignal(SignalName.Closed);
    }

    void Submit(string message)
    {
        if (_submitted) return;
        _submitted = true;
        _text.Editable = false;
        _text.Visible = _send.Visible = _noMessage.Visible = false;
        _close.Visible = true;
        _close.GrabFocus();
        EmitSignal(SignalName.Submitted, message);
    }

    bool CaretOnLastLine() =>
        _text.GetCaretLine() >= _text.GetLineCount() - 1
        && _text.GetCaretWrapIndex() >= _text.GetLineWrapCount(_text.GetCaretLine());

    public override void _Input(InputEvent e)
    {
        if (!Visible || !e.IsPressed() || e.IsEcho()) return;
        if (!_submitted && e is InputEventKey { Keycode: Key.Enter or Key.KpEnter, CtrlPressed: true })
            Submit(_text.Text);
        else if (e.IsAction("ui_cancel"))
        {
            if (_submitted) Close();
            else Submit("");
        }
        else if (e.IsAction("ui_down") && _text.HasFocus() && (e is not InputEventKey || CaretOnLastLine()))
            // A controller's d-pad never moves the caret (the text box takes only the keyboard's caret
            // actions), so it leaves the box at once; the keyboard's Down leaves from the last line.
            _send.GrabFocus();
        else
            return;
        GetViewport().SetInputAsHandled();
    }
}
