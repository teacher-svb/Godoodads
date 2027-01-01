namespace Godoodads.Tests.Scribe;

using System.Collections.Generic;
using Godot;
using GdUnit4;
using Godoodads.Scribe;
using Godoodads.Scribe.Core;
using static GdUnit4.Assertions;

/// <summary>Opens nothing: remembers what would have opened in the browser.</summary>
public partial class QuietScribeLabel : ScribeLabel
{
    public readonly List<string> Opened = new();
    protected override void OpenInBrowser(string webAddress) => Opened.Add(webAddress);
}

/// <summary>A format of a test's own (AC-1).</summary>
public partial class ShoutOptions : TextFormatOptions
{
    private sealed class Shout : ITextConverter
    {
        public string Convert(string text) => $"[b]{text.ToUpperInvariant()}[/b]";
    }

    public override ITextConverter CreateConverter() => new Shout();
}

/// <summary>A game's own variant of the Markdown options.</summary>
public partial class BigOptions : MarkdownOptions { }

// Brief godooscribe §4.3 to §4.5 (AC-1, AC-5 to AC-7).
[TestSuite]
public class ScribeLabelTests
{
    private const string File = "user://scribe_test.md";

    private static void Write(string path, string text)
    {
        using var file = FileAccess.Open(path, FileAccess.ModeFlags.Write);
        file.StoreString(text);
    }

