using Jellyfin.Plugin.RandomCard.Api.Dto;
using Jellyfin.Plugin.RandomCard.Configuration;
using Jellyfin.Plugin.RandomCard.Model;
using Jellyfin.Plugin.RandomCard.Services;

namespace Jellyfin.Plugin.RandomCard.Tests;

public class RandomMediaServiceTests
{
    private readonly FakeCatalog _catalog = new();
    private readonly PluginConfiguration _config = new();
    private readonly Guid _user = Guid.NewGuid();

    private RandomMediaService Service(params double[] random)
        => new(_catalog, new ScriptedRandom(random), () => _config);

    [Fact]
    public void ClientSettings_MirrorTheConfiguration()
    {
        _config.DisplayMode = CardDisplayMode.Logo;
        _config.LogoSource = CardLogoSource.MediaLogo;
        _config.CardText = "Hasard";
        _config.Position = CardPosition.First;
        _config.EnableSimilarMode = false;

        var settings = Service().GetClientSettings();

        Assert.Equal("Logo", settings.DisplayMode);
        Assert.Equal("MediaLogo", settings.LogoSource);
        Assert.Equal("Hasard", settings.CardText);
        Assert.Equal("First", settings.Position);
        Assert.False(settings.EnableSimilarMode);
        Assert.True(settings.EnableGenresMode);
    }

    [Theory]
    [InlineData(CardImageSource.Movies, "Movie")]
    [InlineData(CardImageSource.Series, "Show")]
    public void CardImage_UsesTheConfiguredSource(CardImageSource source, string expected)
    {
        _catalog.Items.Add(TestData.Movie("Movie"));
        _catalog.Items.Add(TestData.Series("Show"));
        _config.ImageSource = source;

        var image = Service(0).GetCardImage(_user);

        Assert.Equal(expected, image!.Name);
        Assert.Equal("Backdrop", image.ImageType);
    }

    [Fact]
    public void CardImage_PrefersItemsHavingTheConfiguredImageType()
    {
        _catalog.Items.Add(TestData.Movie("NoThumb"));
        _catalog.Items.Add(TestData.Movie("WithThumb", thumb: true, logo: true));
        _config.ImageType = CardImageType.Thumb;

        var image = Service(0).GetCardImage(_user);

        Assert.Equal("WithThumb", image!.Name);
        Assert.Equal("Thumb", image.ImageType);
        Assert.True(image.HasLogo);
    }

    [Fact]
    public void CardImage_FallsBackOnAnotherImageType()
    {
        _catalog.Items.Add(TestData.Movie("PosterOnly", backdrop: false));
        _config.ImageType = CardImageType.Thumb;

        var image = Service(0).GetCardImage(_user);

        Assert.Equal("Primary", image!.ImageType);
    }

    [Fact]
    public void CardImage_IsNullForAnEmptyServer()
    {
        Assert.Null(Service(0).GetCardImage(_user));
        _catalog.Items.Add(TestData.Movie("NoImage", backdrop: false, primary: false));
        Assert.Null(Service(0).GetCardImage(_user));
    }

    [Fact]
    public void Genres_AreCountedPerKindAndRestrictedToEnabledGenres()
    {
        _catalog.Items.Add(TestData.Movie("A", genres: new[] { "Action", "Drame" }));
        _catalog.Items.Add(TestData.Movie("B", genres: new[] { "action" }));
        _catalog.Items.Add(TestData.Series("C", genres: new[] { "Drame" }));

        var all = Service().GetGenres(_user, MediaKind.All);
        Assert.Equal(new[] { new GenreDto("Action", 2, 0), new GenreDto("Drame", 1, 1) }, all);

        _config.EnabledGenres = new[] { "Drame" };
        Assert.Equal(new[] { "Drame" }, Service().GetGenres(_user, MediaKind.All).Select(g => g.Name));
    }

    [Fact]
    public void Suggest_RejectsDisabledModes()
    {
        _catalog.Items.Add(TestData.Movie("A"));
        _config.EnableRandomMode = false;

        Assert.Throws<InvalidOperationException>(() => Service().Suggest(_user, new SuggestRequestDto { Mode = SuggestionMode.Random }));
    }

    [Fact]
    public void Suggest_GenresModeRequiresAnEnabledGenre()
    {
        _catalog.Items.Add(TestData.Movie("A", genres: new[] { "Action" }));
        _config.EnabledGenres = new[] { "Drame" };

        Assert.Throws<ArgumentException>(() => Service().Suggest(_user, new SuggestRequestDto { Mode = SuggestionMode.Genres }));
        Assert.Throws<ArgumentException>(() => Service().Suggest(_user, new SuggestRequestDto { Mode = SuggestionMode.Genres, Genres = new[] { "Action" } }));
    }

    [Fact]
    public void Suggest_GenresModeReturnsATitleOfTheGenre()
    {
        _catalog.Items.Add(TestData.Movie("Action", genres: new[] { "Action" }));
        _catalog.Items.Add(TestData.Movie("Drame", genres: new[] { "Drame" }));

        var suggestion = Service(0.99).Suggest(_user, new SuggestRequestDto { Mode = SuggestionMode.Genres, Genres = new[] { "Drame" } });

        Assert.Equal("Drame", suggestion!.Item.Name);
        Assert.Equal(SuggestionMode.Genres, suggestion.Mode);
    }

