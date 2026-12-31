namespace NetEvolve.Schemas.XPath.Functions.TypeAnnotations;

using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary><c>fn:node-type-annotation($node as (element() | attribute())) as fn:schema-type-record</c> (Functions and Operators 4.0).</summary>
/// <remarks>
/// The annotation is the one the typed document supplies. An anonymous atomic type is reported by its handle, and a complex type by the view
/// of a typed document that implements <see cref="IXdmNodeTypeSource"/>, the one of the context or the one that the validation of the tree registered. Limitation: a typed document of another host, and a node of an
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
        // The typed document of the context first; then the one that a validation of the tree of the node registered (fn:doc, fn:parse-xml,
        // fn:json-to-xml, and fn:xsd-validator all do).
        if (
            SourceOf(invocation.Context.TypedDocument, in node) is { } source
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

    private static IXdmNodeTypeSource? SourceOf(IXPathTypedDocument? contextDocument, in XPathNode node)
    {
        if (contextDocument is IXdmNodeTypeSource fromContext)
        {
            return fromContext;
        }

        return ValidatedTreeAnnotationSource.TryGetTypedDocument(in node, out var registered)
            ? registered as IXdmNodeTypeSource
            : null;
    }
}
