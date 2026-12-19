using System;

namespace Godoodads.Clip.Core;

/// <summary>
/// The run-time feature gate (brief godooclip §4.5, board decision 2026-12-18): an exported build records
/// only with the feature tag. A release export keeps the compiled classes, but they start nothing.
/// </summary>
public static class ExportChoice
{
    /// <summary>Editor runs always may record; an exported build only with the feature tag.</summary>
    public static bool MayRecord(bool editor, string featureTag, Func<string, bool> hasFeature) =>
        editor || hasFeature(ClipSettings.SanitizeFeatureTag(featureTag));
}
