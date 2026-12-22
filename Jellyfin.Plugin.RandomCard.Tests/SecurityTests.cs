using System.Reflection;
using System.Security.Claims;
using System.Text.RegularExpressions;
using Jellyfin.Plugin.RandomCard.Api;
using Jellyfin.Plugin.RandomCard.Api.Dto;
using Jellyfin.Plugin.RandomCard.Configuration;
using Jellyfin.Plugin.RandomCard.Injection;
using Jellyfin.Plugin.RandomCard.Model;
using Jellyfin.Plugin.RandomCard.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;

namespace Jellyfin.Plugin.RandomCard.Tests;

/// <summary>
/// Security checks: authorization of every endpoint, library access of the users, request sizes,
/// and no HTML built from server data in the client.
/// </summary>
public class SecurityTests
{
    private static readonly Assembly PluginAssembly = typeof(Plugin).Assembly;

    // ------------------------------------------------------------ authorization

    public static TheoryData<string> Actions()
    {
        var data = new TheoryData<string>();
        foreach (var method in ControllerActions())
        {
            data.Add(method.Name);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Actions))]
    public void EveryEndpoint_DeclaresItsAuthorization(string action)
    {
        var method = ControllerActions().Single(m => m.Name == action);
        var authorize = method.GetCustomAttributes<AuthorizeAttribute>().ToList();
        var anonymous = method.GetCustomAttribute<AllowAnonymousAttribute>() is not null;
        Assert.True(authorize.Count > 0 ^ anonymous, $"{action}: exactly one of [Authorize] / [AllowAnonymous]");
    }

    [Fact]
    public void OnlyTheStaticClientFiles_AreAnonymous()
    {
        var anonymous = ControllerActions()
            .Where(m => m.GetCustomAttribute<AllowAnonymousAttribute>() is not null)
            .Select(m => m.Name)
            .OrderBy(n => n);
        Assert.Equal(new[] { nameof(RandomCardController.GetClientScript), nameof(RandomCardController.GetClientStyle) }, anonymous);
        Assert.Null(typeof(RandomCardController).GetCustomAttribute<AllowAnonymousAttribute>());
    }

    [Theory]
    [InlineData(nameof(RandomCardController.GetLibrarySummary))]
    [InlineData(nameof(RandomCardController.Analyze))]
    public void LibraryAnalysis_IsReservedToAdministrators(string action)
    {
        var method = ControllerActions().Single(m => m.Name == action);
        Assert.Contains(method.GetCustomAttributes<AuthorizeAttribute>(), a => a.Policy == "RequiresElevation");
    }

    [Fact]
    public void WritingEndpoints_AreNotGet()
    {
        Assert.NotNull(typeof(RandomCardController).GetMethod(nameof(RandomCardController.Analyze))!.GetCustomAttribute<HttpPostAttribute>());
        Assert.NotNull(typeof(RandomCardController).GetMethod(nameof(RandomCardController.Suggest))!.GetCustomAttribute<HttpPostAttribute>());
    }

    [Theory]
    [InlineData("UserId")]
    [InlineData(ClaimTypes.NameIdentifier)]
    [InlineData("sub")]
    public void TheUser_ComesOnlyFromTheJellyfinClaim(string otherClaim)
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(otherClaim, Guid.NewGuid().ToString()) }, "test"));
        Assert.Equal(Guid.Empty, RandomCardController.GetUserId(principal));
        Assert.Equal(Guid.Empty, RandomCardController.GetUserId(null));
    }

    // ---------------------------------------------------------- library access

    [Fact]
    public void SelectedLibraries_AreRestrictedToTheLibrariesOfTheUser()
    {
        Guid movies = Guid.NewGuid(), shows = Guid.NewGuid(), kids = Guid.NewGuid();

        // Settings select Movies + Shows, the user can only access Movies and Kids.
        Assert.Equal(new[] { movies }, JellyfinMediaCatalog.RestrictToUserLibraries(new[] { movies, shows }, new[] { movies, kids }));

        // None of the selected libraries is accessible: nothing (and never "everything").
        Assert.Empty(JellyfinMediaCatalog.RestrictToUserLibraries(new[] { shows }, new[] { movies, kids }));
        Assert.Empty(JellyfinMediaCatalog.RestrictToUserLibraries(new[] { shows }, Array.Empty<Guid>()));

        // No selection: Jellyfin applies the library access of the user itself.
        Assert.Empty(JellyfinMediaCatalog.RestrictToUserLibraries(Array.Empty<Guid>(), new[] { movies }));
    }

    [Fact]
    public void Catalog_ReturnsNothingWhenTheSelectedLibrariesAreNotAccessible()
    {
        // The source must not fall back to an unrestricted query when the intersection is empty.
        var source = File.ReadAllText(FindRepoFile("Jellyfin.Plugin.RandomCard/Services/JellyfinMediaCatalog.cs"));
        Assert.Matches(new Regex(@"if \(allowed\.Length == 0\)\s*\{\s*return null;"), source);
        Assert.Matches(new Regex(@"RestrictToUserLibraries\(included, UserLibraryIds\(user\)\)"), source);
        Assert.Matches(new Regex(@"new InternalItemsQuery\(user\)"), source);
    }

    // ------------------------------------------------------------ request sizes

    [Fact]
    public void OversizedRequests_AreRejected()
    {
        var service = new RandomMediaService(new FakeCatalog(), new ScriptedRandom(0), () => new PluginConfiguration());
        var user = Guid.NewGuid();
        var tooMany = new[]
        {
            new SuggestRequestDto { Mode = SuggestionMode.Genres, Genres = Enumerable.Range(0, RandomMediaService.MaxGenres + 1).Select(i => "g" + i).ToArray() },
            new SuggestRequestDto { Mode = SuggestionMode.Genres, Genres = new[] { new string('x', RandomMediaService.MaxGenreLength + 1) } },
            new SuggestRequestDto { Mode = SuggestionMode.Similar, SeedItemIds = Enumerable.Range(0, RandomMediaService.MaxSeeds + 1).Select(_ => Guid.NewGuid()).ToArray() },
            new SuggestRequestDto { ExcludeItemIds = Enumerable.Range(0, RandomMediaService.MaxExcludedItems + 1).Select(_ => Guid.NewGuid()).ToArray() },
            new SuggestRequestDto { Mode = (SuggestionMode)42 },
            new SuggestRequestDto { Kind = (MediaKind)42 },
            new SuggestRequestDto { MinCommunityRating = double.NaN }
        };
        foreach (var request in tooMany)
        {
            Assert.ThrowsAny<ArgumentException>(() => service.Suggest(user, request));
        }

        // Within the limits: accepted.
        RandomMediaService.ValidateSizes(new SuggestRequestDto
        {
            Genres = new[] { "Action" },
            SeedItemIds = new[] { Guid.NewGuid() },
            ExcludeItemIds = Enumerable.Range(0, RandomMediaService.MaxExcludedItems).Select(_ => Guid.NewGuid()).ToArray()
        });
    }

    [Fact]
    public void SearchTerms_AreTruncated()
    {
        var catalog = new RecordingCatalog();
        var service = new RandomMediaService(catalog, new ScriptedRandom(0), () => new PluginConfiguration());
        service.Search(Guid.NewGuid(), new string('a', 10_000), MediaKind.All);
        Assert.Equal(RandomMediaService.MaxSearchTermLength, catalog.LastTerm!.Length);
    }

    [Fact]
    public void Suggest_WithoutBody_IsABadRequest()
    {
        var service = new RandomMediaService(new FakeCatalog(), new ScriptedRandom(0), () => new PluginConfiguration());
        Assert.ThrowsAny<ArgumentException>(() => service.Suggest(Guid.NewGuid(), null!));
    }

    // ---------------------------------------------------------------- client

    [Fact]
    public void ClientScript_NeverBuildsHtmlFromData()
    {
        var js = ReadResource("Jellyfin.Plugin.RandomCard.Web.randomCard.js");

        // innerHTML is only used to empty a node, or by the el() helper for the constant dice icon.
        foreach (Match match in Regex.Matches(js, @"\.innerHTML\s*=\s*([^;]+);"))
        {
            Assert.True(match.Groups[1].Value.Trim() is "''" or "value", match.Value);
        }

        var htmlUses = Regex.Matches(js, @"\bhtml:\s*([A-Za-z_]+)").Select(m => m.Groups[1].Value).Distinct();
        Assert.Equal(new[] { "DICE_SVG" }, htmlUses);
        Assert.DoesNotMatch(new Regex(@"insertAdjacentHTML|outerHTML\s*=|document\.write|\beval\(|new Function\(|setTimeout\(\s*['""]"), js);

        // Texts coming from the server are set with textContent (el(..., { text: ... })).
        Assert.Contains("node.textContent = value", js, StringComparison.Ordinal);
    }

    [Fact]
    public void ClientScript_SendsTheTokenOnlyToTheJellyfinServer()
    {
        var js = ReadResource("Jellyfin.Plugin.RandomCard.Web.randomCard.js");
        // Every request goes through ApiClient.getUrl (the server the user is logged in).
        Assert.Single(Regex.Matches(js, @"\bfetch\("));
        Assert.Contains("fetch(client.getUrl(path, query || {})", js, StringComparison.Ordinal);
        Assert.DoesNotMatch(new Regex(@"https?://(?!www\.w3\.org)"), js);
    }

    [Fact]
    public void ConfigurationPage_EscapesEveryValueInsertedInHtml()
    {
        var html = ReadResource("Jellyfin.Plugin.RandomCard.Configuration.configPage.html");
        foreach (Match match in Regex.Matches(html, @"html \+= ([^;]+);"))
        {
            // Each concatenated expression is a literal, the checked attribute or an escaped value.
            foreach (var part in match.Groups[1].Value.Split(" + "))
            {
                var p = part.Trim();
                Assert.True(
                    p.StartsWith('\'') || p.StartsWith("randomCardEscape(", StringComparison.Ordinal) || p.StartsWith("name", StringComparison.Ordinal) || p.StartsWith("(checked", StringComparison.Ordinal),
                    $"unescaped value in the configuration page: {p}");
            }
        }
    }

    [Theory]
    [InlineData("<html><body><script>var a = '</body>';</script></body></html>")]
    [InlineData("<!DOCTYPE html><html><head></head><body></body></html>")]
    public void Injector_AddsOnlyTheConstantScriptTag(string html)
    {
        var result = ScriptInjector.Inject(html);
        Assert.Equal(html.Length + ScriptInjector.ScriptTag.Length, result.Length);
        Assert.Single(Regex.Matches(result, Regex.Escape(ScriptInjector.ScriptTag)));
        Assert.Matches("^<script data-random-card-script src=\"../RandomCard/ClientScript\" defer></script>$", ScriptInjector.ScriptTag);
    }

    [Fact]
    public void ClientFiles_AreServedWithNoSniff()
    {
        var controller = new RandomCardController(null!, null!)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };
        var result = controller.GetClientScript();
        Assert.IsType<FileStreamResult>(result);
        Assert.Equal("nosniff", controller.Response.Headers.XContentTypeOptions.ToString());
    }

    // ----------------------------------------------------------------- helpers

    private static IEnumerable<MethodInfo> ControllerActions()
        => typeof(RandomCardController).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(m => m.GetCustomAttributes().Any(a => a is HttpMethodAttribute));

    private static string ReadResource(string name)
    {
        using var stream = PluginAssembly.GetManifestResourceStream(name)!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private static string FindRepoFile(string relative)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, relative)))
        {
            dir = dir.Parent;
        }

        return dir is null ? throw new FileNotFoundException(relative) : Path.Combine(dir.FullName, relative);
    }

    private sealed class RecordingCatalog : IMediaCatalog
    {
        public string? LastTerm { get; private set; }

        public IReadOnlyList<MediaCandidate> GetCandidates(Guid userId, MediaKind kind, bool includePeople) => Array.Empty<MediaCandidate>();

        public IReadOnlyList<MediaCandidate> GetHistory(Guid userId, MediaKind kind, int limit) => Array.Empty<MediaCandidate>();

        public IReadOnlyList<MediaCandidate> Search(Guid userId, string term, MediaKind kind, int limit)
        {
            LastTerm = term;
            return Array.Empty<MediaCandidate>();
        }
    }
}
