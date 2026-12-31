namespace NetEvolve.Schemas.XPath.Functions.TypeAnnotations;

using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary><c>fn:node-type-annotation($node as (element() | attribute())) as fn:schema-type-record</c> (Functions and Operators 4.0).</summary>
/// <remarks>
/// The annotation is the one the typed document supplies. An anonymous atomic type is reported by its handle, and a complex type by the view
/// of a typed document that implements <see cref="IXdmNodeTypeSource"/>. Limitation: a typed document of another host, and a node of an
/// anonymous list or union type, report the built-in type the document gives for the node.
/// </remarks>
internal sealed class NodeTypeAnnotationFunction : SchemaTypeAwareFunction
{
    public NodeTypeAnnotationFunction()
        : base("node-type-annotation", "(element() | attribute())", "fn:schema-type-record") { }

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        _ = invocation.Arguments[0][0].TryGetNode(out var node);
        if (
            invocation.Context.TypedDocument is IXdmNodeTypeSource source
            && source.TryGetComplexType(in node, out var complex)
            && complex is not null
        )
        {
            invocation.Result = SchemaTypeRecord.Of(complex, Schema);
            return XPathEvaluationStatus.Ok;
        }

        invocation.Result = SchemaTypeRecord.Of(invocation.Context.Annotations.GetTypeAnnotation(in node), Schema);
        return XPathEvaluationStatus.Ok;
    }
}
