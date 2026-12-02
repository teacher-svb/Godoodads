using Godot;
using Godoodads.Flip;
using Godoodads.Flip.Core;

namespace Godoodads.Demo.Flip;

/// <summary>
/// Test bench for the board's manual checks: a FlipBook whose child nodes are a journal (formatted text
/// and one drawn page), Back / Next / Open / Close buttons, and a pause toggle that pauses the tree.
/// The arrow keys and Escape work through the book's input actions. *Pixel look* steps the turn at 12 fps
/// on a 6 × 3 grid. The sounds are made in code here, so
/// the repo holds no sound files.
/// </summary>
public partial class TestBench : Control
{
    public override void _Ready()
    {
        var book = GetNode<FlipBook>("%FlipBook");
        var style = book.Style ?? new FlipBookStyle();
        style.PageTurnSound ??= Rustle(0.28f, seed: 1);
        style.CoverOpenSound ??= Thump(0.18f, 0.5f);
        style.CoverCloseSound ??= Thump(0.22f, 0.8f);
        style.SheetThickness = 3; // the journal has only 4 sheets: thick paper, so the stacks show
        book.Style = style;
        var status = GetNode<Label>("%Status");

        void Show() => status.Text = $"Spread {book.CurrentSpread} of {book.Spreads.Count - 1}" + (GetTree().Paused ? "   (tree paused)" : "");
        book.TurnFinished += _ => Show();
        Show();

        GetNode<Button>("%Back").Pressed += () => book.Previous();
        GetNode<Button>("%Next").Pressed += () => book.Next();
        GetNode<Button>("%Open").Pressed += () => book.Open();
        GetNode<Button>("%CloseFront").Pressed += () => book.Close(toFront: true);
        GetNode<Button>("%CloseBack").Pressed += () => book.Close(toFront: false);
        GetNode<CheckButton>("%Pixel").Toggled += on =>
        {
            style.TurnFramesPerSecond = on ? 12 : 0;
            style.GridColumns = on ? 6 : PageGrid.DefaultColumns;
            style.GridRows = on ? 3 : PageGrid.DefaultRows;
            book.Style = style; // rebuilds the grid
        };
        GetNode<CheckButton>("%Pause").Toggled += on =>
        {
            GetTree().Paused = on;
            Show();
        };
    }

    private const int MixRate = 22050;

    /// <summary>Paper: low-passed noise that swells and fades.</summary>
    private static AudioStreamWav Rustle(float seconds, int seed)
    {
        var random = new RandomNumberGenerator { Seed = (ulong)seed };
        int n = (int)(seconds * MixRate);
        var samples = new float[n];
        float low = 0;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / n;
            low += 0.35f * (random.RandfRange(-1, 1) - low);
            samples[i] = low * 0.6f * Mathf.Sin(Mathf.Pi * t) * (1 - t);
        }
        return Wav(samples);
    }

    /// <summary>A cover: a short low thump with a little noise on the attack.</summary>
    private static AudioStreamWav Thump(float seconds, float loudness)
    {
        var random = new RandomNumberGenerator { Seed = 7 };
        int n = (int)(seconds * MixRate);
        var samples = new float[n];
        for (int i = 0; i < n; i++)
        {
            float time = (float)i / MixRate;
            float decay = Mathf.Exp(-time * 28);
            samples[i] = loudness * decay * (0.8f * Mathf.Sin(Mathf.Tau * 90 * time) + 0.2f * random.RandfRange(-1, 1) * Mathf.Exp(-time * 120));
        }
        return Wav(samples);
    }

    private static AudioStreamWav Wav(float[] samples)
    {
        var data = new byte[samples.Length * 2];
        for (int i = 0; i < samples.Length; i++)
        {
            short v = (short)(Mathf.Clamp(samples[i], -1, 1) * short.MaxValue);
            data[2 * i] = (byte)(v & 0xff);
            data[2 * i + 1] = (byte)((v >> 8) & 0xff);
        }
        return new AudioStreamWav { Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = MixRate, Data = data };
    }
}
