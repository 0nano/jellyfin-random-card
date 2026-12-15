namespace Jellyfin.Plugin.RandomCard.Model;

/// <summary>
/// A person linked to a media.
/// </summary>
/// <param name="Name">The person name.</param>
/// <param name="Role">The person role.</param>
public sealed record MediaPerson(string Name, PersonRole Role);
