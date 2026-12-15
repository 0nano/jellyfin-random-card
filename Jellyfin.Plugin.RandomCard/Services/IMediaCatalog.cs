using System;
using System.Collections.Generic;
using Jellyfin.Plugin.RandomCard.Model;

namespace Jellyfin.Plugin.RandomCard.Services;

/// <summary>
/// Access to the movies and series of the server, as seen by a user.
/// </summary>
public interface IMediaCatalog
{
    /// <summary>
    /// Gets every movie / series the user can access in the analysed libraries.
    /// </summary>
    /// <param name="userId">The user id.</param>
    /// <param name="kind">The kind of media.</param>
    /// <param name="includePeople">Whether actors and directors must be loaded.</param>
    /// <returns>The candidates.</returns>
    IReadOnlyList<MediaCandidate> GetCandidates(Guid userId, MediaKind kind, bool includePeople);

    /// <summary>
    /// Gets the medias watched by the user, most recent first.
    /// For series, a series is in the history as soon as one of its episodes was watched.
    /// </summary>
    /// <param name="userId">The user id.</param>
    /// <param name="kind">The kind of media.</param>
    /// <param name="limit">Maximum number of items.</param>
    /// <returns>The history.</returns>
    IReadOnlyList<MediaCandidate> GetHistory(Guid userId, MediaKind kind, int limit);

    /// <summary>
    /// Searches movies / series by name.
    /// </summary>
    /// <param name="userId">The user id.</param>
    /// <param name="term">The search term.</param>
    /// <param name="kind">The kind of media.</param>
    /// <param name="limit">Maximum number of items.</param>
    /// <returns>The matching items.</returns>
    IReadOnlyList<MediaCandidate> Search(Guid userId, string term, MediaKind kind, int limit);
}
