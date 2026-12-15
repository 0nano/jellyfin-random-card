using System;
using System.Collections.Generic;

namespace Jellyfin.Plugin.RandomCard.Model;

/// <summary>
/// Result of the suggestion engine.
/// </summary>
public sealed class Suggestion
{
    /// <summary>
    /// Gets the suggested media.
    /// </summary>
    public required MediaCandidate Item { get; init; }

    /// <summary>
    /// Gets the mode really used (can differ from the requested one on fallback).
    /// </summary>
    public required SuggestionMode Mode { get; init; }

    /// <summary>
    /// Gets the score of the item (0 for pure random).
    /// </summary>
    public double Score { get; init; }

    /// <summary>
    /// Gets a value indicating whether the engine had to fall back to pure random.
    /// </summary>
    public bool IsFallback { get; init; }

    /// <summary>
    /// Gets the number of candidates the item was picked from.
    /// </summary>
    public int CandidateCount { get; init; }

    /// <summary>
    /// Gets the shared genres explaining the link.
    /// </summary>
    public IReadOnlyList<string> SharedGenres { get; init; } = Array.Empty<string>();

    /// <summary>
    /// Gets the shared actors explaining the link.
    /// </summary>
    public IReadOnlyList<string> SharedActors { get; init; } = Array.Empty<string>();

    /// <summary>
    /// Gets the shared directors explaining the link.
    /// </summary>
    public IReadOnlyList<string> SharedDirectors { get; init; } = Array.Empty<string>();

    /// <summary>
    /// Gets the shared production companies explaining the link.
    /// </summary>
    public IReadOnlyList<string> SharedStudios { get; init; } = Array.Empty<string>();

    /// <summary>
    /// Gets the shared themes (tags) explaining the link.
    /// </summary>
    public IReadOnlyList<string> SharedTags { get; init; } = Array.Empty<string>();

    /// <summary>
    /// Gets the names of the seed / history items this suggestion is linked to.
    /// </summary>
    public IReadOnlyList<string> LinkedTo { get; init; } = Array.Empty<string>();
}
