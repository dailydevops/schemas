namespace NetEvolve.Schemas.XPath.Functions.Json;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Functions.Nodes;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:xml-to-json($input as node()?[, $options as map(*)]) as xs:string?</c> (Functions and Operators 3.1, 17.2): the XML
/// representation of JSON as JSON text. The empty sequence gives the empty sequence. It exists from XPath 3.1 on.
/// </summary>
/// <remarks>
/// Errors: FOJS0006 when the input is not a valid XML representation of JSON, FOJS0007 for a string marked as escaped that has a bad
/// escape sequence, XPTY0004 for an option of the wrong type. Limitations: the input is checked structurally, without schema-aware
/// processing; a <c>key</c> or <c>escaped-key</c> attribute outside a map is ignored; duplicate keys are found by their written form;
/// the indented form uses two spaces per level; options other than <c>indent</c> are ignored.
/// </remarks>
internal sealed class XmlToJsonFunction : NodeFunction
{
    /// <summary>Initializes a new instance of the <see cref="XmlToJsonFunction"/> class.</summary>
    /// <param name="withOptions"><see langword="true"/> for the two-argument form.</param>
    public XmlToJsonFunction(bool withOptions)
        : base(
            "xml-to-json",
            withOptions ? 2 : 1,
            withOptions ? 2 : 1,
            withOptions
                ? [new(XPathItemType.Node, Occurrence.ZeroOrOne), new(XPathItemType.Item, Occurrence.ExactlyOne)]
                : [new(XPathItemType.Node, Occurrence.ZeroOrOne)]
        ) { }

    /// <inheritdoc />
    public override XPathVersionMask Versions => XPathVersionMask.V31;

    /// <inheritdoc />
    /// <exception cref="XPathException">The input or an option is invalid.</exception>
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var indent = ReadIndent(invocation.Arguments);
        if (TryGetNode(ref invocation, 0, out var node))
        {
            invocation.Result = XdmSequence.Create(
                XdmItem.FromString(XmlToJsonWriter.Write(node, indent, invocation.Context))
            );
        }

        return XPathEvaluationStatus.Ok;
    }

    private static bool ReadIndent(System.ReadOnlySpan<XdmSequence> arguments)
    {
        if (arguments.Length < 2)
        {
            return false;
        }

        if (!XdmMap.TryRead(arguments[1], out var map))
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        if (!map!.TryGet(XdmItem.FromString("indent"), out var value))
        {
            return false;
        }

        return value.Count == 1 && value[0].TryGetBoolean(out var flag)
            ? flag
            : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
    }
}
