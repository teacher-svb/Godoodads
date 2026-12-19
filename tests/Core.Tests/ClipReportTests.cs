using System;
using System.Collections.Generic;
using Godoodads.Clip.Core;
using Xunit;

namespace Godoodads.Tests;

public class ClipReportTests
{
    [Fact]
    public void FolderIsNamedByTimeAndMadeUnique()
    {
        Assert.Equal("20261218_090502", ReportFolder.Name(new DateTime(2026, 12, 18, 9, 5, 2)));
        var taken = new HashSet<string> { "user://playtest/a", "user://playtest/a_2" };
        Assert.Equal("user://playtest/a_3", ReportFolder.Unique("user://playtest/", "a", taken.Contains));
        Assert.Equal("user://playtest/b", ReportFolder.Unique("user://playtest", "b", taken.Contains));
        Assert.Equal("user://c", ReportFolder.Unique("user://", "c", taken.Contains));
        Assert.Equal("/c", ReportFolder.Unique("/", "c", taken.Contains));
    }

    [Fact]
    public void TextHoldsTheMessageThenOneLinePerField()
    {
        var fields = new List<KeyValuePair<string, string>>
        {
            new("time", "2026-12-18 09:05:02"),
            new("level", "Cave 2"),
        };
        Assert.Equal("The door did not open.\r\nTwice.\n".Replace("\r\n", "\n").TrimEnd() +
            "\n\n---\ntime: 2026-12-18 09:05:02\nlevel: Cave 2\n",
            ReportText.Build("  The door did not open.\r\nTwice.\n", fields));
    }

    [Fact]
    public void EmptyMessageAndAwkwardFields()
    {
        var fields = new List<KeyValuePair<string, string>>
        {
            new("note: a\nb", "line 1\r\nline 2\n"), // colon and break in the key, breaks in the value
            new(" ", "dropped"),                      // no key left
            new("empty", null),
        };
        Assert.Equal("(no message)\n\n---\nnote a b: line 1\n  line 2\nempty: \n",
            ReportText.Build("  \n ", fields));
        Assert.StartsWith(ReportText.NoMessage, ReportText.Build(null, []));
    }

    [Theory]
    [InlineData("", "user://playtest")]
    [InlineData("  ", "user://playtest")]
    [InlineData(null, "user://playtest")]
    [InlineData("user://reports/", "user://reports")]
    [InlineData("user://", "user://")]
    [InlineData("res:///", "res://")]
    [InlineData("/", "/")]
    [InlineData("/tmp/reports//", "/tmp/reports")]
    [InlineData("C:\\reports\\", "C:/reports")]
    [InlineData("C:/", "C:/")]
    public void ReportFolderSetting(string value, string expected) =>
        Assert.Equal(expected, ClipSettings.SanitizeReportFolder(value));
}

public class ClipReportFlowTests
{
    const string Folder = "user://playtest/a", Clip = "user://playtest/a/clip.avi";

    // clp-m3-recorder-failure: a report after the recorder stopped by itself names the failure.
    [Fact]
    public void TheRecorderFailureTravelsWithTheReport()
    {
        var flow = new ReportFlow();
        flow.Begin(Folder, Clip, null, "godooclip: the JPEG encoder stopped (IOException: disk full); not recording.\nsecond line");
        flow.OnMessage("froze");
        var done = flow.OnClipSaved(Clip, Godot.Error.Ok);
        Assert.Equal("godooclip: the JPEG encoder stopped (IOException: disk full); not recording.\nsecond line", done.RecorderFailure);

        flow.Begin(Folder, Clip, "quit early", "failed");
        Assert.Equal("failed", flow.Abandon().RecorderFailure);   // the quit path keeps it too

        flow.Begin(Folder, Clip, "fine");
        Assert.Null(flow.OnClipSaved(Clip, Godot.Error.Ok).RecorderFailure);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("  ", null)]
    [InlineData("encoder stopped", "stopped (encoder stopped)")]
    [InlineData("first line\r\nstderr: broken pipe", "stopped (first line)")]
    [InlineData("  padded \nmore", "stopped (padded)")]
    public void RecorderFieldNamesTheFirstLine(string failure, string expected) =>
        Assert.Equal(expected, ReportFlow.RecorderField(failure));

    [Fact]
    public void RecorderFieldIsCut()
    {
        string field = ReportFlow.RecorderField(new string('x', 500));
        Assert.Equal($"stopped ({new string('x', ReportFlow.MaxRecorderFieldLength - 1)}…)", field);
    }

    [Fact]
    public void MessageFirstThenClip()
    {
        var flow = new ReportFlow();
        Assert.True(flow.Begin(Folder, Clip, null));
        Assert.False(flow.Begin("user://playtest/b", "x", "y")); // one report at a time
        Assert.Null(flow.OnMessage("door"));
        Assert.Null(flow.OnMessage("again"));                    // only the first message counts
        Assert.Null(flow.OnClipSaved("user://clips/other.mp4", Godot.Error.Ok)); // another save
        var done = flow.OnClipSaved(Clip, Godot.Error.Ok);
        Assert.Equal(new ReportFlow.Finished(Folder, "door", Godot.Error.Ok, true), done);
        Assert.False(flow.IsPending);
        Assert.Null(flow.OnClipSaved(Clip, Godot.Error.Ok));
    }

    [Fact]
    public void ClipFirstThenMessageAndFailedClips()
    {
        var flow = new ReportFlow();
        flow.Begin(Folder, Clip, null);
        Assert.Null(flow.OnClipSaved(Clip, Godot.Error.Timeout));
        Assert.True(flow.ClipDone);
        var done = flow.OnMessage(null);
        Assert.Equal("", done.Message);
        Assert.Equal(Godot.Error.Timeout, done.ClipError);
        Assert.Equal("failed (Timeout)", ReportFlow.ClipField(done, "clip.avi", true));
        Assert.True(flow.Begin(Folder, Clip, "given")); // the next report can start
        Assert.NotNull(flow.OnClipSaved(Clip, Godot.Error.Ok)); // message given at the start: done at once
    }

    [Fact]
    public void AbandonKeepsASentMessage()
    {
        var flow = new ReportFlow();
        flow.Begin(Folder, Clip, null);
        Assert.Null(flow.Abandon()); // nothing typed yet: nothing to keep
        Assert.False(flow.IsPending);

        flow.Begin(Folder, Clip, null);
        flow.OnMessage("crash on load");
        var left = flow.Abandon();
        Assert.Equal(new ReportFlow.Finished(Folder, "crash on load", Godot.Error.Ok, false), left);
        Assert.Equal("clip.avi (finished while the game quit)", ReportFlow.ClipField(left, "clip.avi", true));
        Assert.Equal("missing (the game quit while saving)", ReportFlow.ClipField(left, "clip.avi", false));
        Assert.Equal("clip.avi", ReportFlow.ClipField(left with { ClipKnown = true }, "clip.avi", true));
    }
}