    private static T InTree<T>(T label) where T : Node
    {
        ((SceneTree)Engine.GetMainLoop()).Root.AddChild(label);
        return AutoFree(label);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Typed_text_is_converted_and_follows_changes()
    {
        var label = InTree(new ScribeLabel { SourceText = "**a** [b]" });
        AssertThat(label.Text).IsEqual("[b]a[/b] [lb]b[rb]");
        AssertThat(label.GetParsedText()).IsEqual("a [b]");
        label.SourceText = "a\nb";
        AssertThat(label.Text).IsEqual("a b");
        var options = new MarkdownOptions { KeepLineBreaks = true };
        label.Options = options;
        AssertThat(label.Text).IsEqual("a\nb");
        options.KeepLineBreaks = false;
        AssertThat(label.Text).IsEqual("a b");
        label.Options = null;
        options.KeepLineBreaks = true;   // no longer this label's options
        AssertThat(label.Text).IsEqual("a b");
    }

    [TestCase]
    [RequireGodotRuntime]
    public void A_file_wins_over_typed_text_and_is_read_again_on_refresh()
    {
        Write(File, "# File");
        var label = InTree(new ScribeLabel { SourceText = "typed", TextFile = File });
        AssertThat(label.Text).IsEqual("[b]File[/b]");
        Write(File, "*new*");
        label.Refresh();
        AssertThat(label.Text).IsEqual("[i]new[/i]");
        label.TextFile = "";
        AssertThat(label.Text).IsEqual("typed");
    }

    [TestCase]
    [RequireGodotRuntime]
    public void A_missing_file_or_unknown_format_is_named_and_shows_nothing()
    {
        var label = InTree(new ScribeLabel { SourceText = "typed", TextFile = "res://no_such.md" });
        AssertThat(label.Text).IsEqual("");
        AssertThat(string.Join("", label._GetConfigurationWarnings())).Contains("res://no_such.md");
        label.TextFile = "res://project.godot";
        AssertThat(label.Text).IsEqual("");
        AssertThat(string.Join("", label._GetConfigurationWarnings())).Contains("'godot'").Contains("md");
        label.TextFile = "";
        AssertThat(label._GetConfigurationWarnings().Length).IsEqual(0);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Another_format_needs_no_change_to_the_first()
    {
        TextFormats.Register(".shout", () => new ShoutOptions());
        var label = InTree(new ScribeLabel { SourceText = "hey", Format = "shout" });
        AssertThat(label.Text).IsEqual("[b]HEY[/b]");
        label.Options = new MarkdownOptions();   // options of another format: said so, defaults used
        AssertThat(label.Text).IsEqual("[b]HEY[/b]");
        AssertThat(string.Join("", label._GetConfigurationWarnings())).Contains("MarkdownOptions").Contains("ShoutOptions");
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Options_can_be_a_subclass_and_already_connected()
    {
        var options = new BigOptions { BaseFontSize = 10 };
        var label = new ScribeLabel { SourceText = "# H" };
        var refresh = new Callable(label, ScribeLabel.MethodName.Refresh);
        options.Connect(Resource.SignalName.Changed, refresh);   // as after a rebuild in the editor
        InTree(label).Options = options;
        AssertThat(label.Text).IsEqual("[font_size=16][b]H[/b][/font_size]");
        AssertThat(label._GetConfigurationWarnings().Length).IsEqual(0);
        AssertThat(options.GetSignalConnectionList(Resource.SignalName.Changed).Count).IsEqual(1);
        options.BaseFontSize = 0;
        AssertThat(label.Text).IsEqual("[b]H[/b]");
    }

    [TestCase]
    [RequireGodotRuntime]
    public void The_saved_scene_has_the_source_and_not_the_converted_text()
    {
        var label = InTree(new ScribeLabel { Name = "Label", SourceText = "**source**", Options = new MarkdownOptions { BaseFontSize = 20 } });
        var packed = new PackedScene();
        AssertThat(packed.Pack(label)).IsEqual(Error.Ok);
        AssertThat(ResourceSaver.Save(packed, "user://scribe_test.tscn")).IsEqual(Error.Ok);
        string scene = FileAccess.GetFileAsString("user://scribe_test.tscn");
        AssertThat(scene).Contains("**source**").NotContains("[b]source").NotContains("bbcode_enabled");
        var loaded = InTree(ResourceLoader.Load<PackedScene>("user://scribe_test.tscn", null, ResourceLoader.CacheMode.Ignore).Instantiate<ScribeLabel>());
        AssertThat(loaded.Text).IsEqual("[b]source[/b]");
        AssertThat(((MarkdownOptions)loaded.Options).BaseFontSize).IsEqual(20);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void A_click_always_emits_and_opens_only_web_addresses()
    {
        var clicked = new List<string>();
        var label = InTree(new QuietScribeLabel { SourceText = "x" });
        label.LinkClicked += address => clicked.Add(address);
        foreach (string address in new[] { "https://example.org/a", "file:///etc/passwd", "res://a.md" })
            label.EmitSignal(RichTextLabel.SignalName.MetaClicked, address);
        AssertThat(string.Join(" ", clicked)).IsEqual("https://example.org/a file:///etc/passwd res://a.md");
        AssertThat(string.Join(" ", label.Opened)).IsEqual("https://example.org/a");
        label.OpenWebLinks = false;
        label.EmitSignal(RichTextLabel.SignalName.MetaClicked, "https://example.org/b");
        AssertThat(clicked.Count).IsEqual(4);
        AssertThat(label.Opened.Count).IsEqual(1);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void The_tooltip_shows_the_address_while_the_mouse_is_on_a_link()
    {
        var label = InTree(new ScribeLabel { SourceText = "x", TooltipText = "own" });
        AssertThat(label.GetTooltip()).IsEqual("own");
        label.EmitSignal(RichTextLabel.SignalName.MetaHoverStarted, "https://example.org");
        AssertThat(label.GetTooltip()).IsEqual("https://example.org/");   // the address as it opens
        label.Refresh();   // the same text: the mouse is still on the link
        AssertThat(label.GetTooltip()).IsEqual("https://example.org/");
        label.SourceText = "y";
        AssertThat(label.GetTooltip()).IsEqual("own");
        label.EmitSignal(RichTextLabel.SignalName.MetaHoverStarted, "https://\u202Eevil.org/gro.knab");
        AssertThat(label.GetTooltip()).IsEqual(@"https://\u202Eevil.org/gro.knab");
        label.EmitSignal(RichTextLabel.SignalName.MetaHoverEnded, "https://example.org");
        AssertThat(label.GetTooltip()).IsEqual("own");
    }

    [TestCase]
    [RequireGodotRuntime]
    public void An_image_address_can_not_run_a_script()
    {
        const string evil = "user://scribe_evil.tres", mark = "scribe_evil_ran";
        Write(evil, "[gd_resource type=\"Resource\" load_steps=2 format=3]\n\n[sub_resource type=\"GDScript\" id=\"1\"]\n"
            + $"script/source = \"extends Resource\nfunc _init():\n\tEngine.set_meta('{mark}', true)\n\"\n\n[resource]\nscript = SubResource(\"1\")\n");
        var label = InTree(new ScribeLabel { SourceText = $"see ![this]({evil}) end" });
        AssertThat(label.GetParsedText()).IsEqual("see this end");
        AssertThat(Engine.Singleton.HasMeta(mark)).IsFalse();
        ResourceLoader.Load(evil);   // the file is a real danger, so the check above means something
        AssertThat(Engine.Singleton.HasMeta(mark)).IsTrue();
        Engine.Singleton.RemoveMeta(mark);
    }

    // Godot's own reading of the tags, not only our strings: no address may swallow or add text (AC-4).
    [TestCase]
    [RequireGodotRuntime]
    public void Godot_shows_the_text_around_awkward_addresses()
    {
        var label = InTree(new ScribeLabel());
        foreach (var (markdown, shown) in new[]
        {
            ("[wiki](https://w.org/Conway's_Game) and [b](https://b.org) it's", "wiki and b it's"),
            ("[x](https://a\"b) \" tooltip=c [y](https://d)", "x \" tooltip=c y"),
            ("[x](https://a][b]evil) end", "x end"),
            ("<https://a'b> [c] `[d]`", "https://a'b [c] [d]"),
        })
        {
            label.SourceText = markdown;
            AssertThat(label.GetParsedText()).IsEqual(shown);
        }
    }
}