    [Fact]
    public void Suggest_RandomModeIgnoresGenresAndAppliesTheConfiguredMinimalRating()
    {
        _catalog.Items.Add(TestData.Movie("Bad", genres: new[] { "Action" }, rating: 3));
        _catalog.Items.Add(TestData.Movie("Good", genres: new[] { "Drame" }, rating: 8));
        _config.MinCommunityRating = 5;

        var suggestion = Service(0).Suggest(_user, new SuggestRequestDto { Mode = SuggestionMode.Random, Genres = new[] { "Action" } });

        Assert.Equal("Good", suggestion!.Item.Name);
        Assert.Equal(1, suggestion.CandidateCount);
    }

    [Fact]
    public void Suggest_HonorsExcludedIdsForAnotherDraw()
    {
        var a = TestData.Movie("A");
        _catalog.Items.Add(a);
        _catalog.Items.Add(TestData.Movie("B"));

        var suggestion = Service(0).Suggest(_user, new SuggestRequestDto { ExcludeItemIds = new[] { a.Id } });

        Assert.Equal("B", suggestion!.Item.Name);
        Assert.Null(Service(0).Suggest(_user, new SuggestRequestDto { Kind = MediaKind.Series }));
    }

    [Fact]
    public void Suggest_SimilarModeLoadsPeopleAndUsesTheSeeds()
    {
        var seed = TestData.Movie("Seed", actors: new[] { "Hugo" });
        _catalog.Items.Add(seed);
        _catalog.Items.Add(TestData.Movie("Linked", actors: new[] { "Hugo" }));
        _catalog.Items.Add(TestData.Movie("Other"));

        var suggestion = Service(0).Suggest(_user, new SuggestRequestDto { Mode = SuggestionMode.Similar, SeedItemIds = new[] { seed.Id } });

        Assert.Equal("Linked", suggestion!.Item.Name);
        Assert.Equal(new[] { "Hugo" }, suggestion.SharedActors);
        Assert.Contains((MediaKind.All, true), _catalog.CandidateCalls);
    }

    [Fact]
    public void Suggest_SimilarModeValidatesTheSeeds()
    {
        _catalog.Items.Add(TestData.Movie("A"));
        Assert.Throws<ArgumentException>(() => Service().Suggest(_user, new SuggestRequestDto { Mode = SuggestionMode.Similar }));
        Assert.Throws<ArgumentException>(() => Service().Suggest(_user, new SuggestRequestDto { Mode = SuggestionMode.Similar, SeedItemIds = new[] { Guid.NewGuid() } }));
    }

    [Fact]
    public void Suggest_RecommendedModeUsesTheHistory()
    {
        var watched = TestData.Series("Watched", genres: new[] { "Crime" }, played: true);
        _catalog.Items.Add(watched);
        _catalog.Items.Add(TestData.Series("Crime", genres: new[] { "Crime" }));
        _catalog.Items.Add(TestData.Series("Comedy", genres: new[] { "Comédie" }));
        _catalog.History.Add(watched);

        var suggestion = Service(0).Suggest(_user, new SuggestRequestDto { Mode = SuggestionMode.Recommended, Kind = MediaKind.Series });

        Assert.Equal("Crime", suggestion!.Item.Name);
        Assert.False(suggestion.IsFallback);
    }

    [Fact]
    public void Suggest_RecommendedModeWithoutHistoryProposesAnUnwatchedWellRatedTitle()
    {
        _catalog.Items.Add(TestData.Movie("Watched", rating: 9, played: true));
        _catalog.Items.Add(TestData.Movie("Unwatched", rating: 8));

        var suggestion = Service(0).Suggest(_user, new SuggestRequestDto { Mode = SuggestionMode.Recommended, Kind = MediaKind.Movie });

        Assert.Equal("Unwatched", suggestion!.Item.Name);
        Assert.True(suggestion.IsFallback);
        Assert.Equal(SuggestionMode.Recommended, suggestion.Mode);
    }

    [Fact]
    public void Search_MapsResults()
    {
        _catalog.Items.Add(TestData.Movie("Orbite Silencieuse"));
        var results = Service().Search(_user, "orbite", MediaKind.All);
        Assert.Equal("Orbite Silencieuse", Assert.Single(results).Name);
    }

    [Fact]
    public void SuggestionDto_CopiesEveryField()
    {
        var item = TestData.Movie("A", genres: new[] { "SF" }, rating: 7.5f, logo: true);
        var dto = SuggestionDto.From(new Suggestion
        {
            Item = item,
            Mode = SuggestionMode.Similar,
            CandidateCount = 3,
            SharedActors = new[] { "Léa" },
            LinkedTo = new[] { "B" }
        });

        Assert.Equal(item.Id, dto.ItemId);
        Assert.Equal("A", dto.Name);
        Assert.Equal(7.5f, dto.CommunityRating);
        Assert.True(dto.HasLogo);
        Assert.Equal(SuggestionMode.Similar, dto.Mode);
        Assert.Equal(new[] { "Léa" }, dto.SharedActors);
        Assert.Equal(new[] { "B" }, dto.LinkedTo);
    }
}
