using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Mime;
using System.Reflection;
using System.Security.Claims;
using Jellyfin.Plugin.RandomCard.Api.Dto;
using Jellyfin.Plugin.RandomCard.Model;
using Jellyfin.Plugin.RandomCard.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Jellyfin.Plugin.RandomCard.Api;

/// <summary>
/// API of the Random Card plugin.
/// </summary>
[ApiController]
[Route("RandomCard")]
[Produces(MediaTypeNames.Application.Json)]
public class RandomCardController : ControllerBase
{
    /// <summary>
    /// Claim holding the Jellyfin user id.
    /// </summary>
    internal const string UserIdClaim = "Jellyfin-UserId";

    private readonly RandomMediaService _service;
    private readonly LibraryAnalyzer _analyzer;

    /// <summary>
    /// Initializes a new instance of the <see cref="RandomCardController"/> class.
    /// </summary>
    /// <param name="service">The random media service.</param>
    /// <param name="analyzer">The library analyzer.</param>
    public RandomCardController(RandomMediaService service, LibraryAnalyzer analyzer)
    {
        _service = service;
        _analyzer = analyzer;
    }

    /// <summary>
    /// Gets the client script injected in jellyfin-web.
    /// </summary>
    /// <returns>The script.</returns>
    [HttpGet("ClientScript")]
    [AllowAnonymous]
    [Produces("application/javascript")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public ActionResult GetClientScript() => Resource("Web.randomCard.js", "application/javascript; charset=utf-8");

    /// <summary>
    /// Gets the client stylesheet.
    /// </summary>
    /// <returns>The stylesheet.</returns>
    [HttpGet("ClientStyle")]
    [AllowAnonymous]
    [Produces("text/css")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public ActionResult GetClientStyle() => Resource("Web.randomCard.css", "text/css; charset=utf-8");

    /// <summary>
    /// Gets the settings used by the client.
    /// </summary>
    /// <returns>The settings.</returns>
    [HttpGet("Settings")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public ActionResult<ClientSettingsDto> GetSettings() => _service.GetClientSettings();

    /// <summary>
    /// Gets the media used as card background.
    /// </summary>
    /// <returns>The media.</returns>
    [HttpGet("CardImage")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public ActionResult<CardImageDto> GetCardImage()
    {
        var image = _service.GetCardImage(GetUserId());
        return image is null ? NoContent() : image;
    }

    /// <summary>
    /// Gets the genres the user can choose from.
    /// </summary>
    /// <param name="kind">The kind of media.</param>
    /// <returns>The genres.</returns>
    [HttpGet("Genres")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public ActionResult<IReadOnlyList<GenreDto>> GetGenres([FromQuery] MediaKind kind = MediaKind.All)
        => Ok(_service.GetGenres(GetUserId(), kind));

    /// <summary>
    /// Searches titles the user liked.
    /// </summary>
    /// <param name="term">The search term.</param>
    /// <param name="kind">The kind of media.</param>
    /// <returns>The results.</returns>
    [HttpGet("Search")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public ActionResult<IReadOnlyList<SearchResultDto>> Search([FromQuery] string? term, [FromQuery] MediaKind kind = MediaKind.All)
        => Ok(_service.Search(GetUserId(), term ?? string.Empty, kind));

    /// <summary>
    /// Computes a suggestion.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <returns>The suggestion.</returns>
    [HttpPost("Suggest")]
    [Authorize]
    [Consumes(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public ActionResult<SuggestionDto> Suggest([FromBody] SuggestRequestDto request)
    {
        try
        {
            var suggestion = _service.Suggest(GetUserId(), request);
            return suggestion is null ? NoContent() : SuggestionDto.From(suggestion);
        }
        catch (InvalidOperationException ex)
        {
            return Problem(ex.Message, statusCode: StatusCodes.Status403Forbidden);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    /// <summary>
    /// Gets the last library analysis (administrators).
    /// </summary>
    /// <returns>The summary.</returns>
    [HttpGet("Library/Summary")]
    [Authorize(Policy = "RequiresElevation")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public ActionResult<LibrarySummaryDto> GetLibrarySummary() => _analyzer.GetSummary();

    /// <summary>
    /// Runs a library analysis now (administrators).
    /// </summary>
    /// <returns>The summary.</returns>
    [HttpPost("Library/Analyze")]
    [Authorize(Policy = "RequiresElevation")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public ActionResult<LibrarySummaryDto> Analyze() => _analyzer.Analyze();

    /// <summary>
    /// Reads the Jellyfin user id from the claims.
    /// </summary>
    /// <param name="principal">The principal.</param>
    /// <returns>The user id or <see cref="Guid.Empty"/>.</returns>
    internal static Guid GetUserId(ClaimsPrincipal? principal)
    {
        var value = principal?.Claims.FirstOrDefault(c => string.Equals(c.Type, UserIdClaim, StringComparison.Ordinal))?.Value;
        return Guid.TryParse(value, out var id) ? id : Guid.Empty;
    }

    private Guid GetUserId() => GetUserId(User);

    private ActionResult Resource(string name, string contentType)
    {
        var assembly = Assembly.GetExecutingAssembly();
        var resource = assembly.GetManifestResourceStream(typeof(Plugin).Namespace + "." + name);
        if (resource is null)
        {
            return NotFound();
        }

        Response.Headers.CacheControl = "no-cache";
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(resource, contentType);
    }
}
