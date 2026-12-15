using System;

namespace Jellyfin.Plugin.RandomCard.Injection;

/// <summary>
/// Adds the client script tag to the jellyfin-web index.html.
/// </summary>
public static class ScriptInjector
{
    /// <summary>
    /// Marker used to detect an already injected document.
    /// </summary>
    public const string Marker = "data-random-card-script";

    /// <summary>
    /// The tag injected. The URL is relative to /web/ so that it works with any base URL.
    /// </summary>
    public const string ScriptTag = "<script " + Marker + " src=\"../RandomCard/ClientScript\" defer></script>";

    /// <summary>
    /// Injects the script tag before the closing body tag (or at the end of an html document
    /// without closing body tag). Anything that is not an html document is returned unchanged.
    /// The operation is idempotent.
    /// </summary>
    /// <param name="html">The original html.</param>
    /// <returns>The html including the script tag.</returns>
    public static string Inject(string? html)
    {
        if (string.IsNullOrEmpty(html))
        {
            return html ?? string.Empty;
        }

        if (html.Contains(Marker, StringComparison.OrdinalIgnoreCase))
        {
            return html;
        }

        var index = html.LastIndexOf("</body>", StringComparison.OrdinalIgnoreCase);
        if (index >= 0)
        {
            return html.Insert(index, ScriptTag);
        }

        return IsHtmlDocument(html) ? html + ScriptTag : html;
    }

    private static bool IsHtmlDocument(string content)
    {
        var start = content.AsSpan().TrimStart();
        return start.StartsWith("<!doctype html", StringComparison.OrdinalIgnoreCase)
            || start.StartsWith("<html", StringComparison.OrdinalIgnoreCase);
    }
}
