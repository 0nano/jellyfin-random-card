using System;
using System.Diagnostics.CodeAnalysis;
using Jellyfin.Plugin.RandomCard.Model;

namespace Jellyfin.Plugin.RandomCard.Api.Dto;

/// <summary>
/// Body of a suggestion request.
/// </summary>
[SuppressMessage("Performance", "CA1819:Properties should not return arrays", Justification = "DTO.")]
public sealed class SuggestRequestDto
{
    /// <summary>
    /// Gets or sets the mode.
    /// </summary>
    public SuggestionMode Mode { get; set; } = SuggestionMode.Random;

    /// <summary>
    /// Gets or sets the kind of media.
    /// </summary>
    public MediaKind Kind { get; set; } = MediaKind.All;

    /// <summary>
    /// Gets or sets the selected genres (genres mode).
    /// </summary>
    public string[] Genres { get; set; } = Array.Empty<string>();

    /// <summary>
    /// Gets or sets a value indicating whether every selected genre is required.
    /// </summary>
    public bool MatchAllGenres { get; set; }

    /// <summary>
    /// Gets or sets the liked titles (similar mode).
    /// </summary>
    public Guid[] SeedItemIds { get; set; } = Array.Empty<Guid>();

    /// <summary>
    /// Gets or sets a value indicating whether watched medias are excluded.
    /// </summary>
    public bool ExcludePlayed { get; set; }

    /// <summary>
    /// Gets or sets the minimal community rating.
    /// </summary>
    public double MinCommunityRating { get; set; }

    /// <summary>
    /// Gets or sets ids that must not be proposed (previous results).
    /// </summary>
    public Guid[] ExcludeItemIds { get; set; } = Array.Empty<Guid>();
}
