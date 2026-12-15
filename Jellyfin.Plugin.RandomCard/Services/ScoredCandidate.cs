using System.Collections.Generic;
using Jellyfin.Plugin.RandomCard.Model;

namespace Jellyfin.Plugin.RandomCard.Services;

/// <summary>
/// A candidate with its similarity score and the features explaining it.
/// </summary>
/// <param name="Item">The candidate.</param>
/// <param name="Score">The score.</param>
/// <param name="Genres">Shared genres.</param>
/// <param name="Actors">Shared actors.</param>
/// <param name="Directors">Shared directors.</param>
/// <param name="Studios">Shared studios.</param>
/// <param name="Tags">Shared tags.</param>
internal sealed record ScoredCandidate(
    MediaCandidate Item,
    double Score,
    IReadOnlyList<string> Genres,
    IReadOnlyList<string> Actors,
    IReadOnlyList<string> Directors,
    IReadOnlyList<string> Studios,
    IReadOnlyList<string> Tags);
