namespace NetEvolve.Schemas.XPath.Functions.ElementMaps;

using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Functions.Delta3;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:element-to-map($element as (document-node() | element())?, $options as map(*)? := {}) as map(xs:string, item()?)?</c>
/// (Functions and Operators 4.0).
/// </summary>
internal sealed class ElementToMapFunction : Delta4Function
{
    /// <summary>Initializes a new instance of the <see cref="ElementToMapFunction"/> class.</summary>
    public ElementToMapFunction()
        : base(
            "element-to-map",
            1,
            2,
            [
                new XPathParameterType(XPathItemType.Item, Occurrence.ZeroOrOne),
                new XPathParameterType(XPathItemType.Item, Occurrence.ZeroOrOne),
            ]
        ) { }

    /// <inheritdoc />
    /// <exception cref="XPathException">An argument or option is invalid (XPTY0004), an element does not fit its layout (FOJS0008), or a value cannot be cast (FOJS0010).</exception>
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var options = ElementMapOptions.Read(invocation.Arguments.Length > 1 ? invocation.Arguments[1] : default);
        var argument = invocation.Arguments[0];
        if (argument.IsEmpty)
        {
            return XPathEvaluationStatus.Ok;
        }

        var element = Element(argument[0]);
        var converter = new ElementMapConverter(
            options,
            invocation.Context.Limits,
            invocation.Context.Annotations,
            invocation.Context.Annotations as IXdmNodeContentSource
        );
        if (converter.TryConvert(in element, null, out var key, out var value))
        {
            invocation.Result = XdmMap.Empty.Put(XdmItem.FromString(key), value).ToSequence();
        }

        return XPathEvaluationStatus.Ok;
    }

    // An element, or the only child of a well-formed document node.
    private static XPathNode Element(in XdmItem item)
    {
        if (item.TryGetNode(out var node))
        {
            if (node.Kind == XdmNodeKind.Element)
            {
                return node;
            }

            if (node.Kind == XdmNodeKind.Document)
            {
                XPathNode element = default;
                var wellFormed = true;
                for (var child = node.FirstChild(); !child.IsEmpty(); child = child.NextSibling())
                {
                    wellFormed &=
                        child.Kind != XdmNodeKind.Text && (child.Kind != XdmNodeKind.Element || element.IsEmpty());
                    if (child.Kind == XdmNodeKind.Element)
                    {
                        element = child;
                    }
                }

                if (wellFormed && !element.IsEmpty())
                {
                    return element;
                }
            }
        }

        throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
    }
}
