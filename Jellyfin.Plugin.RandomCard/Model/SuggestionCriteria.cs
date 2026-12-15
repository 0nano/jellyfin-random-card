using System;
using System.Collections.Generic;

namespace Jellyfin.Plugin.RandomCard.Model;

/// <summary>
/// Filters applied before any suggestion is computed.
/// </summary>
public sealed class SuggestionCriteria
{
    /// <summary>
    /// Gets the kind of media wanted.
    /// </summary>
    public MediaKind Kind { get; init; } = MediaKind.All;

    /// <summary>
    /// Gets the genres wanted (empty = any).
    /// </summary>
    public IReadOnlyCollection<string> Genres { get; init; } = Array.Empty<string>();

    /// <summary>
    /// Gets a value indicating whether all <see cref="Genres"/> must be present (otherwise at least one).
    /// </summary>
    public bool MatchAllGenres { get; init; }

    /// <summary>
    /// Gets a value indicating whether already watched medias are excluded.
    /// </summary>
    public bool ExcludePlayed { get; init; }

    /// <summary>
    /// Gets the minimal community rating (0 = no filter).
    /// </summary>
    public double MinCommunityRating { get; init; }

    /// <summary>
    /// Gets the item ids that must never be returned (already proposed, seeds...).
    /// </summary>
    public IReadOnlyCollection<Guid> ExcludedIds { get; init; } = Array.Empty<Guid>();
}
