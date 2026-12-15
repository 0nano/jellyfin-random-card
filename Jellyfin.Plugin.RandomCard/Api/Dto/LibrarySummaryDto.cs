using System;
using System.Collections.Generic;

namespace Jellyfin.Plugin.RandomCard.Api.Dto;

/// <summary>
/// Result of the library analysis.
/// </summary>
public sealed class LibrarySummaryDto
{
    /// <summary>
    /// Gets or sets the analysis date (UTC).
    /// </summary>
    public DateTime AnalyzedAt { get; set; }

    /// <summary>
    /// Gets or sets the libraries.
    /// </summary>
    public IReadOnlyList<LibraryInfoDto> Libraries { get; set; } = Array.Empty<LibraryInfoDto>();

    /// <summary>
    /// Gets or sets the genres found in the analysed libraries.
    /// </summary>
    public IReadOnlyList<GenreDto> Genres { get; set; } = Array.Empty<GenreDto>();

    /// <summary>
    /// Gets or sets the total number of movies in the analysed libraries.
    /// </summary>
    public int MovieCount { get; set; }

    /// <summary>
    /// Gets or sets the total number of series in the analysed libraries.
    /// </summary>
    public int SeriesCount { get; set; }
}
