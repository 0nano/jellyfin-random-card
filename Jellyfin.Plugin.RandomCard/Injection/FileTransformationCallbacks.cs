using System;

namespace Jellyfin.Plugin.RandomCard.Injection;

/// <summary>
/// Callbacks invoked by reflection by the File Transformation plugin.
/// </summary>
public static class FileTransformationCallbacks
{
    /// <summary>
    /// Transforms index.html.
    /// </summary>
    /// <param name="payload">The payload holding the file content.</param>
    /// <returns>The transformed content.</returns>
    public static string IndexHtml(FileTransformationPayload payload)
    {
        ArgumentNullException.ThrowIfNull(payload);
        return ScriptInjector.Inject(payload.Contents);
    }
}
