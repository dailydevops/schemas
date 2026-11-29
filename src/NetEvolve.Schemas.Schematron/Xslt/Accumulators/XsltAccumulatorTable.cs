namespace NetEvolve.Schemas.Schematron.Xslt.Accumulators;

using System.Collections.Generic;
using NetEvolve.Arguments;
using NetEvolve.Schemas.XPath.Api;

/// <summary>The accumulators of a compiled schema by expanded name, after the import precedence was applied. Immutable and thread-safe.</summary>
internal sealed class XsltAccumulatorTable
{
    /// <summary>Gets the table without an accumulator.</summary>
    internal static XsltAccumulatorTable Empty { get; } = new([]);

    private readonly Dictionary<XPathQName, XsltAccumulatorComponent> _byName;

    internal XsltAccumulatorTable(Dictionary<XPathQName, XsltAccumulatorComponent> byName)
    {
        ArgumentNullException.ThrowIfNull(byName);

        _byName = byName;
    }

    /// <summary>Gets the number of accumulators.</summary>
    internal int Count => _byName.Count;

    /// <summary>Finds an accumulator.</summary>
    /// <param name="name">The expanded name.</param>
    /// <param name="accumulator">The accumulator when the result is <see langword="true"/>.</param>
    /// <returns><see langword="true"/> when an accumulator has the name.</returns>
    internal bool TryGet(in XPathQName name, out XsltAccumulatorComponent accumulator)
    {
        if (_byName.TryGetValue(name, out var found))
        {
            accumulator = found;
            return true;
        }

        accumulator = null!;
        return false;
    }
}
