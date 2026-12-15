using System;
using Jellyfin.Plugin.RandomCard.Model;

namespace Jellyfin.Plugin.RandomCard.Api.Dto;

/// <summary>
/// A search result used to pick liked titles.
/// </summary>
/// <param name="ItemId">The item id.</param>
/// <param name="Name">The name.</param>
/// <param name="Kind">The kind.</param>
/// <param name="Year">The year.</param>
/// <param name="HasPrimary">Whether the item has a primary image (poster).</param>
public sealed record SearchResultDto(Guid ItemId, string Name, MediaKind Kind, int? Year, bool HasPrimary);
