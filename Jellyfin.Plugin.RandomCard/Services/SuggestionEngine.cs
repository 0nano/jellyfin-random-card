using System;
using System.Collections.Generic;
using System.Linq;
using Jellyfin.Plugin.RandomCard.Model;

namespace Jellyfin.Plugin.RandomCard.Services;

/// <summary>
/// Pure suggestion logic: filtering, similarity scoring, history profile and weighted random pick.
/// It does not depend on Jellyfin so it is fully unit testable.
/// </summary>
public sealed class SuggestionEngine
{
    private readonly IRandomSource _random;

    /// <summary>
    /// Initializes a new instance of the <see cref="SuggestionEngine"/> class.
    /// </summary>
    /// <param name="random">The random source.</param>
    public SuggestionEngine(IRandomSource random)
    {
        _random = random;
    }

    /// <summary>
    /// Applies the common criteria to a list of candidates.
    /// </summary>
    /// <param name="candidates">All candidates.</param>
    /// <param name="criteria">The criteria.</param>
    /// <returns>The filtered candidates.</returns>
    public static IReadOnlyList<MediaCandidate> Filter(IEnumerable<MediaCandidate> candidates, SuggestionCriteria criteria)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        ArgumentNullException.ThrowIfNull(criteria);

        var excluded = new HashSet<Guid>(criteria.ExcludedIds);
        var genres = criteria.Genres
            .Where(g => !string.IsNullOrWhiteSpace(g))
            .Select(g => g.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        return candidates.Where(c =>
            {
                if (criteria.Kind != MediaKind.All && c.Kind != criteria.Kind)
                {
                    return false;
                }

                if (excluded.Contains(c.Id))
                {
                    return false;
                }

                if (criteria.ExcludePlayed && c.Played)
                {
                    return false;
                }

                if (criteria.MinCommunityRating > 0 && (c.CommunityRating ?? 0) < criteria.MinCommunityRating)
                {
                    return false;
                }

                if (genres.Count > 0)
                {
                    var itemGenres = new HashSet<string>(c.Genres, StringComparer.OrdinalIgnoreCase);
                    return criteria.MatchAllGenres
                        ? genres.All(itemGenres.Contains)
                        : genres.Any(itemGenres.Contains);
                }

                return true;
            })
            .ToList();
    }

    /// <summary>
    /// Picks a random candidate without any other criteria than <paramref name="criteria"/>.
    /// </summary>
    /// <param name="candidates">All candidates.</param>
    /// <param name="criteria">The criteria.</param>
    /// <param name="mode">The mode to report in the result.</param>
    /// <returns>The suggestion or null if nothing matches.</returns>
    public Suggestion? PickRandom(IEnumerable<MediaCandidate> candidates, SuggestionCriteria criteria, SuggestionMode mode = SuggestionMode.Random)
    {
        var filtered = Filter(candidates, criteria);
        if (filtered.Count == 0)
        {
            return null;
        }

        var item = filtered[_random.NextInt(filtered.Count)];
        var wanted = new HashSet<string>(criteria.Genres, StringComparer.OrdinalIgnoreCase);
        return new Suggestion
        {
            Item = item,
            Mode = mode,
            CandidateCount = filtered.Count,
            SharedGenres = mode == SuggestionMode.Genres ? item.Genres.Where(wanted.Contains).ToList() : Array.Empty<string>()
        };
    }

    /// <summary>
    /// Suggests a media linked to the <paramref name="seeds"/> the user liked.
    /// </summary>
    /// <param name="seeds">The titles the user liked.</param>
    /// <param name="candidates">All candidates.</param>
    /// <param name="criteria">The criteria.</param>
    /// <param name="weights">The similarity weights.</param>
    /// <param name="poolSize">Number of best candidates the result is randomly picked from.</param>
    /// <returns>The suggestion or null if nothing matches.</returns>
    public Suggestion? SuggestSimilar(
        IReadOnlyCollection<MediaCandidate> seeds,
        IEnumerable<MediaCandidate> candidates,
        SuggestionCriteria criteria,
        SimilarityWeights weights,
        int poolSize)
    {
        ArgumentNullException.ThrowIfNull(seeds);
        ArgumentNullException.ThrowIfNull(criteria);
        if (seeds.Count == 0)
        {
            return null;
        }

        var profile = FeatureProfile.FromItems(seeds.Select(s => (s, 1d)));
        var withoutSeeds = new SuggestionCriteria
        {
            Kind = criteria.Kind,
            Genres = criteria.Genres,
            MatchAllGenres = criteria.MatchAllGenres,
            ExcludePlayed = criteria.ExcludePlayed,
            MinCommunityRating = criteria.MinCommunityRating,
            ExcludedIds = criteria.ExcludedIds.Concat(seeds.Select(s => s.Id)).ToList()
        };

        return SuggestFromProfile(profile, candidates, withoutSeeds, weights, poolSize, SuggestionMode.Similar);
    }

