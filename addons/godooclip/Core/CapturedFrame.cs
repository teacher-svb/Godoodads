namespace Godoodads.Clip.Core;

/// <summary>
/// One read-back frame and the time its readback was requested, in seconds on the recorder's clock
/// (<see cref="ClipClock.Now"/>). The request time is when the game showed this picture, give or take a
/// frame, so the writer can measure how old the content of each sent frame is.
/// </summary>
public sealed class CapturedFrame
{
    public CapturedFrame(byte[] data, double captureSeconds)
    {
        Data = data;
        CaptureSeconds = captureSeconds;
    }

    public byte[] Data { get; }
    public double CaptureSeconds { get; }
}
