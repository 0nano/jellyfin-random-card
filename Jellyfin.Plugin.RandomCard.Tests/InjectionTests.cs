using System.Text;
using Jellyfin.Plugin.RandomCard.Configuration;
using Jellyfin.Plugin.RandomCard.Injection;
using Microsoft.AspNetCore.Http;

namespace Jellyfin.Plugin.RandomCard.Tests;

public class InjectionTests
{
    private const string IndexHtml = "<!doctype html><html><head></head><body><div id=\"reactRoot\"></div></body></html>";

    [Fact]
    public void Inject_AddsTheScriptBeforeTheClosingBodyTag()
    {
        var result = ScriptInjector.Inject(IndexHtml);
        Assert.EndsWith(ScriptInjector.ScriptTag + "</body></html>", result, StringComparison.Ordinal);
    }

    [Fact]
    public void Inject_IsIdempotent()
    {
        var once = ScriptInjector.Inject(IndexHtml);
        Assert.Equal(once, ScriptInjector.Inject(once));
    }

    [Fact]
    public void Inject_AppendsToAnHtmlDocumentWithoutBody()
    {
        Assert.Equal("<html><p>x</p>" + ScriptInjector.ScriptTag, ScriptInjector.Inject("<html><p>x</p>"));
    }

    [Theory]
    [InlineData("\"use strict\";(self.webpackChunk=self.webpackChunk||[]).push([[17244],{}]);")]
    [InlineData("body{color:red}")]
    [InlineData("")]
    [InlineData(null)]
    public void Inject_LeavesNonHtmlContentUntouched(string? content)
    {
        // File Transformation uses "index.html" as a non anchored regex: it also hands chunks such as
        // "session-login-index-html.*.chunk.js" to the index.html pipeline.
        Assert.Equal(content ?? string.Empty, ScriptInjector.Inject(content));
    }

    [Fact]
    public void FileTransformationCallback_TransformsTheContents()
    {
        var result = FileTransformationCallbacks.IndexHtml(new FileTransformationPayload { Contents = IndexHtml });
        Assert.Contains(ScriptInjector.ScriptTag, result, StringComparison.Ordinal);
    }

    [Fact]
    public void FileTransformationCallback_HasTheSignatureExpectedByFileTransformation()
    {
        // File Transformation resolves the callback by reflection: a public static method taking one
        // parameter whose "contents" property is filled from json, returning the new content as string.
        var method = typeof(FileTransformationCallbacks).GetMethod(nameof(FileTransformationCallbacks.IndexHtml));
        Assert.NotNull(method);
        Assert.True(method!.IsStatic && method.IsPublic);
        Assert.Equal(typeof(string), method.ReturnType);
        var parameter = Assert.Single(method.GetParameters());
        Assert.NotNull(parameter.ParameterType.GetProperty("Contents"));
        Assert.Equal("index.html", FileTransformationRegistrar.FileNamePattern);
    }

    [Theory]
    [InlineData("/web/index.html", true)]
    [InlineData("/web/", true)]
    [InlineData("/jellyfin/web/index.html", true)]
    [InlineData("/web/main.jellyfin.bundle.js", false)]
    [InlineData("/web/session-login-index-html.748f.chunk.js", false)]
    [InlineData("/Items", false)]
    [InlineData("", false)]
    public void IsIndexRequest_MatchesOnlyTheEntryDocument(string path, bool expected)
    {
        Assert.Equal(expected, IndexHtmlInjectionMiddleware.IsIndexRequest(path));
    }

    [Fact]
    public async Task Middleware_InjectsIntoIndexHtmlAndAsksForAnUncompressedBody()
    {
        string? acceptEncodingSeenByJellyfin = "not called";
        var middleware = new IndexHtmlInjectionMiddleware(
            ctx =>
            {
                acceptEncodingSeenByJellyfin = ctx.Request.Headers.AcceptEncoding.ToString();
                return WriteHtml(ctx, IndexHtml);
            },
            () => new PluginConfiguration(),
            () => false);

        var (context, body) = Context("/web/index.html");
        context.Request.Headers.AcceptEncoding = "gzip, br";
        context.Request.Headers.IfNoneMatch = "\"abc\"";
        await middleware.InvokeAsync(context);

        var html = ReadBody(body);
        Assert.Equal(string.Empty, acceptEncodingSeenByJellyfin);
        Assert.Contains(ScriptInjector.ScriptTag, html, StringComparison.Ordinal);
        Assert.Equal(Encoding.UTF8.GetByteCount(html), context.Response.ContentLength);
        Assert.Equal("no-cache", context.Response.Headers.CacheControl.ToString());
        Assert.False(context.Response.Headers.ContainsKey("ETag"));
    }

    [Theory]
    [InlineData("/web/main.js", true, false)]
    [InlineData("/web/index.html", false, false)]
    [InlineData("/web/index.html", true, true)]
    public async Task Middleware_PassesThroughWhenNotNeeded(string path, bool builtInEnabled, bool fileTransformationActive)
    {
        var middleware = new IndexHtmlInjectionMiddleware(
            ctx => WriteHtml(ctx, IndexHtml),
            () => new PluginConfiguration { EnableBuiltInInjection = builtInEnabled },
            () => fileTransformationActive);

        var (context, body) = Context(path);
        await middleware.InvokeAsync(context);

        Assert.Equal(IndexHtml, ReadBody(body));
    }

    [Fact]
    public async Task Middleware_DoesNotTouchNotModifiedOrEncodedResponses()
    {
        var notModified = new IndexHtmlInjectionMiddleware(
            ctx =>
            {
                ctx.Response.StatusCode = StatusCodes.Status304NotModified;
                return Task.CompletedTask;
            },
            () => new PluginConfiguration(),
            () => false);
        var (context, body) = Context("/web/index.html");
        await notModified.InvokeAsync(context);
        Assert.Equal(string.Empty, ReadBody(body));

        var encoded = new IndexHtmlInjectionMiddleware(
            ctx =>
            {
                ctx.Response.Headers.ContentEncoding = "br";
                return WriteHtml(ctx, "binary");
            },
            () => new PluginConfiguration(),
            () => false);
        (context, body) = Context("/web/index.html");
        await encoded.InvokeAsync(context);
        Assert.Equal("binary", ReadBody(body));
    }

    private static (DefaultHttpContext Context, MemoryStream Body) Context(string path)
    {
        var body = new MemoryStream();
        var context = new DefaultHttpContext();
        context.Request.Method = HttpMethods.Get;
        context.Request.Path = path;
        context.Response.Body = body;
        return (context, body);
    }

    private static Task WriteHtml(HttpContext context, string html)
    {
        context.Response.StatusCode = StatusCodes.Status200OK;
        context.Response.ContentType = "text/html";
        return context.Response.WriteAsync(html);
    }

    private static string ReadBody(MemoryStream body) => Encoding.UTF8.GetString(body.ToArray());
}
