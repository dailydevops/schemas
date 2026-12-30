namespace NetEvolve.Schemas.XPath.Functions.TypeAnnotations;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary><c>fn:node-type-annotation($node as (element() | attribute())) as fn:schema-type-record</c> (Functions and Operators 4.0).</summary>
/// <remarks>
/// Limitation: the annotation is the one the typed document supplies. It names no anonymous type, which is reported as its built-in
/// base type, and no complex type of a schema, which is reported as the built-in type the document gives for it.
/// </remarks>
internal sealed class NodeTypeAnnotationFunction : SchemaTypeAwareFunction
{
    public NodeTypeAnnotationFunction()
        : base("node-type-annotation", "(element() | attribute())", "fn:schema-type-record") { }

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        _ = invocation.Arguments[0][0].TryGetNode(out var node);
        invocation.Result = SchemaTypeRecord.Of(invocation.Context.Annotations.GetTypeAnnotation(in node), Schema);
        return XPathEvaluationStatus.Ok;
    }
}
