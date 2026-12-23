namespace NetEvolve.Schemas.XPath.Functions.Maps;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>The base of the functions of the <c>map</c> namespace that Functions and Operators 4.0 adds: each one is visible in XPath 4.0 only (#50, #2775).</summary>
internal abstract class Xpath4MapFunction : MapFunction
{
    /// <summary>Initializes a new instance of the <see cref="Xpath4MapFunction"/> class.</summary>
    /// <param name="localName">The local name.</param>
    /// <param name="minArity">The minimum number of arguments.</param>
    /// <param name="parameters">The declared parameter types; their number is the maximum number of arguments.</param>
    protected Xpath4MapFunction(string localName, int minArity, params XPathParameterType[] parameters)
        : base(localName, minArity, parameters) { }

    /// <inheritdoc />
    public override XPathVersionMask Versions => XPathVersionMask.V40;

    /// <summary>Gets <c>item()?</c>: an optional function item or option map.</summary>
    protected static XPathParameterType OptionalItem => new(XPathItemType.Item, Occurrence.ZeroOrOne);
}
