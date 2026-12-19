using System;
using System.Collections.Generic;
using Godot;
using Godoodads.Clip.Core;

namespace Godoodads.Clip;

/// <summary>
/// The autoload <c>Godooclip</c> (brief godooclip §4.4): owns the <see cref="ClipRecorder"/> and turns a
/// trigger into a report folder <c>&lt;report_folder&gt;/&lt;yyyyMMdd_HHmmss&gt;/</c> holding <c>clip.avi</c>,
/// <c>message.txt</c> and any files the game adds.
/// </summary>
/// <remarks>
/// <para>The game decides the trigger and calls <see cref="Report"/> (default popup) or
/// <see cref="SendReport"/> (its own UI). The clip is cut at the call, so it ends at the moment of the
/// trigger, not after the typing. The game also decides about pausing: <see cref="PopupOpened"/> and
/// <see cref="PopupClosed"/> tell it, or <see cref="PauseTree"/> lets the popup pause the tree.</para>
/// <para>Extra files: handlers of <see cref="ReportCollecting"/> write into the folder (a save game, a log)
/// before <c>message.txt</c> is written. <see cref="SetReportText"/> adds lines to every
/// <c>message.txt</c> (level, player position, build).</para>
/// <para>Recording starts by itself only when <c>godooclip/enabled</c> is on (default off); otherwise the
/// game calls <see cref="StartRecording"/>, for example from a debug menu, and <see cref="StopRecording"/>.
/// While nothing records, <see cref="Report"/> returns Unavailable.</para>
/// <para>An exported build records only with the feature tag <c>godooclip/feature_tag</c> (default
/// <c>playtest</c>); in a release export both ways start nothing. Editor runs always may record.</para>
/// <para>Not a GlobalClass, so GDScript reaches it by its autoload name <c>Godooclip</c>; C# uses
/// <see cref="Instance"/>.</para>
/// </remarks>
public partial class ClipReporter : Node
{
    public const string AutoloadName = "Godooclip";
    public const string ClipFileName = "clip.avi";
    public const string MessageFileName = "message.txt";

    /// <summary>A report folder was created; write extra files into it now (<c>message.txt</c> follows).</summary>
    [Signal]
    public delegate void ReportCollectingEventHandler(string folder);

    /// <summary>A report is complete: <paramref name="error"/> is Ok, or the clip's or the text's error.</summary>
    [Signal]
    public delegate void ReportSavedEventHandler(string folder, Error error);

    /// <summary>
    /// The recorder stopped by itself (the encoder failed); <paramref name="message"/> says why.
    /// <see cref="IsRecording"/> is false from now on; <see cref="StartRecording"/> starts a new recorder.
    /// </summary>
    [Signal]
    public delegate void RecordingFailedEventHandler(string message);

    [Signal]
    public delegate void PopupOpenedEventHandler();

    [Signal]
    public delegate void PopupClosedEventHandler();

    readonly List<KeyValuePair<string, string>> _texts = new();
    readonly ReportFlow _flow = new();
    ClipReportPopup _popup;
    bool _pausedByPopup;

    /// <summary>The autoload, or null when it is not in the tree.</summary>
    public static ClipReporter Instance { get; private set; }

    /// <summary>The recorder, or null while not recording. After a failure it stays until <see cref="StartRecording"/>
    /// or <see cref="StopRecording"/>, so a report can still save what it recorded before.</summary>
    public ClipRecorder Recorder { get; private set; }

    /// <summary>The default popup (created on the first <see cref="Report"/>).</summary>
    public ClipReportPopup Popup => _popup;

    /// <summary>Pause the tree while the popup is open (default off: the game decides).</summary>
    [Export] public bool PauseTree { get; set; }

    /// <summary>True from <see cref="Report"/> or <see cref="SendReport"/> until <see cref="ReportSaved"/>.</summary>
    public bool IsReporting => _flow.IsPending;

    public ClipReporter()
    {
        ProcessMode = ProcessModeEnum.Always;
    }

    public override void _EnterTree()
    {
        Instance ??= this;
    }

    public override void _Ready()
    {
        if (ProjectSettings.GetSetting(ClipSettings.EnabledKey, ClipSettings.DefaultEnabled).AsBool())
            StartRecording();
    }

    /// <summary>
    /// True while a recorder runs (from <c>godooclip/enabled</c> or <see cref="StartRecording"/>) and has not
    /// failed (<see cref="RecordingFailed"/>).
    /// </summary>
    public bool IsRecording => Recorder != null && Recorder.FailureMessage == null;

    /// <summary>
    /// Starts recording (a new <see cref="ClipRecorder"/>; the ring starts empty). Nothing happens when it
    /// already records, or in an exported build without the feature tag. After a failure it replaces the
    /// failed recorder (dropping what that one still held), except while a report is in progress, which
    /// still saves from it. Under Compatibility the recorder turns itself off with its warning.
    /// </summary>
    public void StartRecording()
    {
        if (Recorder != null)
        {
            if (Recorder.FailureMessage == null || _flow.IsPending) return;
            StopRecording();
        }
        // An exported build without the feature tag (a release export) records nothing (brief §4.5).
        string tag = ProjectSettings.GetSetting(ClipSettings.FeatureTagKey, ClipSettings.DefaultFeatureTag).AsString();
        if (!ExportChoice.MayRecord(OS.HasFeature("editor"), tag, OS.HasFeature)) return;
        Recorder = new ClipRecorder { Name = "ClipRecorder" };
        Recorder.ClipSaved += OnClipSaved;
        Recorder.RecorderFailed += OnRecorderFailed;
        AddChild(Recorder);
    }

