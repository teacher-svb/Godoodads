using Godot;

namespace Godoodads.Clip.Core;

/// <summary>
/// The decisions of one report (brief godooclip §4.4): a report is complete when both its clip has been
/// saved and the playtester's message is there, in either order. At most one report runs at a time.
/// Main-thread only; the engine side (<c>ClipReporter</c>) writes the files and emits the signals.
/// </summary>
public sealed class ReportFlow
{
    /// <summary>A report ready to write. <paramref name="ClipKnown"/> is false when it was abandoned before the
    /// clip's save reported back (the game quit).</summary>
    public sealed record Finished(string Folder, string Message, Error ClipError, bool ClipKnown);

    string _folder, _clipPath, _message;
    bool _clipDone;
    Error _clipError;

    public bool IsPending => _folder != null;
    public string Folder => _folder;
    public string ClipPath => _clipPath;
    public bool ClipDone => _clipDone;
    public bool HasMessage => _message != null;

    /// <summary>Starts a report; <paramref name="message"/> null means it follows from the popup. False while
    /// another report is pending.</summary>
    public bool Begin(string folder, string clipPath, string message)
    {
        if (IsPending) return false;
        _folder = folder;
        _clipPath = clipPath;
        _message = message;
        _clipDone = false;
        _clipError = Error.Ok;
        return true;
    }

    /// <summary>The playtester's message (empty for none). Returns the finished report, or null.</summary>
    public Finished OnMessage(string message)
    {
        if (!IsPending || _message != null) return null;
        _message = message ?? "";
        return TryFinish();
    }

    /// <summary>A clip save reported back. Saves of other paths are ignored. Returns the finished report, or null.</summary>
    public Finished OnClipSaved(string path, Error error)
    {
        if (!IsPending || _clipDone || path != _clipPath) return null;
        _clipDone = true;
        _clipError = error;
        return TryFinish();
    }

    /// <summary>
    /// The host goes away (quit, freed): ends the pending report. Returns it when the message is there, so
    /// the text is not lost, else null.
    /// </summary>
    public Finished Abandon()
    {
        if (!IsPending) return null;
        var finished = _message == null ? null : new Finished(_folder, _message, _clipError, _clipDone);
        _folder = null;
        return finished;
    }

    /// <summary>The <c>clip</c> line of <c>message.txt</c>.</summary>
    public static string ClipField(Finished report, string clipFileName, bool clipFileExists)
    {
        if (!report.ClipKnown)
            return clipFileExists ? $"{clipFileName} (finished while the game quit)" : "missing (the game quit while saving)";
        return report.ClipError == Error.Ok ? clipFileName : $"failed ({report.ClipError})";
    }

    Finished TryFinish()
    {
        if (!_clipDone || _message == null) return null;
        var finished = new Finished(_folder, _message, _clipError, true);
        _folder = null;
        return finished;
    }
}
