using System;
using System.Collections.Generic;
using System.Linq;
using Jellyfin.Plugin.RandomCard.Api.Dto;
using Jellyfin.Plugin.RandomCard.Configuration;
using Jellyfin.Plugin.RandomCard.Model;

namespace Jellyfin.Plugin.RandomCard.Services;

/// <summary>
/// Orchestrates the catalog, the configuration and the suggestion engine.
/// </summary>
public sealed class RandomMediaService
{
    /// <summary>Maximum number of genres of a request.</summary>
    internal const int MaxGenres = 100;

    /// <summary>Maximum length of a genre name.</summary>
    internal const int MaxGenreLength = 200;

    /// <summary>Maximum number of liked titles of a request.</summary>
    internal const int MaxSeeds = 50;

    /// <summary>Maximum number of excluded titles of a request ("another one").</summary>
    internal const int MaxExcludedItems = 1000;

    /// <summary>Maximum length of a search term.</summary>
    internal const int MaxSearchTermLength = 100;

    private readonly IMediaCatalog _catalog;
    private readonly IRandomSource _random;
    private readonly SuggestionEngine _engine;
    private readonly Func<PluginConfiguration> _configuration;

    /// <summary>
    /// Initializes a new instance of the <see cref="RandomMediaService"/> class.
    /// </summary>
    /// <param name="catalog">The media catalog.</param>
    /// <param name="random">The random source.</param>
    public RandomMediaService(IMediaCatalog catalog, IRandomSource random)
        : this(catalog, random, () => Plugin.Instance?.Configuration ?? new PluginConfiguration())
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="RandomMediaService"/> class.
    /// </summary>
    /// <param name="catalog">The media catalog.</param>
    /// <param name="random">The random source.</param>
    /// <param name="configuration">The configuration accessor.</param>
    internal RandomMediaService(IMediaCatalog catalog, IRandomSource random, Func<PluginConfiguration> configuration)
    {
        _catalog = catalog;
        _random = random;
        _engine = new SuggestionEngine(random);
        _configuration = configuration;
    }

    /// <summary>
    /// Gets the settings needed by the client script.
    /// </summary>
    /// <returns>The settings.</returns>
    public ClientSettingsDto GetClientSettings()
    {
        var config = _configuration();
        return new ClientSettingsDto
        {
            EnableCard = config.EnableCard,
            DisplayMode = config.DisplayMode.ToString(),
            LogoSource = config.LogoSource.ToString(),
            CardText = config.CardText ?? string.Empty,
            Position = config.Position.ToString(),
            EnableGenresMode = config.EnableGenresMode,
            EnableSimilarMode = config.EnableSimilarMode,
            EnableRecommendedMode = config.EnableRecommendedMode,
            EnableRandomMode = config.EnableRandomMode,
            ExcludePlayedByDefault = config.ExcludePlayedByDefault
        };
    }

    /// <summary>
    /// Picks the media used as card background.
    /// </summary>
    /// <param name="userId">The user id.</param>
    /// <returns>The media, or null when the libraries are empty.</returns>
    public CardImageDto? GetCardImage(Guid userId)
    {
        var config = _configuration();
        var kind = config.ImageSource switch
        {
            CardImageSource.Movies => MediaKind.Movie,
            CardImageSource.Series => MediaKind.Series,
            _ => MediaKind.All
        };

        var candidates = _catalog.GetCandidates(userId, kind, false);
        var withImage = candidates.Where(c => HasImage(c, config.ImageType)).ToList();
        var imageType = config.ImageType;
        if (withImage.Count == 0)
        {
            // Fall back on any image the medias have.
            withImage = candidates.Where(c => c.HasBackdrop || c.HasPrimary).ToList();
            if (withImage.Count == 0)
            {
                return null;
            }
        }

        var item = withImage[_random.NextInt(withImage.Count)];
        if (!HasImage(item, imageType))
        {
            imageType = item.HasBackdrop ? CardImageType.Backdrop : CardImageType.Primary;
        }

        return new CardImageDto
        {
            ItemId = item.Id,
            Name = item.Name,
            ImageType = imageType.ToString(),
            HasLogo = item.HasLogo
        };
    }

