using Jellyfin.Plugin.RandomCard.Model;
using Jellyfin.Plugin.RandomCard.Services;

namespace Jellyfin.Plugin.RandomCard.Tests;

public class SuggestionEngineTests
{
    private static readonly SimilarityWeights Weights = SimilarityWeights.Default;

    [Fact]
    public void Filter_KeepsOnlyRequestedKind()
    {
        var items = new[] { TestData.Movie("A"), TestData.Series("B") };

        Assert.Equal(new[] { "A" }, SuggestionEngine.Filter(items, new SuggestionCriteria { Kind = MediaKind.Movie }).Select(i => i.Name));
        Assert.Equal(new[] { "B" }, SuggestionEngine.Filter(items, new SuggestionCriteria { Kind = MediaKind.Series }).Select(i => i.Name));
        Assert.Equal(2, SuggestionEngine.Filter(items, new SuggestionCriteria { Kind = MediaKind.All }).Count);
    }

    [Fact]
    public void Filter_ExcludesPlayedRatingAndIds()
    {
        var played = TestData.Movie("Played", played: true, rating: 9);
        var low = TestData.Movie("Low", rating: 4);
        var excluded = TestData.Movie("Excluded", rating: 9);
        var ok = TestData.Movie("Ok", rating: 7);

        var result = SuggestionEngine.Filter(
            new[] { played, low, excluded, ok },
            new SuggestionCriteria { ExcludePlayed = true, MinCommunityRating = 6, ExcludedIds = new[] { excluded.Id } });

        Assert.Equal(new[] { "Ok" }, result.Select(i => i.Name));
    }

    [Fact]
    public void Filter_GenresAnyOrAllIgnoringCase()
    {
        var both = TestData.Movie("Both", genres: new[] { "Action", "Comédie" });
        var action = TestData.Movie("Action", genres: new[] { "Action" });
        var drama = TestData.Movie("Drama", genres: new[] { "Drame" });
        var items = new[] { both, action, drama };

        var any = SuggestionEngine.Filter(items, new SuggestionCriteria { Genres = new[] { "action", "COMÉDIE" } });
        var all = SuggestionEngine.Filter(items, new SuggestionCriteria { Genres = new[] { "action", "COMÉDIE" }, MatchAllGenres = true });

        Assert.Equal(new[] { "Both", "Action" }, any.Select(i => i.Name));
        Assert.Equal(new[] { "Both" }, all.Select(i => i.Name));
    }

    [Fact]
    public void PickRandom_ReturnsNullWhenNothingMatches()
    {
        var engine = new SuggestionEngine(new ScriptedRandom(0.5));
        Assert.Null(engine.PickRandom(Array.Empty<MediaCandidate>(), new SuggestionCriteria()));
        Assert.Null(engine.PickRandom(new[] { TestData.Movie("A") }, new SuggestionCriteria { Kind = MediaKind.Series }));
    }

    [Fact]
    public void PickRandom_UsesTheRandomSourceAndReportsCandidateCount()
    {
        var items = new[] { TestData.Movie("A"), TestData.Movie("B"), TestData.Movie("C"), TestData.Movie("D") };

        var first = new SuggestionEngine(new ScriptedRandom(0)).PickRandom(items, new SuggestionCriteria());
        var last = new SuggestionEngine(new ScriptedRandom(0.99)).PickRandom(items, new SuggestionCriteria());

        Assert.Equal("A", first!.Item.Name);
        Assert.Equal("D", last!.Item.Name);
        Assert.Equal(4, last.CandidateCount);
        Assert.Equal(SuggestionMode.Random, last.Mode);
        Assert.False(last.IsFallback);
    }

    [Fact]
    public void PickRandom_IsUniformOverManyDraws()
    {
        var items = Enumerable.Range(0, 5).Select(i => TestData.Movie("M" + i)).ToList();
        var engine = new SuggestionEngine(new CryptoRandomSource());
        var counts = new Dictionary<string, int>();
        for (var i = 0; i < 5000; i++)
        {
            var name = engine.PickRandom(items, new SuggestionCriteria())!.Item.Name;
            counts[name] = counts.GetValueOrDefault(name) + 1;
        }

        Assert.Equal(5, counts.Count);
        Assert.All(counts.Values, c => Assert.InRange(c, 800, 1200));
    }

