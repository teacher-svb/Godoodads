using System;
using System.Linq;
using Godot;
using Godoodads.Scribe.Core;

namespace Godoodads.Scribe;

/// <summary>
/// A <see cref="RichTextLabel"/> that shows a text file, or typed text, converted to BBCode (brief godooscribe
/// §4.4). It converts when it enters the tree and when one of its properties changes; the editor shows the result
/// too. The converted text is not saved in the scene, so don't set <see cref="RichTextLabel.Text"/> yourself.
/// <para>
/// A click on a link emits <see cref="LinkClicked"/>, and opens the address in the browser when it is a web address
/// and <see cref="OpenWebLinks"/> is on (§4.5).
/// </para>
/// </summary>
[Tool]
[GlobalClass]
[Icon("res://addons/godooscribe/Editor/scribe_label.svg")]
public partial class ScribeLabel : RichTextLabel
{
    /// <summary>A link was clicked. Emitted for every address, also when it opens in the browser.</summary>
    [Signal]
    public delegate void LinkClickedEventHandler(string address);

    private string _textFile = "";
    private string _sourceText = "";
    private string _format = "md";
    private TextFormatOptions _options;
    private string _hoveredAddress = "";

    /// <summary>The file to show; its extension decides the format. It wins over <see cref="SourceText"/>.</summary>
    [Export(PropertyHint.File)]
    public string TextFile
    {
        get => _textFile;
        set { _textFile = value ?? ""; Refresh(); }
    }

    /// <summary>Typed text, shown when there is no <see cref="TextFile"/>.</summary>
    [Export(PropertyHint.MultilineText)]
    public string SourceText
    {
        get => _sourceText;
        set { _sourceText = value ?? ""; Refresh(); }
    }

    /// <summary>The format of <see cref="SourceText"/>, as a file extension such as <c>md</c>.</summary>
    [Export]
    public string Format
    {
        get => _format;
        set { _format = value ?? ""; Refresh(); }
    }

    /// <summary>The format's options, for example <see cref="MarkdownOptions"/>; empty: its defaults.</summary>
    [Export]
    public TextFormatOptions Options
    {
        get => _options;
        set
        {
            var refresh = new Callable(this, MethodName.Refresh);
            if (_options != null && _options.IsConnected(Resource.SignalName.Changed, refresh))
                _options.Disconnect(Resource.SignalName.Changed, refresh);
            _options = value;
            // After a rebuild in the editor the connection can still exist while the field is empty.
            if (_options != null && !_options.IsConnected(Resource.SignalName.Changed, refresh))
                _options.Connect(Resource.SignalName.Changed, refresh);
            Refresh();
        }
    }

    /// <summary>
    /// A click on an http or https link opens it in the browser. Off, a click only emits <see cref="LinkClicked"/>:
    /// use that for text the project didn't write, such as text from players.
    /// </summary>
    [Export]
    public bool OpenWebLinks { get; set; } = true;

    public override void _Ready()
    {
        ConnectOnce(RichTextLabel.SignalName.MetaClicked, MethodName.OnMetaClicked);
        ConnectOnce(RichTextLabel.SignalName.MetaHoverStarted, MethodName.OnMetaHoverStarted);
        ConnectOnce(RichTextLabel.SignalName.MetaHoverEnded, MethodName.OnMetaHoverEnded);
        Refresh();
    }

    /// <summary>Reads the file again and converts it, for example after the file changed.</summary>
    public void Refresh()
    {
        if (!IsNodeReady())
            return;
        string bbcode = Convert(out string problem);
        if (problem != null)
            GD.PushError($"ScribeLabel '{Name}': {problem}");
        BbcodeEnabled = true;
        if (Text != bbcode)   // with the same text, the pointer can still be on a link
        {
            _hoveredAddress = "";
            Text = bbcode;
        }
        UpdateConfigurationWarnings();
    }

    /// <summary>Opens a web address in the browser. Override it to do something else, such as asking first.</summary>
    protected virtual void OpenInBrowser(string webAddress) => OS.ShellOpen(webAddress);

    public override void _Notification(int what)
    {
        // The file may have been edited in another program.
        if (what == NotificationApplicationFocusIn && Engine.IsEditorHint() && _textFile.Length > 0)
            Refresh();
    }

    public override void _ValidateProperty(Godot.Collections.Dictionary property)
    {
        string name = property["name"].AsString();
        if (name == RichTextLabel.PropertyName.Text || name == RichTextLabel.PropertyName.BbcodeEnabled)
            property["usage"] = (int)PropertyUsageFlags.None;   // the converted text: neither saved nor edited
        else if (name == PropertyName.TextFile)
            property["hint_string"] = string.Join(",", TextFormats.Extensions.Select(extension => $"*.{extension}"));
        else if (name == PropertyName.Format)
        {
            property["hint"] = (int)PropertyHint.Enum;
            property["hint_string"] = string.Join(",", TextFormats.Extensions);
        }
    }

    public override string[] _GetConfigurationWarnings()
    {
        Convert(out string problem);
        return problem == null ? Array.Empty<string>() : new[] { problem };
    }

    // The link text can say anything, so the tooltip shows where the link really goes.
    public override string _GetTooltip(Vector2 atPosition) => _hoveredAddress.Length > 0 ? _hoveredAddress : TooltipText;

    private string Convert(out string problem)
    {
        problem = null;
        bool fromFile = _textFile.Length > 0;
        string extension = fromFile ? _textFile.GetExtension() : _format;
        var defaults = TextFormats.DefaultOptions(extension);
        if (defaults == null)
        {
            problem = $"{(fromFile ? $"'{_textFile}'" : "the typed text")} has the unknown format '{extension}'. Known: {string.Join(", ", TextFormats.Extensions)}.";
            return "";
        }

        string text = _sourceText;
        if (fromFile)
        {
            using var file = FileAccess.Open(_textFile, FileAccess.ModeFlags.Read);
            if (file == null)
            {
                problem = $"can't read '{_textFile}' ({FileAccess.GetOpenError()})."
                    + (OS.HasFeature("template") ? " When the game was exported, was the project built first, and godooscribe enabled in Project Settings > Plugins?" : "");
                return "";
            }
            text = file.GetAsText();
        }

        var options = _options ?? defaults;
        if (!defaults.GetType().IsInstanceOfType(options))
        {
            problem = $"the options are {options.GetType().Name}, but the format '{extension}' uses {defaults.GetType().Name}. Its defaults are used.";
            options = defaults;
        }
        return options.CreateConverter().Convert(text);
    }

    private void ConnectOnce(StringName signal, StringName method)
    {
        var callable = new Callable(this, method);
        if (!IsConnected(signal, callable))
            Connect(signal, callable);
    }

    private void OnMetaHoverStarted(Variant meta) => _hoveredAddress = LinkPolicy.Display(meta.AsString());

    private void OnMetaHoverEnded(Variant meta) => _hoveredAddress = "";

    private void OnMetaClicked(Variant meta)
    {
        if (Engine.IsEditorHint())
            return;
        string address = meta.AsString();
        EmitSignal(SignalName.LinkClicked, address);
        if (OpenWebLinks && LinkPolicy.IsWebAddress(address, out string webAddress))
            OpenInBrowser(webAddress);
    }
}
