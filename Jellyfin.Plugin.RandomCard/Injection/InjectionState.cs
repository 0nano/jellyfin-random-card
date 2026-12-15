namespace Jellyfin.Plugin.RandomCard.Injection;

/// <summary>
/// Shared state about how the client script is injected.
/// </summary>
public static class InjectionState
{
    private static volatile bool _fileTransformationRegistered;

    /// <summary>
    /// Gets or sets a value indicating whether the File Transformation plugin handles the injection.
    /// </summary>
    public static bool FileTransformationRegistered
    {
        get => _fileTransformationRegistered;
        set => _fileTransformationRegistered = value;
    }
}