    /// <summary>
    /// Suggests a media from the user's watch history.
    /// </summary>
    /// <param name="history">Watched medias, most recent first.</param>
    /// <param name="candidates">All candidates.</param>
    /// <param name="criteria">The criteria (watched medias are always excluded).</param>
    /// <param name="weights">The similarity weights.</param>
    /// <param name="poolSize">Number of best candidates the result is randomly picked from.</param>
    /// <returns>The suggestion or null if nothing matches.</returns>
    public Suggestion? SuggestFromHistory(
        IReadOnlyList<MediaCandidate> history,
        IEnumerable<MediaCandidate> candidates,
        SuggestionCriteria criteria,
        SimilarityWeights weights,
        int poolSize)
    {
        ArgumentNullException.ThrowIfNull(history);
        ArgumentNullException.ThrowIfNull(criteria);
        if (history.Count == 0)
        {
            return null;
        }

        // Recent, favorite and re-watched items weigh more in the profile.
        var weighted = history.Select((item, index) =>
        {
            var recency = Math.Pow(0.5, index / 10d);
            var favorite = item.IsFavorite ? 2d : 1d;
            var replays = 1 + Math.Log(Math.Max(1, item.PlayCount));
            return (item, recency * favorite * replays);
        });

        var profile = FeatureProfile.FromItems(weighted);
        var unwatched = new SuggestionCriteria
        {
            Kind = criteria.Kind,
            Genres = criteria.Genres,
            MatchAllGenres = criteria.MatchAllGenres,
            ExcludePlayed = true,
            MinCommunityRating = criteria.MinCommunityRating,
            ExcludedIds = criteria.ExcludedIds.Concat(history.Select(h => h.Id)).ToList()
        };

        return SuggestFromProfile(profile, candidates, unwatched, weights, poolSize, SuggestionMode.Recommended);
    }

    /// <summary>
    /// Scores the candidates against a feature profile.
    /// </summary>
    /// <param name="profile">The profile.</param>
    /// <param name="candidates">The candidates (already filtered).</param>
    /// <param name="weights">The weights.</param>
    /// <returns>The scored candidates, best first, score &gt; 0 only.</returns>
    internal static IReadOnlyList<ScoredCandidate> Score(FeatureProfile profile, IEnumerable<MediaCandidate> candidates, SimilarityWeights weights)
    {
        var result = new List<ScoredCandidate>();
        foreach (var candidate in candidates)
        {
            var genres = Shared(candidate.Genres, profile.Genres);
            var studios = Shared(candidate.Studios, profile.Studios);
            var tags = Shared(candidate.Tags, profile.Tags);
            var actors = Shared(candidate.People.Where(p => p.Role == PersonRole.Actor).Select(p => p.Name), profile.Actors);
            var directors = Shared(candidate.People.Where(p => p.Role == PersonRole.Director).Select(p => p.Name), profile.Directors);

            // Genres are normalized by the number of genres of the candidate to avoid
            // favoring items tagged with every genre.
            var genreScore = genres.Count == 0 ? 0 : genres.Sum(g => profile.Genres[g]) / Math.Sqrt(Math.Max(1, candidate.Genres.Count));
            var score = (weights.Genre * genreScore)
                + (weights.Actor * actors.Sum(a => profile.Actors[a]))
                + (weights.Director * directors.Sum(d => profile.Directors[d]))
                + (weights.Studio * studios.Sum(s => profile.Studios[s]))
                + (weights.Tag * tags.Sum(t => profile.Tags[t]));

            if (score <= 0)
            {
                continue;
            }

            // Slight bonus for well rated medias (at most +10%).
            score *= 1 + (Math.Clamp(candidate.CommunityRating ?? 0, 0, 10) / 100d);

            result.Add(new ScoredCandidate(candidate, score, genres, actors, directors, studios, tags));
        }

        return result
            .OrderByDescending(r => r.Score)
            .ThenBy(r => r.Item.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>
    /// Weighted random pick among the <paramref name="poolSize"/> best candidates.
    /// The weight is the square of the score so that the closest titles are favored
    /// while keeping some variety.
    /// </summary>
    /// <param name="scored">Scored candidates, best first.</param>
    /// <param name="poolSize">Size of the pool.</param>
    /// <returns>The picked candidate.</returns>
    internal ScoredCandidate PickWeighted(IReadOnlyList<ScoredCandidate> scored, int poolSize)
    {
        var pool = scored.Take(Math.Max(1, poolSize)).ToList();
        var total = pool.Sum(p => p.Score * p.Score);
        var target = _random.NextDouble() * total;
        foreach (var candidate in pool)
        {
            target -= candidate.Score * candidate.Score;
            if (target < 0)
            {
                return candidate;
            }
        }

        return pool[^1];
    }

    private static List<string> Shared(IEnumerable<string> values, Dictionary<string, double> profile)
        => values.Where(v => !string.IsNullOrWhiteSpace(v) && profile.ContainsKey(v))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    private Suggestion? SuggestFromProfile(
        FeatureProfile profile,
        IEnumerable<MediaCandidate> candidates,
        SuggestionCriteria criteria,
        SimilarityWeights weights,
        int poolSize,
        SuggestionMode mode)
    {
        var filtered = Filter(candidates, criteria);
        if (filtered.Count == 0)
        {
            return null;
        }

        var scored = weights.AnyPositive ? Score(profile, filtered, weights) : Array.Empty<ScoredCandidate>();
        if (scored.Count == 0)
        {
            // Nothing is linked: fall back to a random pick so the user always gets an answer.
            var random = filtered[_random.NextInt(filtered.Count)];
            return new Suggestion { Item = random, Mode = mode, IsFallback = true, CandidateCount = filtered.Count };
        }

        var picked = PickWeighted(scored, poolSize);
        return new Suggestion
        {
            Item = picked.Item,
            Mode = mode,
            Score = picked.Score,
            CandidateCount = scored.Count,
            SharedGenres = picked.Genres,
            SharedActors = picked.Actors,
            SharedDirectors = picked.Directors,
            SharedStudios = picked.Studios,
            SharedTags = picked.Tags,
            LinkedTo = profile.SourcesSharing(picked)
        };
    }
}
