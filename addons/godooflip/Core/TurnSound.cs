namespace Godoodads.Flip.Core;

/// <summary>Which of the style's sounds a turn plays (brief godooflip §4.5).</summary>
public enum TurnSound
{
    None,
    Page,
    CoverOpen,
    CoverClose,
}

public static class TurnSounds
{
    /// <summary>
    /// The sound for <paramref name="turn"/>: none for an instant jump, cover open when it leaves a
    /// closed spread, cover close when it lands on one, the page sound otherwise.
    /// </summary>
    public static TurnSound For(Turn turn, Spreads spreads)
    {
        if (turn.Instant)
            return TurnSound.None;
        if (spreads.IsClosed(turn.From))
            return TurnSound.CoverOpen;
        if (spreads.IsClosed(turn.To))
            return TurnSound.CoverClose;
        return TurnSound.Page;
    }
}
