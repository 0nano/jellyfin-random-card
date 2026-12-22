using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using Jellyfin.Data.Enums;
using Jellyfin.Database.Implementations.Entities;
using Jellyfin.Database.Implementations.Enums;
using Jellyfin.Plugin.RandomCard.Configuration;
using Jellyfin.Plugin.RandomCard.Model;
using MediaBrowser.Controller.Dto;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Entities;

namespace Jellyfin.Plugin.RandomCard.Services;

/// <summary>
/// <see cref="IMediaCatalog"/> implementation reading the Jellyfin libraries.
/// </summary>
public sealed class JellyfinMediaCatalog : IMediaCatalog
{
    private const int MaxActorsPerItem = 10;
    private static readonly TimeSpan _cacheDuration = TimeSpan.FromSeconds(60);

    private readonly ILibraryManager _libraryManager;
    private readonly IUserManager _userManager;
    private readonly IUserDataManager _userDataManager;
    private readonly Func<PluginConfiguration> _configuration;
    private readonly ConcurrentDictionary<(Guid User, MediaKind Kind, bool People, string Libraries), (DateTime At, IReadOnlyList<MediaCandidate> Items)> _cache = new();

    /// <summary>
    /// Initializes a new instance of the <see cref="JellyfinMediaCatalog"/> class.
    /// </summary>
    /// <param name="libraryManager">The library manager.</param>
    /// <param name="userManager">The user manager.</param>
    /// <param name="userDataManager">The user data manager.</param>
    public JellyfinMediaCatalog(ILibraryManager libraryManager, IUserManager userManager, IUserDataManager userDataManager)
        : this(libraryManager, userManager, userDataManager, () => Plugin.Instance?.Configuration ?? new PluginConfiguration())
    {
    }

    internal JellyfinMediaCatalog(ILibraryManager libraryManager, IUserManager userManager, IUserDataManager userDataManager, Func<PluginConfiguration> configuration)
    {
        _libraryManager = libraryManager;
        _userManager = userManager;
        _userDataManager = userDataManager;
        _configuration = configuration;
    }

    /// <inheritdoc />
    public IReadOnlyList<MediaCandidate> GetCandidates(Guid userId, MediaKind kind, bool includePeople)
    {
        // The selected libraries are part of the key: a change of the settings applies at once.
        var key = (userId, kind, includePeople, string.Join(',', LibraryIds()));
        if (_cache.TryGetValue(key, out var cached) && DateTime.UtcNow - cached.At < _cacheDuration)
        {
            return cached.Items;
        }

        var user = GetUser(userId);
        if (user is null)
        {
            return Array.Empty<MediaCandidate>();
        }

        var query = CreateQuery(user, kind);
        if (query is null)
        {
            return Array.Empty<MediaCandidate>();
        }

        var items = _libraryManager.GetItemList(query);
        var watchedSeries = kind == MediaKind.Movie ? new Dictionary<Guid, DateTime?>() : GetWatchedSeries(user, int.MaxValue);
        var result = ToCandidates(user, items, includePeople, watchedSeries);
        _cache[key] = (DateTime.UtcNow, result);
        return result;
    }

    /// <inheritdoc />
    public IReadOnlyList<MediaCandidate> GetHistory(Guid userId, MediaKind kind, int limit)
    {
        var user = GetUser(userId);
        if (user is null || limit <= 0)
        {
            return Array.Empty<MediaCandidate>();
        }

        var history = new List<(BaseItem Item, DateTime? LastPlayed)>();
        if (kind != MediaKind.Series)
        {
            var query = CreateQuery(user, MediaKind.Movie);
            if (query is not null)
            {
                query.IsPlayed = true;
                query.OrderBy = new[] { (ItemSortBy.DatePlayed, SortOrder.Descending) };
                query.Limit = limit;
                history.AddRange(_libraryManager.GetItemList(query).Select(i => (i, (DateTime?)null)));
            }
        }

        var watchedSeries = new Dictionary<Guid, DateTime?>();
        if (kind != MediaKind.Movie)
        {
            watchedSeries = GetWatchedSeries(user, limit);
            var seriesQuery = CreateQuery(user, MediaKind.Series);
            var allowedSeries = seriesQuery is null
                ? new Dictionary<Guid, BaseItem>()
                : _libraryManager.GetItemList(seriesQuery).ToDictionary(s => s.Id);
            foreach (var (seriesId, lastPlayed) in watchedSeries)
            {
                if (allowedSeries.TryGetValue(seriesId, out var series))
                {
                    history.Add((series, lastPlayed));
                }
            }
        }

        var candidates = ToCandidates(user, history.Select(h => h.Item).ToList(), true, watchedSeries);
        var lastPlayedById = history.ToDictionary(h => h.Item.Id, h => h.LastPlayed);
        return candidates
            .OrderByDescending(c => c.LastPlayed ?? lastPlayedById.GetValueOrDefault(c.Id) ?? DateTime.MinValue)
            .Take(limit)
            .ToList();
    }

