namespace NetEvolve.Schemas.XPath.Functions.Html;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Functions.Delta3;
using NetEvolve.Schemas.XPath.Functions.Nodes;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:parse-html($value as (xs:string | xs:hexBinary | xs:base64Binary)?, $options as map(*)? := {}) as document-node(*:html)?</c>
/// (Functions and Operators 4.0): the HTML parsing algorithm over a string or octets, mapped to an XDM tree whose elements are in the XHTML
/// namespace (SVG and MathML elements in their own).
/// </summary>
/// <remarks>
/// <para>
/// Errors: FODC0011 for a parse error under <c>fail-on-error</c>, for an encoding that is not supported, and for input that nests deeper than the
/// parser allows; XPTY0004 for an unknown option, one of the wrong type, or a value that is no string and no binary.
/// </para>
/// <para>
/// Secure by default: the input is only parsed. No resource is read or written, no script runs, and no base URI is taken from the content.
/// </para>
/// <para>
/// The limits of the XML tree apply (the secure defaults of the XML package: 256 levels of nesting, 256 attributes on an element, names of 1024 characters at most);
/// a document that breaks one is FODC0011, where a browser accepts it.
/// Limitations of this first slice: <c>frameset</c> documents are not modeled; the <c>id</c>
/// attributes are not typed as IDs; the document has no base URI and no document URI; XHTML (the XML serialization) is not detected, so
/// an XHTML document is parsed with the rules for HTML; the encodings are UTF-8, UTF-16, windows-1252 (with its aliases), and windows-1251.
/// </para>
/// </remarks>
internal sealed class ParseHtmlFunction : Delta4Function
{
    public ParseHtmlFunction()
        : base(
            "parse-html",
            1,
            2,
            [
                new XPathParameterType(XPathItemType.AnyAtomic, Occurrence.ZeroOrOne),
                new XPathParameterType(XPathItemType.Item, Occurrence.ZeroOrOne),
            ]
        ) { }

    /// <inheritdoc />
    /// <exception cref="XPathException">An option or the value is invalid, or the content cannot be parsed.</exception>
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var options = HtmlOptions.Read(ref invocation);
        var argument = invocation.Arguments[0];
        if (argument.IsEmpty)
        {
            return XPathEvaluationStatus.Ok;
        }

        var item = argument[0];
        var cancellation = invocation.Context.CancellationToken;
        Xml.Model.XmlDocumentTree tree;
        if (item.TryGetBinary(out var binary))
        {
            tree = HtmlParser.Parse(
                binary.ToArray(),
                options.Encoding,
                options.FailOnError,
                invocation.Context.Limits,
                cancellation
            );
        }
        else if (
            item.TryGetString(out var text)
            || item.TypeId == XdmTypeId.UntypedAtomic
            || item.TypeId == XdmTypeId.AnyUri
        )
        {
            text ??= StringFunction.OfAtomic(in item);

            // A string is decoded already: a byte order mark at its start has no meaning and is dropped (14.9 and the draft of parse-html).
            if (text.Length > 0 && text[0] == '\uFEFF')
            {
                text = text.Substring(1);
            }

            tree = HtmlParser.Parse(text, options.FailOnError, invocation.Context.Limits, cancellation);
        }
        else
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        invocation.Result = XdmSequence.Create(XdmItem.FromNode(new XPathNode(tree.Document)));
        return XPathEvaluationStatus.Ok;
    }
}