    /// <summary>
    /// Gets the genres the user can choose from: the genres present in the libraries,
    /// restricted to the genres enabled in the plugin settings (if any).
    /// </summary>
    /// <param name="userId">The user id.</param>
    /// <param name="kind">The kind of media.</param>
    /// <returns>The genres sorted by name.</returns>
    public IReadOnlyList<GenreDto> GetGenres(Guid userId, MediaKind kind)
    {
        var enabled = new HashSet<string>(_configuration().EnabledGenres ?? Array.Empty<string>(), StringComparer.OrdinalIgnoreCase);
        return CountGenres(_catalog.GetCandidates(userId, kind, false))
            .Where(g => enabled.Count == 0 || enabled.Contains(g.Name))
            .ToList();
    }

    /// <summary>
    /// Counts the genres of a list of medias.
    /// </summary>
    /// <param name="items">The medias.</param>
    /// <returns>The genres sorted by name.</returns>
    public static IReadOnlyList<GenreDto> CountGenres(IEnumerable<MediaCandidate> items)
    {
        var counts = new Dictionary<string, (string Name, int Movies, int Series)>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in items)
        {
            foreach (var genre in item.Genres.Where(g => !string.IsNullOrWhiteSpace(g)).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                var current = counts.TryGetValue(genre, out var value) ? value : (Name: genre.Trim(), Movies: 0, Series: 0);
                counts[genre] = item.Kind == MediaKind.Series
                    ? (current.Name, current.Movies, current.Series + 1)
                    : (current.Name, current.Movies + 1, current.Series);
            }
        }

        return counts.Values
            .OrderBy(v => v.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(v => new GenreDto(v.Name, v.Movies, v.Series))
            .ToList();
    }

    /// <summary>
    /// Searches titles to use as "liked" seeds.
    /// </summary>
    /// <param name="userId">The user id.</param>
    /// <param name="term">The search term.</param>
    /// <param name="kind">The kind.</param>
    /// <returns>The results.</returns>
    public IReadOnlyList<SearchResultDto> Search(Guid userId, string term, MediaKind kind)
        => _catalog.Search(userId, term.Length > MaxSearchTermLength ? term[..MaxSearchTermLength] : term, kind, 20)
            .Select(c => new SearchResultDto(c.Id, c.Name, c.Kind, c.Year, c.HasPrimary))
            .ToList();

    /// <summary>
    /// Computes a suggestion.
    /// </summary>
    /// <param name="userId">The user id.</param>
    /// <param name="request">The request.</param>
    /// <returns>The suggestion, or null when nothing matches.</returns>
    /// <exception cref="InvalidOperationException">When the mode is disabled in the settings.</exception>
    /// <exception cref="ArgumentException">When the request is invalid for the mode.</exception>
    public Suggestion? Suggest(Guid userId, SuggestRequestDto request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ValidateSizes(request);
        var config = _configuration();
        if (!IsModeEnabled(config, request.Mode))
        {
            throw new InvalidOperationException($"The mode {request.Mode} is disabled.");
        }

        var enabledGenres = new HashSet<string>(config.EnabledGenres ?? Array.Empty<string>(), StringComparer.OrdinalIgnoreCase);
        var genres = (request.Genres ?? Array.Empty<string>())
            .Where(g => !string.IsNullOrWhiteSpace(g))
            .Where(g => enabledGenres.Count == 0 || enabledGenres.Contains(g))
            .ToList();

        var criteria = new SuggestionCriteria
        {
            Kind = request.Kind,
            Genres = request.Mode == SuggestionMode.Genres ? genres : Array.Empty<string>(),
            MatchAllGenres = request.MatchAllGenres,
            ExcludePlayed = request.ExcludePlayed,
            MinCommunityRating = Math.Max(config.MinCommunityRating, request.MinCommunityRating),
            ExcludedIds = request.ExcludeItemIds ?? Array.Empty<Guid>()
        };

        var weights = new SimilarityWeights(config.GenreWeight, config.ActorWeight, config.DirectorWeight, config.StudioWeight, config.TagWeight);
        var poolSize = Math.Max(1, config.SuggestionPoolSize);

        switch (request.Mode)
        {
            case SuggestionMode.Genres:
                if (genres.Count == 0)
                {
                    throw new ArgumentException("At least one genre is required.", nameof(request));
                }

                return _engine.PickRandom(_catalog.GetCandidates(userId, request.Kind, false), criteria, SuggestionMode.Genres);

            case SuggestionMode.Similar:
                var seedIds = new HashSet<Guid>(request.SeedItemIds ?? Array.Empty<Guid>());
                if (seedIds.Count == 0)
                {
                    throw new ArgumentException("At least one liked title is required.", nameof(request));
                }

                var everything = _catalog.GetCandidates(userId, MediaKind.All, true);
                var seeds = everything.Where(c => seedIds.Contains(c.Id)).ToList();
                if (seeds.Count == 0)
                {
                    throw new ArgumentException("The liked titles were not found.", nameof(request));
                }

                return _engine.SuggestSimilar(seeds, everything, criteria, weights, poolSize);

            case SuggestionMode.Recommended:
                var history = _catalog.GetHistory(userId, request.Kind, Math.Max(1, config.HistoryDepth));
                var candidates = _catalog.GetCandidates(userId, request.Kind, true);
                return _engine.SuggestFromHistory(history, candidates, criteria, weights, poolSize)
                    ?? FallbackWhenNoHistory(history, candidates, criteria);

            default:
                return _engine.PickRandom(_catalog.GetCandidates(userId, request.Kind, false), criteria, SuggestionMode.Random);
        }
    }

