namespace NetEvolve.Schemas.XPath.Functions.TypeAnnotations;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary><c>fn:schema-type($name as xs:QName) as fn:schema-type-record?</c> (Functions and Operators 4.0).</summary>
/// <remarks>Limitation: <see cref="Abstractions.IXPathSchemaProvider"/> supplies simple types only, so a complex type of a schema gives the empty sequence.</remarks>
internal sealed class SchemaTypeFunction : SchemaTypeAwareFunction
{
    public SchemaTypeFunction()
        : base("schema-type", "xs:QName", "fn:schema-type-record?") { }

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        _ = invocation.Arguments[0][0].TryGetQName(out var name);
        invocation.Result = SchemaTypeRecord.Of(
            new XPathQName(name!.Name.NamespaceName ?? string.Empty, name.Name.LocalName),
            Schema
        );
        return XPathEvaluationStatus.Ok;
    }
}
