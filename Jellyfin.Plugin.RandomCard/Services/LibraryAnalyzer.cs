using System;
using System.Collections.Generic;
using System.Linq;
using Jellyfin.Data.Enums;
using Jellyfin.Plugin.RandomCard.Api.Dto;
using Jellyfin.Plugin.RandomCard.Configuration;
using Jellyfin.Plugin.RandomCard.Model;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Entities;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.RandomCard.Services;

/// <summary>
/// Analyses the libraries of the server to find the movies, series and genres available.
/// </summary>
public sealed class LibraryAnalyzer : IDisposable
{
    private static readonly TimeSpan _maxAge = TimeSpan.FromMinutes(10);

    private readonly ILibraryManager _libraryManager;
    private readonly ILogger<LibraryAnalyzer> _logger;
    private readonly object _lock = new();
    private LibrarySummaryDto? _last;
    private volatile bool _stale = true;

    /// <summary>
    /// Initializes a new instance of the <see cref="LibraryAnalyzer"/> class.
    /// </summary>
    /// <param name="libraryManager">The library manager.</param>
    /// <param name="logger">The logger.</param>
    public LibraryAnalyzer(ILibraryManager libraryManager, ILogger<LibraryAnalyzer> logger)
    {
        _libraryManager = libraryManager;
        _logger = logger;
        _libraryManager.ItemAdded += OnLibraryChanged;
        _libraryManager.ItemRemoved += OnLibraryChanged;
        _libraryManager.ItemUpdated += OnLibraryChanged;
    }

    /// <summary>
    /// Gets the last analysis, running a new one if the libraries changed since or if it is older than 10 minutes.
    /// </summary>
    /// <returns>The summary.</returns>
    public LibrarySummaryDto GetSummary()
    {
        LibrarySummaryDto? last;
        lock (_lock)
        {
            last = _last;
        }

        return last is not null && !_stale && DateTime.UtcNow - last.AnalyzedAt < _maxAge ? last : Analyze();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _libraryManager.ItemAdded -= OnLibraryChanged;
        _libraryManager.ItemRemoved -= OnLibraryChanged;
        _libraryManager.ItemUpdated -= OnLibraryChanged;
    }

    /// <summary>
    /// Analyses the libraries now.
    /// </summary>
    /// <returns>The summary.</returns>
    public LibrarySummaryDto Analyze()
    {
        _stale = false;
        var config = Plugin.Instance?.Configuration ?? new PluginConfiguration();
        var included = new HashSet<string>(config.IncludedLibraryIds ?? Array.Empty<string>(), StringComparer.OrdinalIgnoreCase);
        var libraries = new List<LibraryInfoDto>();
        var analysed = new List<MediaCandidate>();
        var seen = new HashSet<Guid>();

        foreach (var folder in _libraryManager.GetVirtualFolders())
        {
            if (folder.CollectionType is not (null or CollectionTypeOptions.movies or CollectionTypeOptions.tvshows or CollectionTypeOptions.homevideos)
                || !Guid.TryParse(folder.ItemId, out var libraryId))
            {
                continue;
            }

            var items = _libraryManager.GetItemList(new InternalItemsQuery
            {
                IncludeItemTypes = new[] { BaseItemKind.Movie, BaseItemKind.Series },
                Recursive = true,
                IsVirtualItem = false,
                AncestorIds = new[] { libraryId }
            });

            var movies = items.Count(i => i is not Series);
            var series = items.Count(i => i is Series);
            var isIncluded = included.Count == 0 || included.Contains(folder.ItemId) || included.Contains(libraryId.ToString("N"));
            libraries.Add(new LibraryInfoDto(libraryId.ToString("N"), folder.Name, folder.CollectionType?.ToString() ?? "mixed", movies, series, isIncluded));

            if (isIncluded)
            {
                analysed.AddRange(items.Where(i => seen.Add(i.Id)).Select(i => new MediaCandidate
                {
                    Id = i.Id,
                    Name = i.Name ?? string.Empty,
                    Kind = i is Series ? MediaKind.Series : MediaKind.Movie,
                    Genres = i.Genres ?? Array.Empty<string>()
                }));
            }
        }

        var summary = new LibrarySummaryDto
        {
            AnalyzedAt = DateTime.UtcNow,
            Libraries = libraries.OrderBy(l => l.Name, StringComparer.CurrentCultureIgnoreCase).ToList(),
            Genres = RandomMediaService.CountGenres(analysed),
            MovieCount = analysed.Count(i => i.Kind == MediaKind.Movie),
            SeriesCount = analysed.Count(i => i.Kind == MediaKind.Series)
        };

        lock (_lock)
        {
            _last = summary;
        }

        _logger.LogInformation(
            "Random Card: analysed {LibraryCount} libraries, {MovieCount} movies, {SeriesCount} series, {GenreCount} genres",
            libraries.Count,
            summary.MovieCount,
            summary.SeriesCount,
            summary.Genres.Count);
        return summary;
    }

    private void OnLibraryChanged(object? sender, ItemChangeEventArgs e) => _stale = true;
}
