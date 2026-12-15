using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Jellyfin.Plugin.RandomCard.Configuration;
using Microsoft.AspNetCore.Http;
using Microsoft.Net.Http.Headers;

namespace Jellyfin.Plugin.RandomCard.Injection;

/// <summary>
/// Adds the client script to /web/index.html when File Transformation does not do it.
/// </summary>
public sealed class IndexHtmlInjectionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly Func<PluginConfiguration?> _configuration;
    private readonly Func<bool> _fileTransformationActive;

    /// <summary>
    /// Initializes a new instance of the <see cref="IndexHtmlInjectionMiddleware"/> class.
    /// </summary>
    /// <param name="next">The next middleware.</param>
    public IndexHtmlInjectionMiddleware(RequestDelegate next)
        : this(next, () => Plugin.Instance?.Configuration, () => InjectionState.FileTransformationRegistered)
    {
    }

    internal IndexHtmlInjectionMiddleware(RequestDelegate next, Func<PluginConfiguration?> configuration, Func<bool> fileTransformationActive)
    {
        _next = next;
        _configuration = configuration;
        _fileTransformationActive = fileTransformationActive;
    }

    /// <summary>
    /// Returns true when the request targets the jellyfin-web entry document.
    /// </summary>
    /// <param name="path">The request path.</param>
    /// <returns>True for index.html.</returns>
    public static bool IsIndexRequest(string? path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return false;
        }

        return path.EndsWith("/web/index.html", StringComparison.OrdinalIgnoreCase)
            || path.EndsWith("/web/", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Processes a request.
    /// </summary>
    /// <param name="context">The http context.</param>
    /// <returns>A task.</returns>
    public async Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var config = _configuration();
        if (!HttpMethods.IsGet(context.Request.Method)
            || !IsIndexRequest(context.Request.Path.Value)
            || _fileTransformationActive()
            || (config is not null && !config.EnableBuiltInInjection))
        {
            await _next(context).ConfigureAwait(false);
            return;
        }

        // Get the full, uncompressed document.
        context.Request.Headers.Remove(HeaderNames.AcceptEncoding);
        context.Request.Headers.Remove(HeaderNames.IfNoneMatch);
        context.Request.Headers.Remove(HeaderNames.IfModifiedSince);
        context.Request.Headers.Remove(HeaderNames.Range);

        var originalBody = context.Response.Body;
        using var buffer = new MemoryStream();
        context.Response.Body = buffer;
        try
        {
            await _next(context).ConfigureAwait(false);
        }
        finally
        {
            context.Response.Body = originalBody;
        }

        var contentType = context.Response.ContentType ?? string.Empty;
        var encoded = !string.IsNullOrEmpty(context.Response.Headers.ContentEncoding.ToString());
        if (context.Response.StatusCode != StatusCodes.Status200OK
            || encoded
            || !contentType.Contains("html", StringComparison.OrdinalIgnoreCase))
        {
            buffer.Position = 0;
            await buffer.CopyToAsync(originalBody).ConfigureAwait(false);
            return;
        }

        var html = Encoding.UTF8.GetString(buffer.ToArray());
        var bytes = Encoding.UTF8.GetBytes(ScriptInjector.Inject(html));
        context.Response.Headers.Remove(HeaderNames.ETag);
        context.Response.Headers.Remove(HeaderNames.LastModified);
        context.Response.Headers.Remove(HeaderNames.AcceptRanges);
        context.Response.Headers.CacheControl = "no-cache";
        context.Response.ContentLength = bytes.Length;
        await originalBody.WriteAsync(bytes).ConfigureAwait(false);
    }
}
