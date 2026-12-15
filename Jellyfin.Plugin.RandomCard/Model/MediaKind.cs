namespace Jellyfin.Plugin.RandomCard.Model;

/// <summary>
/// The kind of media the user is looking for.
/// </summary>
public enum MediaKind
{
    /// <summary>
    /// Movies and series.
    /// </summary>
    All = 0,

    /// <summary>
    /// Movies only.
    /// </summary>
    Movie = 1,

    /// <summary>
    /// Series only.
    /// </summary>
    Series = 2
}
