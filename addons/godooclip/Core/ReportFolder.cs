using System;

namespace Godoodads.Clip.Core;

/// <summary>Names of report folders (brief godooclip §4.4): <c>yyyyMMdd_HHmmss</c>, made unique with a suffix.</summary>
public static class ReportFolder
{
    public static string Name(DateTime time) => time.ToString("yyyyMMdd_HHmmss");

    /// <summary>
    /// <paramref name="root"/>/<paramref name="name"/>, or with <c>_2</c>, <c>_3</c>… appended while
    /// <paramref name="exists"/> says that folder is taken (two reports within one second).
    /// </summary>
    public static string Unique(string root, string name, Func<string, bool> exists)
    {
        string prefix = root.EndsWith('/') ? root : root + "/"; // "user://" stays "user://"
        string path = prefix + name;
        for (int i = 2; exists(path); i++)
            path = $"{prefix}{name}_{i}";
        return path;
    }
}
