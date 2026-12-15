using System;
using System.Collections.Generic;
using Jellyfin.Plugin.RandomCard.Model;

namespace Jellyfin.Plugin.RandomCard.Api.Dto;

/// <summary>
/// A suggestion returned to the client.
/// </summary>
public sealed class SuggestionDto
{
    /// <summary>
    /// Gets or sets the item id.
    /// </summary>
    public Guid ItemId { get; set; }

    /// <summary>
    /// Gets or sets the item name.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the kind.
    /// </summary>
    public MediaKind Kind { get; set; }

    /// <summary>
    /// Gets or sets the production year.
    /// </summary>
    public int? Year { get; set; }

    /// <summary>
    /// Gets or sets the community rating.
    /// </summary>
    public float? CommunityRating { get; set; }

    /// <summary>
    /// Gets or sets the overview.
    /// </summary>
    public string? Overview { get; set; }

    /// <summary>
    /// Gets or sets the genres.
    /// </summary>
    public IReadOnlyList<string> Genres { get; set; } = Array.Empty<string>();

    /// <summary>
    /// Gets or sets a value indicating whether the item has a backdrop.
    /// </summary>
    public bool HasBackdrop { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the item has a primary image (poster).
    /// </summary>
    public bool HasPrimary { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the item has a logo.
    /// </summary>
    public bool HasLogo { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the item was already watched.
    /// </summary>
    public bool Played { get; set; }

    /// <summary>
    /// Gets or sets the mode used.
    /// </summary>
    public SuggestionMode Mode { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the engine fell back to random.
    /// </summary>
    public bool IsFallback { get; set; }

    /// <summary>
    /// Gets or sets the number of candidates.
    /// </summary>
    public int CandidateCount { get; set; }

    /// <summary>
    /// Gets or sets the shared genres.
    /// </summary>
    public IReadOnlyList<string> SharedGenres { get; set; } = Array.Empty<string>();

    /// <summary>
    /// Gets or sets the shared actors.
    /// </summary>
    public IReadOnlyList<string> SharedActors { get; set; } = Array.Empty<string>();

    /// <summary>
    /// Gets or sets the shared directors.
    /// </summary>
    public IReadOnlyList<string> SharedDirectors { get; set; } = Array.Empty<string>();

    /// <summary>
    /// Gets or sets the shared studios.
    /// </summary>
    public IReadOnlyList<string> SharedStudios { get; set; } = Array.Empty<string>();

    /// <summary>
    /// Gets or sets the shared themes.
    /// </summary>
    public IReadOnlyList<string> SharedTags { get; set; } = Array.Empty<string>();

    /// <summary>
    /// Gets or sets the titles this one is linked to.
    /// </summary>
    public IReadOnlyList<string> LinkedTo { get; set; } = Array.Empty<string>();

    /// <summary>
    /// Creates the dto from an engine suggestion.
    /// </summary>
    /// <param name="suggestion">The suggestion.</param>
    /// <returns>The dto.</returns>
    public static SuggestionDto From(Suggestion suggestion)
    {
        ArgumentNullException.ThrowIfNull(suggestion);
        var item = suggestion.Item;
        return new SuggestionDto
        {
            ItemId = item.Id,
            Name = item.Name,
            Kind = item.Kind,
            Year = item.Year,
            CommunityRating = item.CommunityRating,
            Overview = item.Overview,
            Genres = item.Genres,
            HasBackdrop = item.HasBackdrop,
            HasPrimary = item.HasPrimary,
            HasLogo = item.HasLogo,
            Played = item.Played,
            Mode = suggestion.Mode,
            IsFallback = suggestion.IsFallback,
            CandidateCount = suggestion.CandidateCount,
            SharedGenres = suggestion.SharedGenres,
            SharedActors = suggestion.SharedActors,
            SharedDirectors = suggestion.SharedDirectors,
            SharedStudios = suggestion.SharedStudios,
            SharedTags = suggestion.SharedTags,
            LinkedTo = suggestion.LinkedTo
        };
    }
}
