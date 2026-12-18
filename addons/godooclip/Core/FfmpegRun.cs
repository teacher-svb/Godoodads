using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;

namespace Godoodads.Clip.Core;

/// <summary>
/// A one-shot ffmpeg call such as the save step's mux (brief godooclip §4.3): <paramref name="input"/> goes
/// to stdin on its own task while stderr is drained, so neither pipe can block the other.
/// </summary>
public static class FfmpegRun
{
    /// <summary>
    /// Runs <paramref name="executable"/> and returns its exit code, or -1 when it could not start or took
    /// longer than <paramref name="timeoutMs"/> (then it is killed). <paramref name="stderr"/> holds its error
    /// output (or the start error).
    /// </summary>
    public static int Run(string executable, IReadOnlyList<string> arguments, ReadOnlyMemory<byte> input,
        int timeoutMs, out string stderr)
    {
        var info = new ProcessStartInfo(executable)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var arg in arguments)
            info.ArgumentList.Add(arg);
        Process process;
        try
        {
            process = Process.Start(info);
        }
        catch (Exception e)
        {
            stderr = e.Message;
            return -1;
        }
        if (process == null)
        {
            stderr = "the process did not start";
            return -1;
        }
        using (process)
        {
            var errors = process.StandardError.ReadToEndAsync();
            var output = process.StandardOutput.BaseStream.CopyToAsync(Stream.Null);
            var feed = Task.Run(() =>
            {
                try
                {
                    var stdin = process.StandardInput.BaseStream;
                    stdin.Write(input.Span);
                    stdin.Close();
                }
                catch (IOException) { } // ffmpeg stopped reading (an error, or -shortest)
                catch (ObjectDisposedException) { }
            });
            if (!process.WaitForExit(timeoutMs))
            {
                try { process.Kill(entireProcessTree: true); } catch (Exception) { }
                process.WaitForExit(2000);
                stderr = (errors.Wait(1000) ? errors.Result : "") + "\n(timed out)";
                return -1;
            }
            process.WaitForExit();
            feed.Wait(2000);
            output.Wait(1000);
            stderr = errors.Wait(1000) ? errors.Result.TrimEnd() : "";
            return process.ExitCode;
        }
    }
}