    /// <summary>
    /// Stops recording: the encoder ends and the buffered clip is dropped. Returns Busy while a report is in
    /// progress (its clip is still being saved), else Ok.
    /// </summary>
    public Error StopRecording()
    {
        if (_flow.IsPending) return Error.Busy;
        if (Recorder == null) return Error.Ok;
        var recorder = Recorder;
        Recorder = null;
        RemoveChild(recorder); // _ExitTree stops the encoder (and waits for a save of its own)
        recorder.QueueFree();
        return Error.Ok;
    }

    public override void _ExitTree()
    {
        // The recorder (a child) has left the tree first and waited for its save, but its ClipSaved is
        // deferred and never arrives now: a message already sent is still written (review finding 4).
        var left = _flow.Abandon();
        if (left != null) WriteReport(left);
        if (Instance == this) Instance = null;
    }

    /// <summary>
    /// Adds a <c>key: value</c> line to every <c>message.txt</c> from now on, replacing an earlier value for
    /// the key; an empty value removes it.
    /// </summary>
    public void SetReportText(string key, string value)
    {
        int i = _texts.FindIndex(p => p.Key == key);
        if (string.IsNullOrEmpty(value))
        {
            if (i >= 0) _texts.RemoveAt(i);
        }
        else if (i >= 0) _texts[i] = new(key, value);
        else _texts.Add(new(key, value));
    }

    /// <summary>
    /// Cuts the clip now into a new report folder and opens the popup for a message. Returns Busy while a
    /// report is in progress and Unavailable while nothing is buffered (then no folder is made).
    /// </summary>
    public Error Report() => Start(null);

    /// <summary>As <see cref="Report"/>, with the message given and no popup.</summary>
    public Error SendReport(string message) => Start(message ?? "");

    Error Start(string message)
    {
        if (Recorder == null) return Error.Unavailable;
        if (_flow.IsPending || Recorder.IsSaving) return Error.Busy;
        string root = ClipSettings.SanitizeReportFolder(
            ProjectSettings.GetSetting(ClipSettings.ReportFolderKey, ClipSettings.DefaultReportFolder).AsString());
        string folder = ReportFolder.Unique(root, ReportFolder.Name(DateTime.Now),
            p => DirAccess.DirExistsAbsolute(ProjectSettings.GlobalizePath(p)));
        string clip = $"{folder}/{ClipFileName}";
        var err = Recorder.SaveClip(clip);
        if (err != Error.Ok)
        {
            DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(folder)); // in case it was made; fails when not
            return err;
        }
        _flow.Begin(folder, clip, message, Recorder.FailureMessage);
        if (message == null) OpenPopup();
        return Error.Ok;
    }

    void OpenPopup()
    {
        if (_popup == null)
        {
            _popup = new ClipReportPopup { Name = "ReportPopup" };
            AddChild(_popup);
            _popup.Submitted += OnSubmitted;
            _popup.Closed += OnPopupClosed;
        }
        if (PauseTree && !GetTree().Paused)
        {
            GetTree().Paused = true;
            _pausedByPopup = true;
        }
        _popup.Open();
        EmitSignal(SignalName.PopupOpened);
    }

    void OnPopupClosed()
    {
        if (_pausedByPopup)
        {
            GetTree().Paused = false;
            _pausedByPopup = false;
        }
        EmitSignal(SignalName.PopupClosed);
    }

    void OnSubmitted(string message)
    {
        if (!_flow.IsPending) return;
        if (!_flow.ClipDone) _popup.SetClipState("Saving the clip…");
        Finish(_flow.OnMessage(message));
    }

    void OnRecorderFailed(string message)
    {
        EmitSignal(SignalName.RecordingFailed, message);
    }

    void OnClipSaved(string path, Error error)
    {
        if (!_flow.IsPending || path != _flow.ClipPath) return;
        _popup?.SetClipState(error == Error.Ok ? "Clip saved." : $"The clip could not be saved ({error}).");
        Finish(_flow.OnClipSaved(path, error));
    }

    void Finish(ReportFlow.Finished report)
    {
        if (report == null) return;
        EmitSignal(SignalName.ReportCollecting, report.Folder);
        var error = WriteReport(report);
        if (_popup != null && _popup.IsOpen) _popup.ShowSaved(report.Folder, error);
        EmitSignal(SignalName.ReportSaved, report.Folder, (int)error);
    }

    Error WriteReport(ReportFlow.Finished report)
    {
        string clip = ProjectSettings.GlobalizePath($"{report.Folder}/{ClipFileName}");
        var fields = new List<KeyValuePair<string, string>>
        {
            new("time", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")),
            new("project", ProjectSettings.GetSetting("application/config/name").AsString()),
            new("version", ProjectSettings.GetSetting("application/config/version").AsString()),
            // On Linux the version alias is the kernel build string: the distribution says more.
            new("os", OS.GetName() == "Linux" ? $"Linux, {OS.GetDistributionName()}" : $"{OS.GetName()} {OS.GetVersionAlias()}"),
            new("godot", Engine.GetVersionInfo()["string"].AsString()),
            new("clip", ReportFlow.ClipField(report, ClipFileName, System.IO.File.Exists(clip))),
            new("recorder", ReportFlow.RecorderField(report.RecorderFailure)),
        };
        fields.RemoveAll(f => string.IsNullOrEmpty(f.Value));
        fields.AddRange(_texts);
        string text = ReportText.Build(report.Message, fields);

        Error error = report.ClipKnown ? report.ClipError : Error.Ok;
        using (var file = FileAccess.Open($"{report.Folder}/{MessageFileName}", FileAccess.ModeFlags.Write))
        {
            if (file == null) error = FileAccess.GetOpenError();
            else file.StoreString(text);
        }
        if (error != Error.Ok)
            GD.PushError($"godooclip: the report in '{ProjectSettings.GlobalizePath(report.Folder)}' is incomplete ({error}).");
        return error;
    }
}
