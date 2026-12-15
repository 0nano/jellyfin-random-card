namespace Jellyfin.Plugin.RandomCard.Services;

/// <summary>
/// Source of randomness (abstracted to make the engine deterministic in tests).
/// </summary>
public interface IRandomSource
{
    /// <summary>
    /// Returns a random integer in [0, maxExclusive).
    /// </summary>
    /// <param name="maxExclusive">Exclusive upper bound, must be positive.</param>
    /// <returns>A random integer.</returns>
    int NextInt(int maxExclusive);

    /// <summary>
    /// Returns a random double in [0, 1).
    /// </summary>
    /// <returns>A random double.</returns>
    double NextDouble();
}
