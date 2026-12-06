namespace NetEvolve.Schemas.XPath.Casting.Core;

using NetEvolve.Schemas.XPath.Compatibility;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>The cast to the union type <c>xs:numeric</c> (XPath 3.1, 3.18.3; Functions and Operators 3.1, 19.1.1).</summary>
/// <remarks>
/// A numeric value is an instance of a member type and keeps its type. Any other value is cast to the first member type, in the order <c>xs:double</c>,
/// <c>xs:float</c>, <c>xs:decimal</c>, that accepts it; a lexical form valid for the others is valid for <c>xs:double</c>, so that member is the only one tried.
/// </remarks>
internal static class NumericCast
{
    /// <summary>Casts an atomic value to <c>xs:numeric</c>.</summary>
    /// <param name="table">The casting table.</param>
    /// <param name="source">The atomic value.</param>
    /// <param name="result">The converted value, <see langword="default"/> unless the status is <see cref="CastStatus.Ok"/>.</param>
    /// <returns>The status.</returns>
    public static CastStatus TryCast(CastingTable table, in XdmItem source, out XdmItem result)
    {
        if (CompatibilityOperands.IsNumeric(in source))
        {
            result = source;
            return CastStatus.Ok;
        }

        return table.TryCast(in source, XdmTypeId.XsDouble, out result);
    }
}
