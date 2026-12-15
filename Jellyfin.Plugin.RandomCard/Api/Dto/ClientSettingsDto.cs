namespace Jellyfin.Plugin.RandomCard.Api.Dto;

/// <summary>
/// Settings needed by the web client script.
/// </summary>
public sealed class ClientSettingsDto
{
    /// <summary>
    /// Gets or sets a value indicating whether the card is displayed.
    /// </summary>
    public bool EnableCard { get; set; }

    /// <summary>
    /// Gets or sets the display mode (Text, Logo, TextAndLogo).
    /// </summary>
    public string DisplayMode { get; set; } = "TextAndLogo";

    /// <summary>
    /// Gets or sets the logo source (Dice, MediaLogo).
    /// </summary>
    public string LogoSource { get; set; } = "Dice";

    /// <summary>
    /// Gets or sets the card text (empty = translated default).
    /// </summary>
    public string CardText { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the card position (First, Last).
    /// </summary>
    public string Position { get; set; } = "Last";

    /// <summary>
    /// Gets or sets a value indicating whether the genres mode is enabled.
    /// </summary>
    public bool EnableGenresMode { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the similar mode is enabled.
    /// </summary>
    public bool EnableSimilarMode { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the recommended mode is enabled.
    /// </summary>
    public bool EnableRecommendedMode { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the random mode is enabled.
    /// </summary>
    public bool EnableRandomMode { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether "exclude watched" is checked by default.
    /// </summary>
    public bool ExcludePlayedByDefault { get; set; }
}
