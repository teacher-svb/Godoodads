using Godot;
using Godoodads.Scribe;

namespace Godoodads.Demo.Scribe;

/// <summary>
/// The godooscribe demo: a text file on the left, typed text that is converted while you type on the right, and the
/// last clicked link at the bottom. Links in the typed text only emit the signal, as for text from players.
/// </summary>
public partial class ScribeDemo : Control
{
    public override void _Ready()
    {
        var typed = GetNode<ScribeLabel>("%Typed");
        var editor = GetNode<TextEdit>("%Editor");
        editor.Text = typed.SourceText;
        editor.TextChanged += () => typed.SourceText = editor.Text;

        var clicked = GetNode<Label>("%Clicked");
        GetNode<ScribeLabel>("%File").LinkClicked += address => clicked.Text = $"Clicked: {address}";
        typed.LinkClicked += address => clicked.Text = $"Clicked: {address} (signal only)";
    }
}
