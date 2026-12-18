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
    public void ReportFolderSetting(string value, string expected) =>
        Assert.Equal(expected, ClipSettings.SanitizeReportFolder(value));
}