    /// <inheritdoc />
    public IReadOnlyList<MediaCandidate> Search(Guid userId, string term, MediaKind kind, int limit)
    {
        var user = GetUser(userId);
        if (user is null || string.IsNullOrWhiteSpace(term))
        {
            return Array.Empty<MediaCandidate>();
        }

        var query = CreateQuery(user, kind);
        if (query is null)
        {
            return Array.Empty<MediaCandidate>();
        }

        query.SearchTerm = term.Trim();
        query.Limit = Math.Clamp(limit, 1, 50);
        return ToCandidates(user, _libraryManager.GetItemList(query), false, new Dictionary<Guid, DateTime?>());
    }

    /// <summary>
    /// Clears the in-memory cache.
    /// </summary>
    public void ClearCache() => _cache.Clear();

    private static BaseItemKind[] KindsOf(MediaKind kind) => kind switch
    {
        MediaKind.Movie => new[] { BaseItemKind.Movie },
        MediaKind.Series => new[] { BaseItemKind.Series },
        _ => new[] { BaseItemKind.Movie, BaseItemKind.Series }
    };

    private static MediaKind KindOf(BaseItem item) => item is Series ? MediaKind.Series : MediaKind.Movie;

    private User? GetUser(Guid userId) => userId == Guid.Empty ? null : _userManager.GetUserById(userId);

    /// <summary>
    /// Restricts the libraries selected in the plugin settings to the libraries the user can access.
    /// </summary>
    /// <param name="included">The libraries selected in the settings (empty: all).</param>
    /// <param name="userLibraries">The libraries the user can access.</param>
    /// <returns>The libraries to query: empty when the settings select none (no restriction).</returns>
    internal static Guid[] RestrictToUserLibraries(IReadOnlyCollection<Guid> included, IEnumerable<Guid> userLibraries)
    {
        if (included.Count == 0)
        {
            return Array.Empty<Guid>();
        }

        var allowed = new HashSet<Guid>(userLibraries);
        return included.Where(allowed.Contains).ToArray();
    }

    /// <summary>
    /// Creates the query of the medias of a user, or null when the user can access none of the selected libraries.
    /// </summary>
    /// <remarks>
    /// Jellyfin applies the library access of the user only when the query has no ancestor: the selected
    /// libraries are therefore intersected with the libraries of the user before being used as ancestors.
    /// The parental control (ratings, blocked tags) is applied by <see cref="InternalItemsQuery(User)"/>.
    /// </remarks>
    private InternalItemsQuery? CreateQuery(User user, MediaKind kind)
    {
        var query = new InternalItemsQuery(user)
        {
            IncludeItemTypes = KindsOf(kind),
            Recursive = true,
            IsVirtualItem = false,
            DtoOptions = new DtoOptions(true)
        };

        var included = LibraryIds();
        if (included.Length > 0)
        {
            var allowed = RestrictToUserLibraries(included, UserLibraryIds(user));
            if (allowed.Length == 0)
            {
                return null;
            }

            query.AncestorIds = allowed;
        }

        return query;
    }

    private IEnumerable<Guid> UserLibraryIds(User user)
        => _libraryManager.GetUserRootFolder().GetChildren(user, true).Select(folder => folder.Id);

