using System;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.RandomCard.Injection;

/// <summary>
/// Registers the index.html transformation with the File Transformation plugin when it is installed.
/// When it is not, the built-in <see cref="IndexHtmlInjectionMiddleware"/> does the job.
/// </summary>
public sealed class FileTransformationRegistrar : IHostedService, IDisposable
{
    /// <summary>
    /// Pattern of the file transformed by File Transformation.
    /// File Transformation groups the transformations by pattern and runs only one group per file
    /// (exact match first): the key must be exactly "index.html", like the other plugins (Home Screen
    /// Sections...), to be part of the index.html pipeline. As it is also used as a non anchored regular
    /// expression it matches some chunks (e.g. "session-login-index-html.*.js"): <see cref="ScriptInjector"/>
    /// leaves anything that is not an html document untouched.
    /// </summary>
    public const string FileNamePattern = "index.html";

    /// <summary>
    /// Id of our transformation in File Transformation.
    /// </summary>
    public static readonly Guid TransformationId = Guid.Parse("8f0b8d77-5b0f-4a37-9d64-2a1f7c0c4b1e");

    private readonly ILogger<FileTransformationRegistrar> _logger;
    private readonly CancellationTokenSource _stopping = new();

    /// <summary>
    /// Initializes a new instance of the <see cref="FileTransformationRegistrar"/> class.
    /// </summary>
    /// <param name="logger">The logger.</param>
    public FileTransformationRegistrar(ILogger<FileTransformationRegistrar> logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// Finds the File Transformation assembly if the plugin is loaded.
    /// </summary>
    /// <returns>The assembly or null.</returns>
    public static Assembly? FindFileTransformationAssembly()
        => AssemblyLoadContext.All
            .SelectMany(context => context.Assemblies)
            .FirstOrDefault(assembly => assembly.FullName?.Contains(".FileTransformation", StringComparison.Ordinal) ?? false);

    /// <inheritdoc />
    public Task StartAsync(CancellationToken cancellationToken)
    {
        // File Transformation may not be fully initialized yet: retry in background.
        _ = Task.Run(() => RegisterWithRetriesAsync(_stopping.Token), CancellationToken.None);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task StopAsync(CancellationToken cancellationToken) => _stopping.CancelAsync();

    /// <inheritdoc />
    public void Dispose() => _stopping.Dispose();

    /// <summary>
    /// Tries to register the transformation once.
    /// </summary>
    /// <returns>True when registered.</returns>
    internal bool TryRegister()
    {
        var assembly = FindFileTransformationAssembly();
        if (assembly is null)
        {
            return false;
        }

        var pluginInterface = assembly.GetType("Jellyfin.Plugin.FileTransformation.PluginInterface");
        var register = pluginInterface?.GetMethod("RegisterTransformation");
        if (register is null)
        {
            _logger.LogWarning("Random Card: File Transformation found but its RegisterTransformation method is missing");
            return false;
        }

        // File Transformation expects a Newtonsoft JObject, loaded in its own context: build it by reflection.
        var parameterType = register.GetParameters().FirstOrDefault()?.ParameterType;
        var parse = parameterType?.GetMethod("Parse", new[] { typeof(string) });
        if (parse is null)
        {
            return false;
        }

        var json = System.Text.Json.JsonSerializer.Serialize(new
        {
            id = TransformationId.ToString(),
            fileNamePattern = FileNamePattern,
            callbackAssembly = typeof(FileTransformationCallbacks).Assembly.FullName,
            callbackClass = typeof(FileTransformationCallbacks).FullName,
            callbackMethod = nameof(FileTransformationCallbacks.IndexHtml)
        });

        register.Invoke(null, new[] { parse.Invoke(null, new object[] { json }) });
        InjectionState.FileTransformationRegistered = true;
        _logger.LogInformation("Random Card: client script injection registered with File Transformation");
        return true;
    }

    private async Task RegisterWithRetriesAsync(CancellationToken token)
    {
        for (var attempt = 0; attempt < 20 && !token.IsCancellationRequested; attempt++)
        {
            try
            {
                if (TryRegister())
                {
                    return;
                }

                if (FindFileTransformationAssembly() is null)
                {
                    _logger.LogInformation("Random Card: File Transformation not installed, using the built-in injection");
                    return;
                }
            }
#pragma warning disable CA1031 // Any failure must only trigger a retry.
            catch (Exception ex)
#pragma warning restore CA1031
            {
                _logger.LogDebug(ex, "Random Card: File Transformation registration attempt {Attempt} failed", attempt + 1);
            }

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(3), token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }

        _logger.LogWarning("Random Card: could not register with File Transformation, using the built-in injection");
    }
}