    [Fact]
    public void PickRandom_GenresModeReportsMatchingGenres()
    {
        var item = TestData.Movie("A", genres: new[] { "Action", "Drame" });
        var suggestion = new SuggestionEngine(new ScriptedRandom(0)).PickRandom(
            new[] { item },
            new SuggestionCriteria { Genres = new[] { "drame" } },
            SuggestionMode.Genres);

        Assert.Equal(SuggestionMode.Genres, suggestion!.Mode);
        Assert.Equal(new[] { "Drame" }, suggestion.SharedGenres);
    }

    [Fact]
    public void SuggestSimilar_NeverReturnsTheSeedsAndExplainsTheLink()
    {
        var seed = TestData.Movie("Seed", genres: new[] { "SF", "Aventure" }, actors: new[] { "Léa" }, director: "Claire", studios: new[] { "Nébula" }, tags: new[] { "espace" });
        var best = TestData.Movie("Best", genres: new[] { "SF", "Aventure" }, actors: new[] { "Léa" }, director: "Claire", studios: new[] { "Nébula" }, tags: new[] { "espace" });
        var genreOnly = TestData.Movie("GenreOnly", genres: new[] { "SF" });
        var unrelated = TestData.Movie("Unrelated", genres: new[] { "Comédie" });

        // Pool of 1: the best match is always returned.
        var suggestion = new SuggestionEngine(new ScriptedRandom(0.99)).SuggestSimilar(
            new[] { seed }, new[] { seed, best, genreOnly, unrelated }, new SuggestionCriteria(), Weights, 1);

        Assert.NotNull(suggestion);
        Assert.Equal("Best", suggestion!.Item.Name);
        Assert.Equal(SuggestionMode.Similar, suggestion.Mode);
        Assert.False(suggestion.IsFallback);
        Assert.Equal(2, suggestion.CandidateCount); // Best and GenreOnly are linked.
        Assert.Equal(new[] { "SF", "Aventure" }, suggestion.SharedGenres);
        Assert.Equal(new[] { "Léa" }, suggestion.SharedActors);
        Assert.Equal(new[] { "Claire" }, suggestion.SharedDirectors);
        Assert.Equal(new[] { "Nébula" }, suggestion.SharedStudios);
        Assert.Equal(new[] { "espace" }, suggestion.SharedTags);
        Assert.Equal(new[] { "Seed" }, suggestion.LinkedTo);
    }

    [Fact]
    public void SuggestSimilar_NeverPicksAnUnlinkedTitleWhenALinkedOneExists()
    {
        var seed = TestData.Movie("Seed", actors: new[] { "Karim" });
        var linked = TestData.Movie("Linked", actors: new[] { "Karim" });
        var others = Enumerable.Range(0, 20).Select(i => TestData.Movie("Other" + i, genres: new[] { "Drame" })).ToList();
        var engine = new SuggestionEngine(new CryptoRandomSource());

        for (var i = 0; i < 50; i++)
        {
            var suggestion = engine.SuggestSimilar(new[] { seed }, others.Append(linked).Append(seed), new SuggestionCriteria(), Weights, 10);
            Assert.Equal("Linked", suggestion!.Item.Name);
        }
    }

    [Fact]
    public void SuggestSimilar_CanCrossKinds()
    {
        var seed = TestData.Movie("Seed", studios: new[] { "Pixel Lune" });
        var series = TestData.Series("Show", studios: new[] { "Pixel Lune" });

        var suggestion = new SuggestionEngine(new ScriptedRandom(0)).SuggestSimilar(
            new[] { seed }, new[] { seed, series }, new SuggestionCriteria { Kind = MediaKind.Series }, Weights, 5);

        Assert.Equal("Show", suggestion!.Item.Name);
        Assert.Equal(new[] { "Pixel Lune" }, suggestion.SharedStudios);
    }

    [Fact]
    public void SuggestSimilar_FallsBackToRandomWhenNothingIsLinked()
    {
        var seed = TestData.Movie("Seed", genres: new[] { "SF" });
        var other = TestData.Movie("Other", genres: new[] { "Drame" });

        var suggestion = new SuggestionEngine(new ScriptedRandom(0)).SuggestSimilar(
            new[] { seed }, new[] { seed, other }, new SuggestionCriteria(), Weights, 5);

        Assert.Equal("Other", suggestion!.Item.Name);
        Assert.True(suggestion.IsFallback);
    }

    [Fact]
    public void SuggestSimilar_ZeroWeightIgnoresTheFeature()
    {
        var seed = TestData.Movie("Seed", genres: new[] { "SF" }, actors: new[] { "Léa" });
        var sameActor = TestData.Movie("SameActor", actors: new[] { "Léa" });
        var sameGenre = TestData.Movie("SameGenre", genres: new[] { "SF" });
        var weights = new SimilarityWeights(Genre: 1, Actor: 0, Director: 0, Studio: 0, Tag: 0);

        var suggestion = new SuggestionEngine(new ScriptedRandom(0.99)).SuggestSimilar(
            new[] { seed }, new[] { sameActor, sameGenre }, new SuggestionCriteria(), weights, 10);

        Assert.Equal("SameGenre", suggestion!.Item.Name);
    }

