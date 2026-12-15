using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MediaBrowser.Model.Tasks;

namespace Jellyfin.Plugin.RandomCard.Services;

/// <summary>
/// Scheduled task analysing the libraries (movies, series and genres).
/// </summary>
public sealed class LibraryAnalysisTask : IScheduledTask
{
    private readonly LibraryAnalyzer _analyzer;

    /// <summary>
    /// Initializes a new instance of the <see cref="LibraryAnalysisTask"/> class.
    /// </summary>
    /// <param name="analyzer">The analyzer.</param>
    public LibraryAnalysisTask(LibraryAnalyzer analyzer)
    {
        _analyzer = analyzer;
    }

    /// <inheritdoc />
    public string Name => "Random Card : analyse des médiathèques";

    /// <inheritdoc />
    public string Key => "RandomCardLibraryAnalysis";

    /// <inheritdoc />
    public string Description => "Recense les films, séries et genres disponibles pour la card Aléatoire.";

    /// <inheritdoc />
    public string Category => "Random Card";

    /// <inheritdoc />
    public Task ExecuteAsync(IProgress<double> progress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(progress);
        progress.Report(0);
        _analyzer.Analyze();
        progress.Report(100);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public IEnumerable<TaskTriggerInfo> GetDefaultTriggers()
    {
        yield return new TaskTriggerInfo { Type = TaskTriggerInfoType.StartupTrigger };
        yield return new TaskTriggerInfo { Type = TaskTriggerInfoType.IntervalTrigger, IntervalTicks = TimeSpan.FromHours(12).Ticks };
    }
}
