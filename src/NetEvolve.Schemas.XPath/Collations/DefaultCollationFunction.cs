namespace NetEvolve.Schemas.XPath.Collations;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Functions.Strings;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:default-collation() as xs:string</c> (Functions and Operators 1.0, 7.3.2): the default collation of the static context, which is
/// the codepoint collation URI unless the host set another one with <c>XPathStaticContext.Builder.WithDefaultCollation</c>.
/// </summary>
/// <remarks>The function registry binds it to the collations of the static context, as it does for a function with a collation argument (#1576).</remarks>
internal sealed class DefaultCollationFunction : TextFunction, ICollationAware
{
    /// <summary>Initializes a new instance of the <see cref="DefaultCollationFunction"/> class.</summary>
    public DefaultCollationFunction()
        : base("default-collation", 0, 0, []) { }

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        invocation.Result = XdmSequence.Create(XdmItem.FromString(invocation.Collations.DefaultCollation.Uri));
        return XPathEvaluationStatus.Ok;
    }
}
