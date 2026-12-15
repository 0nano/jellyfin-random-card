namespace Jellyfin.Plugin.RandomCard.Model;

/// <summary>
/// The way a suggestion is computed.
/// </summary>
public enum SuggestionMode
{
    /// <summary>
    /// 100% random, no criteria.
    /// </summary>
    Random = 0,

    /// <summary>
    /// Random among the selected genres.
    /// </summary>
    Genres = 1,

    /// <summary>
    /// Linked to titles the user liked (genres, actors, studios, themes).
    /// </summary>
    Similar = 2,

    /// <summary>
    /// Based on the user's watch history.
    /// </summary>
    Recommended = 3
}
