namespace Jellyfin.Plugin.RandomCard.Model;

/// <summary>
/// Weights used to compute how close two medias are.
/// </summary>
/// <param name="Genre">Weight of a shared genre.</param>
/// <param name="Actor">Weight of a shared actor.</param>
/// <param name="Director">Weight of a shared director.</param>
/// <param name="Studio">Weight of a shared production company.</param>
/// <param name="Tag">Weight of a shared theme / tag.</param>
public sealed record SimilarityWeights(double Genre, double Actor, double Director, double Studio, double Tag)
{
    /// <summary>
    /// Gets the default weights.
    /// </summary>
    public static SimilarityWeights Default { get; } = new(3, 2, 2, 1.5, 1.5);

    /// <summary>
    /// Gets a value indicating whether at least one weight is positive.
    /// </summary>
    public bool AnyPositive => Genre > 0 || Actor > 0 || Director > 0 || Studio > 0 || Tag > 0;
}
