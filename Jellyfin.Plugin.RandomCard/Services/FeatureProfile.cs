using System;
using System.Collections.Generic;
using System.Linq;
using Jellyfin.Plugin.RandomCard.Model;

namespace Jellyfin.Plugin.RandomCard.Services;

/// <summary>
/// Weighted set of features (genres, people, studios, tags) built from reference medias.
/// Each feature value is in ]0, 1]: the weighted share of the reference medias having it.
/// </summary>
internal sealed class FeatureProfile
{
    private readonly List<MediaCandidate> _sources = new();

    private FeatureProfile()
    {
    }

    public Dictionary<string, double> Genres { get; } = new(StringComparer.OrdinalIgnoreCase);

    public Dictionary<string, double> Actors { get; } = new(StringComparer.OrdinalIgnoreCase);

    public Dictionary<string, double> Directors { get; } = new(StringComparer.OrdinalIgnoreCase);

    public Dictionary<string, double> Studios { get; } = new(StringComparer.OrdinalIgnoreCase);

    public Dictionary<string, double> Tags { get; } = new(StringComparer.OrdinalIgnoreCase);

    public static FeatureProfile FromItems(IEnumerable<(MediaCandidate Item, double Weight)> items)
    {
        var profile = new FeatureProfile();
        double total = 0;
        foreach (var (item, weight) in items)
        {
            if (weight <= 0)
            {
                continue;
            }

            total += weight;
            profile._sources.Add(item);
            Add(profile.Genres, item.Genres, weight);
            Add(profile.Studios, item.Studios, weight);
            Add(profile.Tags, item.Tags, weight);
            Add(profile.Actors, item.People.Where(p => p.Role == PersonRole.Actor).Select(p => p.Name), weight);
            Add(profile.Directors, item.People.Where(p => p.Role == PersonRole.Director).Select(p => p.Name), weight);
        }

        if (total > 0)
        {
            foreach (var dict in new[] { profile.Genres, profile.Studios, profile.Tags, profile.Actors, profile.Directors })
            {
                foreach (var key in dict.Keys.ToList())
                {
                    dict[key] /= total;
                }
            }
        }

        return profile;
    }

    /// <summary>
    /// Returns the names of the source medias sharing at least one feature with the scored candidate.
    /// </summary>
    /// <param name="scored">The scored candidate.</param>
    /// <returns>Names, at most 3.</returns>
    public IReadOnlyList<string> SourcesSharing(ScoredCandidate scored)
    {
        static bool Intersects(IEnumerable<string> a, IReadOnlyList<string> b)
            => b.Count > 0 && a.Any(x => b.Contains(x, StringComparer.OrdinalIgnoreCase));

        return _sources
            .Where(s => Intersects(s.Genres, scored.Genres)
                || Intersects(s.Studios, scored.Studios)
                || Intersects(s.Tags, scored.Tags)
                || Intersects(s.People.Select(p => p.Name), scored.Actors)
                || Intersects(s.People.Select(p => p.Name), scored.Directors))
            .Select(s => s.Name)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(3)
            .ToList();
    }

    private static void Add(Dictionary<string, double> dict, IEnumerable<string> values, double weight)
    {
        foreach (var value in values.Where(v => !string.IsNullOrWhiteSpace(v)).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            dict[value] = dict.GetValueOrDefault(value) + weight;
        }
    }
}
