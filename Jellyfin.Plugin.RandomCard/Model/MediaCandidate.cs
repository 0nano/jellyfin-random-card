using System;
using System.Collections.Generic;

namespace Jellyfin.Plugin.RandomCard.Model;

/// <summary>
/// A movie or a series that can be suggested, with the metadata used by the engine.
/// </summary>
public sealed class MediaCandidate
{
    /// <summary>
    /// Gets the item id.
    /// </summary>
    public required Guid Id { get; init; }

    /// <summary>
    /// Gets the item name.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Gets the kind (movie or series).
    /// </summary>
    public required MediaKind Kind { get; init; }

    /// <summary>
    /// Gets the production year.
    /// </summary>
    public int? Year { get; init; }

    /// <summary>
    /// Gets the community rating.
    /// </summary>
    public float? CommunityRating { get; init; }

    /// <summary>
    /// Gets the overview.
    /// </summary>
    public string? Overview { get; init; }

    /// <summary>
    /// Gets the genres.
    /// </summary>
    public IReadOnlyList<string> Genres { get; init; } = Array.Empty<string>();

    /// <summary>
    /// Gets the production companies / networks.
    /// </summary>
    public IReadOnlyList<string> Studios { get; init; } = Array.Empty<string>();

    /// <summary>
    /// Gets the tags (themes / keywords).
    /// </summary>
    public IReadOnlyList<string> Tags { get; init; } = Array.Empty<string>();

    /// <summary>
    /// Gets the people (actors and directors). Can be empty when not loaded.
    /// </summary>
    public IReadOnlyList<MediaPerson> People { get; init; } = Array.Empty<MediaPerson>();

    /// <summary>
    /// Gets a value indicating whether the user already watched it (for a series: at least one episode).
    /// </summary>
    public bool Played { get; init; }

    /// <summary>
    /// Gets a value indicating whether the item is a user favorite.
    /// </summary>
    public bool IsFavorite { get; init; }

    /// <summary>
    /// Gets the play count.
    /// </summary>
    public int PlayCount { get; init; }

    /// <summary>
    /// Gets the last played date.
    /// </summary>
    public DateTime? LastPlayed { get; init; }

    /// <summary>
    /// Gets a value indicating whether the item has a backdrop image.
    /// </summary>
    public bool HasBackdrop { get; init; }

    /// <summary>
    /// Gets a value indicating whether the item has a primary image.
    /// </summary>
    public bool HasPrimary { get; init; }

    /// <summary>
    /// Gets a value indicating whether the item has a thumb image.
    /// </summary>
    public bool HasThumb { get; init; }

    /// <summary>
    /// Gets a value indicating whether the item has a logo image.
    /// </summary>
    public bool HasLogo { get; init; }
}