    /// <summary>
    /// Rejects oversized requests (they would only cost CPU and memory).
    /// </summary>
    /// <param name="request">The request.</param>
    /// <exception cref="ArgumentException">When a list is too long.</exception>
    internal static void ValidateSizes(SuggestRequestDto request)
    {
        if ((request.Genres?.Length ?? 0) > MaxGenres
            || (request.SeedItemIds?.Length ?? 0) > MaxSeeds
            || (request.ExcludeItemIds?.Length ?? 0) > MaxExcludedItems
            || (request.Genres ?? Array.Empty<string>()).Any(g => g is not null && g.Length > MaxGenreLength))
        {
            throw new ArgumentException("The request is too large.", nameof(request));
        }

        if (!Enum.IsDefined(request.Mode) || !Enum.IsDefined(request.Kind)
            || double.IsNaN(request.MinCommunityRating) || double.IsInfinity(request.MinCommunityRating))
        {
            throw new ArgumentException("The request is invalid.", nameof(request));
        }
    }

    private static bool IsModeEnabled(PluginConfiguration config, SuggestionMode mode) => mode switch
    {
        SuggestionMode.Genres => config.EnableGenresMode,
        SuggestionMode.Similar => config.EnableSimilarMode,
        SuggestionMode.Recommended => config.EnableRecommendedMode,
        _ => config.EnableRandomMode
    };

    private static bool HasImage(MediaCandidate candidate, CardImageType type) => type switch
    {
        CardImageType.Primary => candidate.HasPrimary,
        CardImageType.Thumb => candidate.HasThumb,
        _ => candidate.HasBackdrop
    };

    private Suggestion? FallbackWhenNoHistory(IReadOnlyList<MediaCandidate> history, IReadOnlyList<MediaCandidate> candidates, SuggestionCriteria criteria)
    {
        if (history.Count > 0)
        {
            return null;
        }

        // A user without history gets an unwatched, well rated media.
        var unwatched = new SuggestionCriteria
        {
            Kind = criteria.Kind,
            ExcludePlayed = true,
            MinCommunityRating = criteria.MinCommunityRating,
            ExcludedIds = criteria.ExcludedIds
        };
        var pick = _engine.PickRandom(candidates.OrderByDescending(c => c.CommunityRating ?? 0).Take(50), unwatched, SuggestionMode.Recommended);
        return pick is null ? null : new Suggestion { Item = pick.Item, Mode = SuggestionMode.Recommended, IsFallback = true, CandidateCount = pick.CandidateCount };
    }
}
