using System.Reflection;
using System.Security.Claims;
using System.Text.RegularExpressions;
using System.Xml.Serialization;
using Jellyfin.Plugin.RandomCard.Api;
using Jellyfin.Plugin.RandomCard.Configuration;
using MediaBrowser.Controller.Plugins;
using MediaBrowser.Model.Tasks;

namespace Jellyfin.Plugin.RandomCard.Tests;

/// <summary>
/// Checks that the plugin follows the Jellyfin plugin template conventions so that
/// Jellyfin can load it, display its settings page and save its settings.
/// </summary>
public partial class PluginTemplateTests
{
    private static readonly Assembly PluginAssembly = typeof(Plugin).Assembly;

    [Fact]
    public void BuildYaml_MatchesThePlugin()
    {
        var yaml = File.ReadAllText(FindRepoFile("build.yaml"));
        Assert.Contains($"guid: \"{Plugin.PluginId}\"", yaml, StringComparison.Ordinal);
        Assert.Contains("framework: \"net10.0\"", yaml, StringComparison.Ordinal);
        Assert.Contains("targetAbi: \"12.", yaml, StringComparison.Ordinal);
        Assert.Contains("Jellyfin.Plugin.RandomCard.dll", yaml, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Jellyfin.Plugin.RandomCard.Configuration.configPage.html")]
    [InlineData("Jellyfin.Plugin.RandomCard.Web.randomCard.js")]
    [InlineData("Jellyfin.Plugin.RandomCard.Web.randomCard.css")]
    public void WebResources_AreEmbedded(string name)
    {
        using var stream = PluginAssembly.GetManifestResourceStream(name);
        Assert.NotNull(stream);
        Assert.True(stream!.Length > 100);
    }

    [Fact]
    public void ConfigPage_IsDeclaredLikeTheTemplate()
    {
        var html = ReadResource("Jellyfin.Plugin.RandomCard.Configuration.configPage.html");
        Assert.Contains("data-role=\"page\" class=\"page type-interior pluginConfigurationPage\"", html, StringComparison.Ordinal);
        Assert.Contains("data-require=\"emby-input,emby-button,emby-select,emby-checkbox\"", html, StringComparison.Ordinal);
        Assert.Contains($"pluginUniqueId: '{Plugin.PluginId}'", html, StringComparison.Ordinal);
        Assert.Contains("ApiClient.getPluginConfiguration", html, StringComparison.Ordinal);
        Assert.Contains("ApiClient.updatePluginConfiguration", html, StringComparison.Ordinal);
        Assert.Contains("Dashboard.processPluginConfigurationUpdateResult", html, StringComparison.Ordinal);
    }

    [Fact]
    public void ConfigPage_EditsEveryConfigurationProperty()
    {
        var html = ReadResource("Jellyfin.Plugin.RandomCard.Configuration.configPage.html");
        var ids = InputIdRegex().Matches(html).Select(m => m.Groups[1].Value).ToHashSet();
        var properties = typeof(PluginConfiguration).GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Select(p => p.Name)
            .ToList();

        foreach (var property in properties.Where(p => p is not "IncludedLibraryIds" and not "EnabledGenres"))
        {
            Assert.True(ids.Contains(property), $"The settings page has no field for {property}");
        }

        // Every field of the page is a configuration property (no typo between the page and the model).
        foreach (var id in ids)
        {
            Assert.Contains(id, properties);
        }

        Assert.Contains("config.IncludedLibraryIds", html, StringComparison.Ordinal);
        Assert.Contains("config.EnabledGenres", html, StringComparison.Ordinal);
    }

    [Fact]
    public void ConfigPage_SelectOptionsMatchTheEnums()
    {
        var html = ReadResource("Jellyfin.Plugin.RandomCard.Configuration.configPage.html");
        AssertOptions<CardDisplayMode>(html, "DisplayMode");
        AssertOptions<CardLogoSource>(html, "LogoSource");
        AssertOptions<CardImageSource>(html, "ImageSource");
        AssertOptions<CardImageType>(html, "ImageType");
        AssertOptions<CardPosition>(html, "Position");
    }

    [Fact]
    public void Configuration_RoundTripsThroughXml()
    {
        // Jellyfin stores plugin configurations with the XML serializer.
        var config = new PluginConfiguration
        {
            CardText = "Hasard",
            DisplayMode = CardDisplayMode.Logo,
            IncludedLibraryIds = new[] { "db4c1708cbb5dd1676284a40f2950aba" },
            EnabledGenres = new[] { "Action", "Science-Fiction" },
            GenreWeight = 4.5,
            SuggestionPoolSize = 7
        };
        var serializer = new XmlSerializer(typeof(PluginConfiguration));
        using var writer = new StringWriter();
        serializer.Serialize(writer, config);
        using var reader = new StringReader(writer.ToString());
        var copy = (PluginConfiguration)serializer.Deserialize(reader)!;

        Assert.Equal("Hasard", copy.CardText);
        Assert.Equal(CardDisplayMode.Logo, copy.DisplayMode);
        Assert.Equal(config.IncludedLibraryIds, copy.IncludedLibraryIds);
        Assert.Equal(config.EnabledGenres, copy.EnabledGenres);
        Assert.Equal(4.5, copy.GenreWeight);
        Assert.Equal(7, copy.SuggestionPoolSize);
    }

    [Fact]
    public void Configuration_HasSensibleDefaults()
    {
        var config = new PluginConfiguration();
        Assert.True(config.EnableCard);
        Assert.Equal(CardDisplayMode.TextAndLogo, config.DisplayMode);
        Assert.True(config.EnableGenresMode && config.EnableSimilarMode && config.EnableRecommendedMode && config.EnableRandomMode);
        Assert.Empty(config.IncludedLibraryIds);
        Assert.Empty(config.EnabledGenres);
        Assert.True(config.EnableBuiltInInjection);
    }

    [Fact]
    public void Plugin_ExposesItsServicesToJellyfin()
    {
        Assert.Contains(PluginAssembly.GetTypes(), t => typeof(IPluginServiceRegistrator).IsAssignableFrom(t) && !t.IsAbstract);
        Assert.Contains(PluginAssembly.GetTypes(), t => typeof(IScheduledTask).IsAssignableFrom(t) && !t.IsAbstract);
        Assert.Equal(Guid.Parse(Plugin.PluginId), Guid.Parse("4b29818b-39e3-4ba4-828a-cc1e8075f8b4"));
    }

    [Fact]
    public void Controller_ReadsTheJellyfinUserIdClaim()
    {
        var id = Guid.NewGuid();
        var principal = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim("Jellyfin-UserId", id.ToString()) }, "Custom"));
        Assert.Equal(id, RandomCardController.GetUserId(principal));
        Assert.Equal(Guid.Empty, RandomCardController.GetUserId(new ClaimsPrincipal()));
        Assert.Equal(Guid.Empty, RandomCardController.GetUserId(null));
    }

    [Fact]
    public void ClientScript_UsesTheSameEndpointsAsTheController()
    {
        var js = ReadResource("Jellyfin.Plugin.RandomCard.Web.randomCard.js");
        foreach (var endpoint in new[] { "RandomCard/Settings", "RandomCard/CardImage", "RandomCard/Genres", "RandomCard/Search", "RandomCard/Suggest", "RandomCard/ClientStyle" })
        {
            Assert.Contains(endpoint, js, StringComparison.Ordinal);
        }

        var routes = typeof(RandomCardController).GetMethods()
            .SelectMany(m => m.GetCustomAttributes<Microsoft.AspNetCore.Mvc.Routing.HttpMethodAttribute>())
            .Select(a => a.Template)
            .ToList();
        Assert.Contains("Settings", routes);
        Assert.Contains("CardImage", routes);
        Assert.Contains("Genres", routes);
        Assert.Contains("Search", routes);
        Assert.Contains("Suggest", routes);
        Assert.Contains("ClientScript", routes);
        Assert.Contains("ClientStyle", routes);
    }

    internal static string FindRepoFile(string name)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, name)))
        {
            dir = dir.Parent;
        }

        return dir is null ? throw new FileNotFoundException(name) : Path.Combine(dir.FullName, name);
    }

    private static string ReadResource(string name)
    {
        using var stream = PluginAssembly.GetManifestResourceStream(name)!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private static void AssertOptions<TEnum>(string html, string selectId)
        where TEnum : struct, Enum
    {
        var select = Regex.Match(html, $"<select[^>]*id=\"{selectId}\"[\\s\\S]*?</select>").Value;
        var values = Regex.Matches(select, "value=\"([^\"]+)\"").Select(m => m.Groups[1].Value).OrderBy(v => v).ToList();
        Assert.Equal(Enum.GetNames<TEnum>().OrderBy(v => v), values);
    }

    [GeneratedRegex("<(?:input|select)[^>]*\\sid=\"([A-Za-z]+)\"")]
    private static partial Regex InputIdRegex();
}
