using System.Collections.Generic;
using Godoodads.Clip.Core;
using Xunit;

namespace Godoodads.Tests;

// Brief godooclip §4.5 and §8 (M3): an exported build
// records only with it.
public class ClipExportTests
{
    [Fact]
    public void ExportedBuildsRecordOnlyWithTheTag()
    {
        var features = new HashSet<string> { "windows", "playtest" };
        Assert.True(ExportChoice.MayRecord(editor: true, "playtest", _ => false));
        Assert.True(ExportChoice.MayRecord(editor: false, "", features.Contains));
        Assert.False(ExportChoice.MayRecord(editor: false, "qa", features.Contains));
        Assert.False(ExportChoice.MayRecord(editor: false, "playtest", new HashSet<string> { "windows" }.Contains));
    }
}
