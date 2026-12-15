using System.Security.Cryptography;

namespace Jellyfin.Plugin.RandomCard.Services;

/// <summary>
/// Default random source, backed by <see cref="RandomNumberGenerator"/>.
/// </summary>
public sealed class CryptoRandomSource : IRandomSource
{
    /// <inheritdoc />
    public int NextInt(int maxExclusive) => maxExclusive <= 1 ? 0 : RandomNumberGenerator.GetInt32(maxExclusive);

    /// <inheritdoc />
    public double NextDouble() => RandomNumberGenerator.GetInt32(int.MaxValue) / (double)int.MaxValue;
}
