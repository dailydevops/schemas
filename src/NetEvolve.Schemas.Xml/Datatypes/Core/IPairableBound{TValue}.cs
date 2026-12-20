namespace NetEvolve.Schemas.Xml.Datatypes.Core;

using NetEvolve.Schemas.Xml.Datatypes.Contracts;

/// <summary>A bound that can be checked together with the opposite bound in one call.</summary>
/// <typeparam name="TValue">The value type the facet checks.</typeparam>
internal interface IPairableBound<TValue> : IValueFacet<TValue>
{
    /// <summary>Combines this bound with <paramref name="other"/> when they are a minimum and a maximum.</summary>
    /// <param name="other">The next facet.</param>
    /// <returns>The combined facet, or <see langword="null"/> when the two cannot be combined.</returns>
    IFusedFacet<TValue>? TryPair(IValueFacet<TValue> other);
}
