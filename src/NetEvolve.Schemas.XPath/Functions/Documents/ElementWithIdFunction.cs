namespace NetEvolve.Schemas.XPath.Functions.Documents;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:element-with-id($arg as xs:string*[, $node as node()]) as element()*</c> (Functions and Operators 3.1, 14.1.7): the elements, of
/// the tree of the node, that have an attribute of type ID or a child element of type ID whose value is one of the whitespace separated
/// tokens of the strings of the argument, in document order and without duplicates. The values are compared as written, with case. Of several
/// elements with the same ID the first in document order is returned. Without a second argument the context item is the node.
/// </summary>
/// <remarks>
/// Errors: XPDY0002 when there is no context item and XPTY0004 when it is no node. The ID typing of element content comes from the annotation
/// source of the evaluation context; without one only the ID attributes of the document type declaration are known. Limitations: see
/// <see cref="ElementIdIndex"/>; FODC0001 is never raised because every tree is rooted in a document node.
/// </remarks>
internal sealed class ElementWithIdFunction : IdentifierFunction
{
    /// <summary>Initializes a new instance of the <see cref="ElementWithIdFunction"/> class.</summary>
    public ElementWithIdFunction()
        : base("element-with-id") { }

    /// <inheritdoc />
    public override XPathVersionMask Versions => XPathVersionMask.V30 | XPathVersionMask.V31;

    /// <inheritdoc />
    /// <exception cref="XPathException">The call has no second argument and the context item is absent (XPDY0002) or not a node (XPTY0004).</exception>
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        _ = TryGetNode(ref invocation, 1, out var node);
        var index = ElementIdIndex.For(node.Tree!, invocation.Context.Annotations);
        var found = NewList(invocation.Context);
        try
        {
            var values = invocation.Arguments[0];
            for (var i = 0; i < values.Count; i++)
            {
                _ = values[i].TryGetString(out var text);
                var position = 0;
                while (IdIndex.TryReadToken(text!, ref position, out var token))
                {
                    if (index.TryGetElement(token, out var element))
                    {
                        found.Add(XdmItem.FromNode(new XPathNode(element)));
                    }
                }
            }

            invocation.Result = Ordered(ref found);
        }
        finally
        {
            found.Dispose();
        }

        return XPathEvaluationStatus.Ok;
    }
}