    private Guid[] LibraryIds()
        => (_configuration().IncludedLibraryIds ?? Array.Empty<string>())
            .Select(id => Guid.TryParse(id, out var guid) ? guid : Guid.Empty)
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToArray();

    /// <summary>
    /// Returns the series having at least one watched episode, most recently watched first.
    /// </summary>
    private Dictionary<Guid, DateTime?> GetWatchedSeries(User user, int limit)
    {
        var query = new InternalItemsQuery(user)
        {
            IncludeItemTypes = new[] { BaseItemKind.Episode },
            Recursive = true,
            IsPlayed = true,
            IsVirtualItem = false,
            OrderBy = new[] { (ItemSortBy.DatePlayed, SortOrder.Descending) },
            DtoOptions = new DtoOptions(false)
        };

        var episodes = _libraryManager.GetItemList(query);
        var userData = episodes.Count == 0 ? new Dictionary<Guid, UserItemData>() : _userDataManager.GetUserDataBatch(episodes, user);
        var result = new Dictionary<Guid, DateTime?>();
        foreach (var episode in episodes.OfType<Episode>())
        {
            var seriesId = episode.SeriesId;
            if (seriesId == Guid.Empty || result.ContainsKey(seriesId))
            {
                continue;
            }

            result[seriesId] = userData.TryGetValue(episode.Id, out var data) ? data.LastPlayedDate : null;
            if (result.Count >= limit)
            {
                break;
            }
        }

        return result;
    }

    private List<MediaCandidate> ToCandidates(User user, IReadOnlyList<BaseItem> items, bool includePeople, Dictionary<Guid, DateTime?> watchedSeries)
    {
        if (items.Count == 0)
        {
            return new List<MediaCandidate>();
        }

        var userData = _userDataManager.GetUserDataBatch(items, user);
        var people = includePeople
            ? _libraryManager.GetPeopleByItems(items.Select(i => i.Id).ToList())
            : new Dictionary<Guid, IReadOnlyList<PersonInfo>>();

        return items.Select(item =>
            {
                userData.TryGetValue(item.Id, out var data);
                var isSeries = item is Series;
                var seriesWatched = isSeries && watchedSeries.ContainsKey(item.Id);
                return new MediaCandidate
                {
                    Id = item.Id,
                    Name = item.Name ?? string.Empty,
                    Kind = KindOf(item),
                    Year = item.ProductionYear,
                    CommunityRating = item.CommunityRating,
                    Overview = item.Overview,
                    Genres = item.Genres ?? Array.Empty<string>(),
                    Studios = item.Studios ?? Array.Empty<string>(),
                    Tags = item.Tags ?? Array.Empty<string>(),
                    People = people.TryGetValue(item.Id, out var persons) ? ToPeople(persons) : Array.Empty<MediaPerson>(),
                    Played = (data?.Played ?? false) || seriesWatched,
                    IsFavorite = data?.IsFavorite ?? false,
                    PlayCount = data?.PlayCount ?? 0,
                    LastPlayed = data?.LastPlayedDate ?? (seriesWatched ? watchedSeries[item.Id] : null),
                    HasBackdrop = item.HasImage(ImageType.Backdrop, 0),
                    HasPrimary = item.HasImage(ImageType.Primary, 0),
                    HasThumb = item.HasImage(ImageType.Thumb, 0),
                    HasLogo = item.HasImage(ImageType.Logo, 0)
                };
            })
            .ToList();
    }

    private static MediaPerson[] ToPeople(IReadOnlyList<PersonInfo> persons)
    {
        var actors = persons
            .Where(p => p.Type is PersonKind.Actor or PersonKind.GuestStar)
            .OrderBy(p => p.SortOrder ?? int.MaxValue)
            .Take(MaxActorsPerItem)
            .Select(p => new MediaPerson(p.Name, PersonRole.Actor));
        var directors = persons
            .Where(p => p.Type == PersonKind.Director)
            .Select(p => new MediaPerson(p.Name, PersonRole.Director));
        return actors.Concat(directors).Where(p => !string.IsNullOrWhiteSpace(p.Name)).ToArray();
    }
}
