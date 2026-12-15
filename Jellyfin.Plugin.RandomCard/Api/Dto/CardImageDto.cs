using System;

namespace Jellyfin.Plugin.RandomCard.Api.Dto;

/// <summary>
/// The media used as card background.
/// </summary>
public sealed class CardImageDto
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
    /// Gets or sets the Jellyfin image type to request (Backdrop, Thumb or Primary).
    /// </summary>
    public string ImageType { get; set; } = "Backdrop";

    /// <summary>
    /// Gets or sets a value indicating whether the item has a logo image.
    /// </summary>
    public bool HasLogo { get; set; }
}
