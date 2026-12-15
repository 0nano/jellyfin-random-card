using System;
using System.Diagnostics.CodeAnalysis;
using MediaBrowser.Model.Plugins;

namespace Jellyfin.Plugin.RandomCard.Configuration;

/// <summary>
/// What is displayed on the card.
/// </summary>
public enum CardDisplayMode
{
    /// <summary>
    /// The word "Random" only.
    /// </summary>
    Text,

    /// <summary>
    /// The logo only.
    /// </summary>
    Logo,

    /// <summary>
    /// The logo and the word "Random".
    /// </summary>
    TextAndLogo
}

/// <summary>
/// Which logo is displayed on the card.
/// </summary>
public enum CardLogoSource
{
    /// <summary>
    /// The dice logo shipped with the plugin.
    /// </summary>
    Dice,

    /// <summary>
    /// The logo image of the movie / series used as background (dice when it has none).
    /// </summary>
    MediaLogo
}

/// <summary>
/// Which medias feed the card background.
/// </summary>
public enum CardImageSource
{
    /// <summary>
    /// Movies and series.
    /// </summary>
    MoviesAndSeries,

    /// <summary>
    /// Movies only.
    /// </summary>
    Movies,

    /// <summary>
    /// Series only.
    /// </summary>
    Series
}

/// <summary>
/// Which image of the media is used as card background.
/// </summary>
public enum CardImageType
{
    /// <summary>
    /// Backdrop (fanart).
    /// </summary>
    Backdrop,

    /// <summary>
    /// Thumb (landscape).
    /// </summary>
    Thumb,

    /// <summary>
    /// Primary (poster).
    /// </summary>
    Primary
}

/// <summary>
/// Where the card is inserted in "My Media".
/// </summary>
public enum CardPosition
{
    /// <summary>
    /// After the libraries.
    /// </summary>
    Last,

    /// <summary>
    /// Before the libraries.
    /// </summary>
    First
}

/// <summary>
/// Plugin configuration.
/// </summary>
[SuppressMessage("Performance", "CA1819:Properties should not return arrays", Justification = "Serialized by the Jellyfin XML serializer.")]
public class PluginConfiguration : BasePluginConfiguration
{
    /// <summary>
    /// Initializes a new instance of the <see cref="PluginConfiguration"/> class.
    /// </summary>
    public PluginConfiguration()
    {
        // set default options here
        EnableCard = true;
        DisplayMode = CardDisplayMode.TextAndLogo;
        LogoSource = CardLogoSource.Dice;
        CardText = string.Empty;
        ImageSource = CardImageSource.MoviesAndSeries;
        ImageType = CardImageType.Backdrop;
        Position = CardPosition.Last;
        IncludedLibraryIds = Array.Empty<string>();
        EnabledGenres = Array.Empty<string>();
        EnableGenresMode = true;
        EnableSimilarMode = true;
        EnableRecommendedMode = true;
        EnableRandomMode = true;
        ExcludePlayedByDefault = false;
        MinCommunityRating = 0;
        GenreWeight = 3;
        ActorWeight = 2;
        DirectorWeight = 2;
        StudioWeight = 1.5;
        TagWeight = 1.5;
        SuggestionPoolSize = 10;
        HistoryDepth = 50;
        EnableBuiltInInjection = true;
    }

    /// <summary>
    /// Gets or sets a value indicating whether the card is displayed in "My Media".
    /// </summary>
    public bool EnableCard { get; set; }

    /// <summary>
    /// Gets or sets what is displayed on the card.
    /// </summary>
    public CardDisplayMode DisplayMode { get; set; }

    /// <summary>
    /// Gets or sets the logo displayed on the card.
    /// </summary>
    public CardLogoSource LogoSource { get; set; }

    /// <summary>
    /// Gets or sets the card text (empty = translated "Random").
    /// </summary>
    public string CardText { get; set; }

    /// <summary>
    /// Gets or sets which medias feed the card background.
    /// </summary>
    public CardImageSource ImageSource { get; set; }

    /// <summary>
    /// Gets or sets the image used as card background.
    /// </summary>
    public CardImageType ImageType { get; set; }

    /// <summary>
    /// Gets or sets where the card is inserted.
    /// </summary>
    public CardPosition Position { get; set; }

    /// <summary>
    /// Gets or sets the ids of the libraries analysed by the plugin (empty = every movie / series library).
    /// </summary>
    public string[] IncludedLibraryIds { get; set; }

    /// <summary>
    /// Gets or sets the genres proposed to the users (empty = every genre found in the libraries).
    /// </summary>
    public string[] EnabledGenres { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the "by genres" mode is available.
    /// </summary>
    public bool EnableGenresMode { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the "similar to titles I liked" mode is available.
    /// </summary>
    public bool EnableSimilarMode { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the "recommended from my history" mode is available.
    /// </summary>
    public bool EnableRecommendedMode { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the "100% random" mode is available.
    /// </summary>
    public bool EnableRandomMode { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether "exclude watched" is checked by default.
    /// </summary>
    public bool ExcludePlayedByDefault { get; set; }

    /// <summary>
    /// Gets or sets the minimal community rating of a suggestion (0 = none).
    /// </summary>
    public double MinCommunityRating { get; set; }

    /// <summary>
    /// Gets or sets the weight of a shared genre.
    /// </summary>
    public double GenreWeight { get; set; }

    /// <summary>
    /// Gets or sets the weight of a shared actor.
    /// </summary>
    public double ActorWeight { get; set; }

    /// <summary>
    /// Gets or sets the weight of a shared director.
    /// </summary>
    public double DirectorWeight { get; set; }

    /// <summary>
    /// Gets or sets the weight of a shared production company.
    /// </summary>
    public double StudioWeight { get; set; }

    /// <summary>
    /// Gets or sets the weight of a shared theme (tag).
    /// </summary>
    public double TagWeight { get; set; }

    /// <summary>
    /// Gets or sets the number of best matches a suggestion is randomly picked from.
    /// </summary>
    public int SuggestionPoolSize { get; set; }

    /// <summary>
    /// Gets or sets the number of watched items used to build the user profile.
    /// </summary>
    public int HistoryDepth { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the plugin injects its script itself when File Transformation is not installed.
    /// </summary>
    public bool EnableBuiltInInjection { get; set; }
}
