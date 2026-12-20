namespace NetEvolve.Schemas.XPath.Functions.Documents;

using System.Collections.Generic;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Text.CharClasses;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:idref($arg as xs:string*[, $node as node()]) as node()*</c> (Functions and Operators 1.0, 15.5.3): the attributes and elements, of the
/// tree of the node, of type IDREF or IDREFS whose value has one of the string of the argument, each string being one candidate (it is trimmed and ignored unless it is an NCName), in
/// document order and without duplicates. The values are compared as written, with case. Without a second argument the context item is the
/// node.
/// </summary>
/// <remarks>
/// Errors: XPDY0002 when there is no context item and XPTY0004 when it is no node. Without annotations in the evaluation context only the
/// attributes of DTD type IDREF or IDREFS are returned (<see cref="IdIndex"/>); with them a node is an IDREF by the <c>is-idrefs</c> accessor
/// (<see cref="ElementIdIndex"/>), so elements of type <c>xs:IDREF</c> are returned too. FODC0001 is never raised because every tree is
/// rooted in a document node.
/// </remarks>
internal sealed class IdRefFunction : IdentifierFunction
{
    /// <summary>Initializes a new instance of the <see cref="IdRefFunction"/> class.</summary>
    public IdRefFunction()
        : base("idref") { }

    private static bool TryGetReferences(
        ElementIdIndex? typed,
        IdIndex? untyped,
        string id,
        out List<XmlNode>? references
    ) => typed is not null ? typed.TryGetReferences(id, out references) : untyped!.TryGetReferences(id, out references);

    /// <inheritdoc />
    /// <exception cref="XPathException">The call has no second argument and the context item is absent (XPDY0002) or not a node (XPTY0004).</exception>
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        _ = TryGetNode(ref invocation, 1, out var node);
        var annotations = invocation.Context.Annotations;
        var index = annotations is UntypedAnnotationSource ? null : ElementIdIndex.For(node.Tree!, annotations);
        var untyped = index is null ? IdIndex.For(node.Tree!) : null;
        var found = NewList(invocation.Context);
        try
        {
            var values = invocation.Arguments[0];
            for (var i = 0; i < values.Count; i++)
            {
                _ = values[i].TryGetString(out var text);
                var candidate = text!.Trim(' ', '\t', '\r', '\n');
                if (
                    candidate.Length > 0
                    && candidate.AsSpan().IndexOf(':') < 0
                    && XmlCharClass.NameLength(candidate.AsSpan()) == candidate.Length
                )
                {
                    if (TryGetReferences(index, untyped, candidate, out var references))
                    {
                        foreach (var reference in references!)
                        {
                            found.Add(XdmItem.FromNode(new XPathNode(reference)));
                        }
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
