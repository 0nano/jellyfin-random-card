using Jellyfin.Plugin.RandomCard.Model;
using Jellyfin.Plugin.RandomCard.Services;

namespace Jellyfin.Plugin.RandomCard.Tests;

/// <summary>
/// Deterministic random source returning scripted values (then cycling).
/// </summary>
internal sealed class ScriptedRandom : IRandomSource
{
    private readonly double[] _values;
    private int _index;

    public ScriptedRandom(params double[] values)
    {
        _values = values.Length == 0 ? new[] { 0d } : values;
    }

    public int Calls { get; private set; }

    public int NextInt(int maxExclusive)
    {
        var value = Next();
        return Math.Min(maxExclusive - 1, (int)(value * maxExclusive));
    }

    public double NextDouble() => Next();

    private double Next()
    {
        Calls++;
        var value = _values[_index % _values.Length];
        _index++;
        return value;
    }
}

internal static class TestData
{
    public static MediaCandidate Movie(
        string name,
        string[]? genres = null,
        string[]? actors = null,
        string? director = null,
        string[]? studios = null,
        string[]? tags = null,
        float? rating = null,
        bool played = false,
        bool favorite = false,
        int playCount = 0,
        bool backdrop = true,
        bool primary = true,
        bool thumb = false,
        bool logo = false)
        => Create(name, MediaKind.Movie, genres, actors, director, studios, tags, rating, played, favorite, playCount, backdrop, primary, thumb, logo);

    public static MediaCandidate Series(
        string name,
        string[]? genres = null,
        string[]? actors = null,
        string[]? studios = null,
        string[]? tags = null,
        float? rating = null,
        bool played = false,
        bool backdrop = true)
        => Create(name, MediaKind.Series, genres, actors, null, studios, tags, rating, played, false, played ? 1 : 0, backdrop, true, false, false);

    private static MediaCandidate Create(
        string name,
        MediaKind kind,
        string[]? genres,
        string[]? actors,
        string? director,
        string[]? studios,
        string[]? tags,
        float? rating,
        bool played,
        bool favorite,
        int playCount,
        bool backdrop,
        bool primary,
        bool thumb,
        bool logo)
    {
        var people = (actors ?? Array.Empty<string>()).Select(a => new MediaPerson(a, PersonRole.Actor)).ToList();
        if (director is not null)
        {
            people.Add(new MediaPerson(director, PersonRole.Director));
        }

        return new MediaCandidate
        {
            Id = Guid.NewGuid(),
            Name = name,
            Kind = kind,
            Year = 2020,
            CommunityRating = rating,
            Genres = genres ?? Array.Empty<string>(),
            Studios = studios ?? Array.Empty<string>(),
            Tags = tags ?? Array.Empty<string>(),
            People = people,
            Played = played,
            IsFavorite = favorite,
            PlayCount = playCount,
            HasBackdrop = backdrop,
            HasPrimary = primary,
            HasThumb = thumb,
            HasLogo = logo
        };
    }
}

/// <summary>
/// In-memory catalog.
/// </summary>
internal sealed class FakeCatalog : IMediaCatalog
{
    public List<MediaCandidate> Items { get; } = new();

    public List<MediaCandidate> History { get; } = new();

    public List<(MediaKind Kind, bool People)> CandidateCalls { get; } = new();

    public IReadOnlyList<MediaCandidate> GetCandidates(Guid userId, MediaKind kind, bool includePeople)
    {
        CandidateCalls.Add((kind, includePeople));
        return Items.Where(i => kind == MediaKind.All || i.Kind == kind)
            .Select(i => includePeople ? i : WithoutPeople(i))
            .ToList();
    }

    public IReadOnlyList<MediaCandidate> GetHistory(Guid userId, MediaKind kind, int limit)
        => History.Where(i => kind == MediaKind.All || i.Kind == kind).Take(limit).ToList();

    public IReadOnlyList<MediaCandidate> Search(Guid userId, string term, MediaKind kind, int limit)
        => Items.Where(i => i.Name.Contains(term, StringComparison.OrdinalIgnoreCase) && (kind == MediaKind.All || i.Kind == kind)).Take(limit).ToList();

    private static MediaCandidate WithoutPeople(MediaCandidate item) => new()
    {
        Id = item.Id,
        Name = item.Name,
        Kind = item.Kind,
        Year = item.Year,
        CommunityRating = item.CommunityRating,
        Genres = item.Genres,
        Studios = item.Studios,
        Tags = item.Tags,
        Played = item.Played,
        IsFavorite = item.IsFavorite,
        PlayCount = item.PlayCount,
        HasBackdrop = item.HasBackdrop,
        HasPrimary = item.HasPrimary,
        HasThumb = item.HasThumb,
        HasLogo = item.HasLogo
    };
}
