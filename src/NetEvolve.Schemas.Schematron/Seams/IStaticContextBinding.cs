namespace NetEvolve.Schemas.Schematron.Seams;

using NetEvolve.Schemas.XPath.Context;

/// <summary>A binding that can hand out the XPath static context of a scope, so a pattern can resolve the types that the host declares.</summary>
internal interface IStaticContextBinding
{
    /// <summary>Gets the static context of the expressions in a scope.</summary>
    /// <param name="scope">The compile-time scope.</param>
    /// <param name="context">The static context when the result is <see langword="true"/>.</param>
    /// <returns><see langword="true"/> when the binding has an XPath static context.</returns>
    bool TryGetStaticContext(QueryStaticScope scope, out XPathStaticContext context);
}
