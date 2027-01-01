using Godot;
using Godoodads.Flip.Core;

namespace Godoodads.Demo.Flip;

/// <summary>
/// M1 review aid: draws the turning page from <see cref="PageBend"/> as a wireframe, green where its
/// front faces the viewer and blue where its back does. A slider sets the progress; Play loops it.
/// </summary>
public partial class BendPreview : Control
{
    private static readonly Vector2 PageSize = new(320, 440);
    private const int Columns = 24, Rows = 12;

    private float _progress = 0.35f;
    private bool _playing;
    private TurnDirection _direction = TurnDirection.Forward;
    private TurnShape _shape = TurnShape.Default;
    private HSlider _slider;
    private Label _readout;

    public override void _Ready()
    {
        var bar = new HBoxContainer { Position = new Vector2(16, 16) };
        AddChild(bar);

        _slider = new HSlider { MinValue = 0, MaxValue = 1, Step = 0.001, Value = _progress, CustomMinimumSize = new Vector2(320, 0) };
        _slider.ValueChanged += v => { _progress = (float)v; QueueRedraw(); };
        bar.AddChild(new Label { Text = "Progress" });
        bar.AddChild(_slider);

        var play = new CheckButton { Text = "Play" };
        play.Toggled += on => _playing = on;
        bar.AddChild(play);

        var direction = new OptionButton();
        direction.AddItem("Forward");
        direction.AddItem("Backward");
        direction.ItemSelected += i => { _direction = (TurnDirection)(int)i; QueueRedraw(); };
        bar.AddChild(direction);

        var curl = new OptionButton();
        curl.AddItem("Top first");
        curl.AddItem("Bottom first");
        curl.AddItem("Straight");
        curl.ItemSelected += i => { _shape = _shape with { Curl = (CurlMode)(int)i }; QueueRedraw(); };
        bar.AddChild(curl);

        AddSpin(bar, "Bend", 0, 3, _shape.PeakBend, v => _shape = _shape with { PeakBend = v });
        AddSpin(bar, "Delay", 0, TurnShape.MaxRowDelay, _shape.RowDelay, v => _shape = _shape with { RowDelay = v });
        AddSpin(bar, "Lift", 0, 0.5f, _shape.Lift, v => _shape = _shape with { Lift = v });

        _readout = new Label { Position = new Vector2(16, 56) };
        AddChild(_readout);
    }

    private void AddSpin(HBoxContainer bar, string label, float min, float max, float value, System.Action<float> set)
    {
        var spin = new SpinBox { MinValue = min, MaxValue = max, Step = 0.05, Value = value, Format = label + " %s", CustomMinimumSize = new Vector2(130, 0) };
        spin.ValueChanged += v => { set((float)v); QueueRedraw(); };
        bar.AddChild(spin);
    }

    public override void _Process(double delta)
    {
        if (!_playing)
            return;
        _progress = (_progress + (float)delta / 1.2f) % 1f;
        _slider.SetValueNoSignal(_progress);
        QueueRedraw();
    }

    public override void _Draw()
    {
        var spine = new Vector2(Size.X / 2, (Size.Y - PageSize.Y) / 2 + 40);
        var paper = new Color(0.35f, 0.33f, 0.3f);
        DrawRect(new Rect2(spine - new Vector2(PageSize.X, 0), PageSize), paper, false, 1);
        DrawRect(new Rect2(spine, PageSize), paper, false, 1);

        var points = new PagePoint[Columns + 1, Rows + 1];
        for (int j = 0; j <= Rows; j++)
        for (int i = 0; i <= Columns; i++)
            points[i, j] = PageBend.Project(new Vector2(i / (float)Columns, j / (float)Rows), PageSize, _progress, _direction, _shape);

        var front = new Color(0.3f, 0.85f, 0.35f);
        var back = new Color(0.35f, 0.55f, 1f);
        for (int j = 0; j <= Rows; j++)
        for (int i = 0; i <= Columns; i++)
        {
            var a = points[i, j];
            var colour = a.ShowsFront ? front : back;
            if (i < Columns)
                DrawLine(spine + a.Position, spine + points[i + 1, j].Position, colour, 1.5f, true);
            if (j < Rows)
                DrawLine(spine + a.Position, spine + points[i, j + 1].Position, colour, 1.5f, true);
        }
        _readout.Text = $"p = {_progress:0.000}   green: front faces the viewer, blue: back";
    }
}
