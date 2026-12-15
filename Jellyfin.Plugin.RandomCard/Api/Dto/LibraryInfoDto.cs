namespace Jellyfin.Plugin.RandomCard.Api.Dto;

/// <summary>
/// A library of the server.
/// </summary>
/// <param name="Id">The library id.</param>
/// <param name="Name">The name.</param>
/// <param name="CollectionType">The collection type.</param>
/// <param name="MovieCount">Number of movies.</param>
/// <param name="SeriesCount">Number of series.</param>
/// <param name="Included">Whether it is analysed by the plugin.</param>
public sealed record LibraryInfoDto(string Id, string Name, string CollectionType, int MovieCount, int SeriesCount, bool Included);
