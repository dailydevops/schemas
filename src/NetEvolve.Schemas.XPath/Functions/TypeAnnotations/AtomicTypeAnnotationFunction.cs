namespace NetEvolve.Schemas.XPath.Functions.TypeAnnotations;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary><c>fn:atomic-type-annotation($value as xs:anyAtomicType) as fn:schema-type-record</c> (Functions and Operators 4.0).</summary>
internal sealed class AtomicTypeAnnotationFunction : SchemaTypeAwareFunction
{
    public AtomicTypeAnnotationFunction()
        : base("atomic-type-annotation", "xs:anyAtomicType", "fn:schema-type-record") { }

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        invocation.Result = SchemaTypeRecord.Of(invocation.Arguments[0][0].TypeId, Schema);
        return XPathEvaluationStatus.Ok;
    }
}
