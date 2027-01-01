namespace NetEvolve.Schemas.XPath.Functions.Json;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Functions.Nodes;
using NetEvolve.Schemas.XPath.Functions.Uris;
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
/// the indented form uses two spaces per level; options other than <c>indent</c> are ignored under XPath 3.1, and under XPath 4.0 an option other than <c>indent</c> and <c>escape-solidus</c> is XPTY0004 unless its name is a QName in a namespace.
/// </remarks>
internal sealed class XmlToJsonFunction : NodeFunction
{
    /// <summary>Initializes a new instance of the <see cref="XmlToJsonFunction"/> class.</summary>
    /// <param name="withOptions"><see langword="true"/> for the two-argument form.</param>
    /// <param name="v40"><see langword="true"/> for the XPath 4.0 form: the option <c>escape-solidus</c>, numbers in their lexical form, normalized keys, and an empty option argument.</param>
    public XmlToJsonFunction(bool withOptions, bool v40 = false)
        : base(
            "xml-to-json",
            withOptions ? 2 : 1,
            withOptions ? 2 : 1,
            withOptions
                ?
                [
                    XPathParameterType.XNode(Occurrence.ZeroOrOne),
                    new(XPathItemType.Item, v40 ? Occurrence.ZeroOrOne : Occurrence.ExactlyOne),
                ]
                : [XPathParameterType.XNode(Occurrence.ZeroOrOne)]
        ) => _v40 = v40;

    private readonly bool _v40;

    /// <inheritdoc />
    public override XPathVersionMask Versions => _v40 ? XPathVersionMask.V40 : XPathVersionMask.V31;

    /// <inheritdoc />
    /// <exception cref="XPathException">The input or an option is invalid.</exception>
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var (indent, escapeSolidus) = ReadOptions(invocation.Arguments, _v40);
        if (TryGetNode(ref invocation, 0, out var node))
        {
            invocation.Result = XdmSequence.Create(
                XdmItem.FromString(XmlToJsonWriter.Write(node, indent, invocation.Context, _v40, escapeSolidus))
            );
        }

        return XPathEvaluationStatus.Ok;
    }

    private static (bool Indent, bool EscapeSolidus) ReadOptions(System.ReadOnlySpan<XdmSequence> arguments, bool v40)
    {
        if (arguments.Length < 2 || (v40 && arguments[1].IsEmpty))
        {
            return (false, true);
        }

        if (!XdmMap.TryRead(arguments[1], out var map))
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        if (v40)
        {
            RejectUnknown(map!);
        }

        var indent = map!.TryGet(XdmItem.FromString("indent"), out var value) && Flag(value);
        var escapeSolidus = !(v40 && map.TryGet(XdmItem.FromString("escape-solidus"), out value) && !Flag(value));
        return (indent, escapeSolidus);
    }

    // The option parameter conventions of XPath 4.0: an option name that the function does not define is a type error, unless it is an
    // xs:QName in a namespace (an option of an implementation). The name is a string, or an xs:untypedAtomic or xs:anyURI that compares equal to one.
    private static void RejectUnknown(XdmMap map)
    {
        var entries = map.Entries();
        for (var i = 0; i < entries.Length; i++)
        {
            var key = entries[i].Key;
            if (key.TryGetQName(out var qname) && !string.IsNullOrEmpty(qname!.Name.NamespaceName))
            {
                continue;
            }

            if (!UriValues.TryGetText(key, out var name) || name is not ("indent" or "escape-solidus"))
            {
                throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
            }
        }
    }

    private static bool Flag(in XdmSequence value) =>
        value.Count == 1 && value[0].TryGetBoolean(out var flag)
            ? flag
            : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
}
