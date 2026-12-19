namespace Godoodads.Tests.Clip;

using System.Threading.Tasks;
using Godot;
using GdUnit4;
using Godoodads.Clip;
using static GdUnit4.Assertions;

// Brief godooclip §4.1 and §8: without a RenderingDevice (Compatibility, or the headless dummy renderer
// these tests run on) the recorder turns itself off with a warning and no errors.
[TestSuite]
[RequireGodotRuntime]
public class ClipRecorderTests
{
    private static SceneTree Tree => (SceneTree)Engine.GetMainLoop();

    [TestCase]
    public async Task WithoutRenderingDeviceItDoesNotRecord()
    {
        AssertThat(RenderingServer.GetRenderingDevice()).IsNull();
        var recorder = AutoFree(new ClipRecorder());
        Tree.Root.AddChild(recorder);
        await Tree.ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
        await Tree.ToSignal(Tree, SceneTree.SignalName.ProcessFrame);

        AssertThat(recorder.IsRecording).IsFalse();
        AssertThat(recorder.IsProcessing()).IsFalse();
        AssertThat(recorder.GetChildCount(true)).IsEqual(0);
        int saved = 0;
        recorder.ClipSaved += (_, _) => saved++;
        AssertThat(recorder.SaveClip("user://godooclip_test/none.ts")).IsEqual(Error.Unavailable);
        AssertThat(recorder.SaveClip("user://godooclip_test/none.avi")).IsEqual(Error.Unavailable);
        AssertThat(recorder.IsRecordingAudio).IsFalse();
        AssertThat(recorder.IsSaving).IsFalse();
        await Tree.ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
        AssertThat(saved).IsEqual(0);
        AssertThat(FileAccess.FileExists("user://godooclip_test/none.ts")).IsFalse();
        AssertThat(FileAccess.FileExists("user://godooclip_test/none.avi")).IsFalse();
        Tree.Root.RemoveChild(recorder);
    }
}
