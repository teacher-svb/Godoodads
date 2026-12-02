using Godot;
using Godoodads.Flip;

namespace Godoodads.Demo.Flip;

/// <summary>
/// The godooflip demo (brief godooflip §7 M4): a game (a spinning cube) and a journal in a reading panel.
/// The *Journal* button or J opens the panel, pauses the tree and opens the book; Close, Escape (the
/// book's close action) or the last page closing it hides the panel and resumes the game once the book's
/// <see cref="FlipBook.Closed"/> arrives. The book never frees itself or changes scene (§4.4).
/// Pages are built in code from <see cref="JournalPages"/>; the art and sounds are made at load.
/// </summary>
public partial class JournalDemo : Node
{
    private FlipBook _book;
    private CanvasLayer _reader;
    private int _added;

    /// <summary>True while the reading panel shows.</summary>
    public bool IsReading => _reader.Visible;

    public FlipBook Book => _book;

    public override async void _Ready()
    {
        _book = GetNode<FlipBook>("%FlipBook");
        _reader = GetNode<CanvasLayer>("%Reader");
        _reader.Visible = false;

        var style = new FlipBookStyle
        {
            TurnDuration = 0.6f,
            SheetThickness = 1.5f,
            CoverThickness = 5,
            CoverOverhang = 10,
            SpineWidth = 14,
            PageTurnSound = DemoSounds.Rustle(0.28f, seed: 1),
            CoverOpenSound = DemoSounds.Thump(0.18f, 0.5f),
            CoverCloseSound = DemoSounds.Thump(0.22f, 0.8f),
        };
        _book.Style = style;
        int number = 1;
        foreach (var entry in JournalPages.Start)
            _book.AddChild(JournalPages.Page(entry, number++));

        _book.Closed += _ => FinishReading();
        GetNode<Button>("%JournalButton").Pressed += OpenJournal;
        GetNode<Button>("%Back").Pressed += () => _book.Previous();
        GetNode<Button>("%Next").Pressed += () => _book.Next();
        GetNode<Button>("%AddEntry").Pressed += AddEntry;
        GetNode<Button>("%Close").Pressed += CloseJournal;

        // The covers render over the next frames; lay the book out again once they are there.
        await JournalArt.Apply(this, style);
        if (IsInstanceValid(_book))
            _book.Style = style;
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (!IsReading && e is InputEventKey { Pressed: true, Echo: false, Keycode: Key.J })
        {
            OpenJournal();
            GetViewport().SetInputAsHandled();
        }
    }

    /// <summary>Shows the panel, pauses the game and opens the book on its first spread.</summary>
    public void OpenJournal()
    {
        if (IsReading)
            return;
        _reader.Visible = true;
        GetTree().Paused = true;
        _book.Open();
    }

    /// <summary>Closes the book to the front; the panel hides when it has closed.</summary>
    public void CloseJournal()
    {
        if (!_book.IsOpen && !_book.IsTurning)
            FinishReading();
        else
            _book.Close(toFront: true);
    }

    /// <summary>A new entry from the game: it becomes the last page, even while the journal is open (§4.1).</summary>
    public void AddEntry()
    {
        _added++;
        var entry = new JournalPages.Entry($"{15 + _added} March", $"Entry {_added}",
            "Written while you were reading: the game adds a child Control to the book, and it becomes the last page.");
        // Numbered from the entries, not PageCount: a page added at run time is adopted a moment later.
        _book.AddChild(JournalPages.Page(entry, JournalPages.Start.Count + _added));
    }

    private void FinishReading()
    {
        _reader.Visible = false;
        GetTree().Paused = false;
    }
}