    [Fact]
    public void SuggestSimilar_RequiresSeeds()
    {
        var engine = new SuggestionEngine(new ScriptedRandom(0));
        Assert.Null(engine.SuggestSimilar(Array.Empty<MediaCandidate>(), new[] { TestData.Movie("A") }, new SuggestionCriteria(), Weights, 5));
    }

    [Fact]
    public void SuggestFromHistory_ExcludesWatchedTitlesAndFollowsTheProfile()
    {
        var watched = TestData.Movie("Watched", genres: new[] { "Horreur" }, actors: new[] { "Emma" }, played: true);
        var horror = TestData.Movie("Horror", genres: new[] { "Horreur" }, actors: new[] { "Emma" });
        var comedy = TestData.Movie("Comedy", genres: new[] { "Comédie" });
        var alsoPlayed = TestData.Movie("AlsoPlayed", genres: new[] { "Horreur" }, played: true);

        var suggestion = new SuggestionEngine(new ScriptedRandom(0.99)).SuggestFromHistory(
            new[] { watched }, new[] { watched, horror, comedy, alsoPlayed }, new SuggestionCriteria { Kind = MediaKind.Movie }, Weights, 10);

        Assert.Equal("Horror", suggestion!.Item.Name);
        Assert.Equal(SuggestionMode.Recommended, suggestion.Mode);
        Assert.Contains("Watched", suggestion.LinkedTo);
    }

    [Fact]
    public void SuggestFromHistory_RecentAndFavoriteTitlesWeighMore()
    {
        var recentFavorite = TestData.Movie("RecentFav", genres: new[] { "Animation" }, favorite: true, played: true);
        var old = TestData.Movie("Old", genres: new[] { "Western" }, played: true);
        var history = new List<MediaCandidate> { recentFavorite };
        history.AddRange(Enumerable.Range(0, 30).Select(i => TestData.Movie("Filler" + i, played: true)));
        history.Add(old);

        var animation = TestData.Movie("Animation", genres: new[] { "Animation" });
        var western = TestData.Movie("Western", genres: new[] { "Western" });

        var suggestion = new SuggestionEngine(new ScriptedRandom(0)).SuggestFromHistory(
            history, new[] { animation, western }, new SuggestionCriteria(), Weights, 1);

        Assert.Equal("Animation", suggestion!.Item.Name);
    }

    [Fact]
    public void SuggestFromHistory_ReturnsNullWithoutHistory()
    {
        var engine = new SuggestionEngine(new ScriptedRandom(0));
        Assert.Null(engine.SuggestFromHistory(Array.Empty<MediaCandidate>(), new[] { TestData.Movie("A") }, new SuggestionCriteria(), Weights, 5));
    }

    [Fact]
    public void Score_NormalizesGenresAndRewardsRating()
    {
        var seed = TestData.Movie("Seed", genres: new[] { "SF" });
        var focused = TestData.Movie("Focused", genres: new[] { "SF" }, rating: 5);
        var everything = TestData.Movie("Everything", genres: new[] { "SF", "A", "B", "C", "D", "E", "F", "G", "H" }, rating: 5);
        var focusedWellRated = TestData.Movie("FocusedWellRated", genres: new[] { "SF" }, rating: 9);

        var profile = FeatureProfile.FromItems(new[] { (seed, 1d) });
        var scored = SuggestionEngine.Score(profile, new[] { everything, focused, focusedWellRated }, Weights);

        Assert.Equal(new[] { "FocusedWellRated", "Focused", "Everything" }, scored.Select(s => s.Item.Name));
    }

    [Fact]
    public void PickWeighted_FavorsHigherScores()
    {
        var engine = new SuggestionEngine(new CryptoRandomSource());
        var high = TestData.Movie("High");
        var low = TestData.Movie("Low");
        var scored = new[]
        {
            new ScoredCandidate(high, 3, Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>()),
            new ScoredCandidate(low, 1, Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>())
        };

        var highCount = Enumerable.Range(0, 2000).Count(_ => engine.PickWeighted(scored, 10).Item.Name == "High");

        // Weight = score², so the expected share of "High" is 9 / 10.
        Assert.InRange(highCount, 1700, 1900);
    }
}
