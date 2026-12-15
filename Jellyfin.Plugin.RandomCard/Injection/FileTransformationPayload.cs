namespace Jellyfin.Plugin.RandomCard.Injection;

/// <summary>
/// Payload sent by the File Transformation plugin to the transformation callback.
/// </summary>
public sealed class FileTransformationPayload
{
    /// <summary>
    /// Gets or sets the current content of the file.
    /// </summary>
    public string? Contents { get; set; }
}
