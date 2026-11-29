namespace NetEvolve.Schemas.XPath.Context;

using System;

/// <summary>The size of a focus that the host supplies on demand; asked once, then kept.</summary>
internal sealed class LazyFocusSize
{
    private Func<int>? _provider;
    private int _size;

    internal LazyFocusSize(Func<int> provider) => _provider = provider;

    /// <summary>Gets the size, at least <paramref name="position"/>.</summary>
    /// <param name="position">The position of the focus.</param>
    /// <returns>The size.</returns>
    internal int Get(int position)
    {
        if (_provider is { } provider)
        {
            _size = Math.Max(provider(), position);
            _provider = null;
        }

        return _size;
    }
}
