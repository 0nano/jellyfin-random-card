namespace Jellyfin.Plugin.RandomCard.Api.Dto;

/// <summary>
/// A genre with its number of medias.
/// </summary>
/// <param name="Name">The genre.</param>
/// <param name="MovieCount">Number of movies.</param>
/// <param name="SeriesCount">Number of series.</param>
public sealed record GenreDto(string Name, int MovieCount, int SeriesCount);
