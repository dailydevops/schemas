namespace NetEvolve.Schemas.XPath.Functions.Documents;

using System;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Functions.Nodes;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>unparsed-entity-uri($entity-name as xs:string[, $doc as node()]) as xs:anyURI</c> and <c>unparsed-entity-public-id</c> (XSLT 2.0,
/// 16.6.3 and 16.6.4; XSLT 3.0, 20.4): the system identifier, or the public identifier, of the unparsed entity of that name that the
/// document type of the document of the node declares, and the zero-length string when there is none. Without a second argument the
/// context item is the node. The functions are XSLT functions, so they are visible only under <see cref="XPathHostRequirements.Xslt20Host"/>.
/// </summary>
/// <remarks>
/// Errors: XPDY0002 when there is no context item and XPTY0004 when it is no node. Limitations: the result is a string, not
/// <c>xs:anyURI</c>; the system identifier is returned as the declaration holds it, without a resolution against the base URI of the
/// declaration, which XSLT 2.0 asks for; a document loaded without document type processing has no declarations, so every name is unknown.
/// </remarks>
internal sealed class UnparsedEntityFunction : NodeFunction
{
    private readonly bool _publicId;

    /// <summary>Initializes a new instance of the <see cref="UnparsedEntityFunction"/> class.</summary>
    /// <param name="publicId"><see langword="true"/> for <c>unparsed-entity-public-id</c>, <see langword="false"/> for <c>unparsed-entity-uri</c>.</param>
    public UnparsedEntityFunction(bool publicId)
        : base(
            publicId ? "unparsed-entity-public-id" : "unparsed-entity-uri",
            1,
            2,
            [
                new XPathParameterType(XPathItemType.String, Occurrence.ExactlyOne),
                new XPathParameterType(XPathItemType.Node, Occurrence.ExactlyOne),
            ]
        ) => _publicId = publicId;

    /// <inheritdoc />
    public override XPathHostRequirements HostRequirements => XPathHostRequirements.Xslt20Host;

    /// <inheritdoc />
    /// <exception cref="XPathException">The call has no second argument and the context item is absent (XPDY0002) or not a node (XPTY0004).</exception>
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        _ = invocation.Arguments[0][0].TryGetString(out var name);
        _ = TryGetNode(ref invocation, 1, out var node, generalized: true);
        var result = string.Empty;
        foreach (var entity in node.Tree!.UnparsedEntities)
        {
            if (string.Equals(entity.Name, name, StringComparison.Ordinal))
            {
                result = (_publicId ? entity.PublicId : entity.SystemId) ?? string.Empty;
                break;
            }
        }

        invocation.Result = XdmSequence.Create(XdmItem.FromString(result));
        return XPathEvaluationStatus.Ok;
    }
}
