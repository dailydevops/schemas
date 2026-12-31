namespace NetEvolve.Schemas.XPath.Evaluation.Comparison;

using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The entries that XPath 4.0 adds to the comparison operator table. A value comparison of XPath 4.0 is defined by <c>fn:compare</c>, which
/// orders more pairs of types than XPath 3.1 does (XPath 4.0, 3.7.2); the table of XPath 4.0 holds the entries of XPath 3.1 and these, so
/// the tables of XPath 3.1 and lower stay as they are.
/// </summary>
/// <remarks>
/// <c>xs:QName</c> is ordered by namespace URI and local name; the durations and the Gregorian types are ordered by the registration of the
/// temporal folder. The comparison of a hexBinary with a base64Binary is an entry of the table of XPath 4.0 in <c>ComparisonOperators</c>.
/// Allocates nothing.
/// </remarks>
internal static class Xpath4ComparisonOperators
{
    private static readonly XdmTypeId QName = XdmTypes.Get("QName");

    /// <summary>Registers the entries of XPath 4.0 in a table that holds the entries of XPath 3.1.</summary>
    /// <param name="table">The table.</param>
    /// <exception cref="System.ArgumentNullException"><paramref name="table"/> is <see langword="null"/>.</exception>
    /// <exception cref="System.InvalidOperationException">An entry is already registered.</exception>
    public static void Register(ComparisonOperatorTable table)
    {
        ArgumentNullException.ThrowIfNull(table);

        // A QName is ordered by namespace URI and local name; the Gregorian types and the durations are ordered by the temporal folder.
        for (var relation = ComparisonRelation.LessThan; relation <= ComparisonRelation.GreaterThanOrEqual; relation++)
        {
            table.Register(relation, QName, QName, EqualityComparison.CompareQNameOrdered);
        }
    }
}
