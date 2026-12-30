namespace NetEvolve.Schemas.XPath.Functions.InvisibleXml;

using System;
using System.Globalization;
using System.Text;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The parsing function that <c>fn:invisible-xml</c> returns: <c>fn(xs:string) as item()</c>. It holds the compiled grammar only; the
/// state of a parse lives in the call, so one function item can be used from several evaluations.
/// </summary>
internal abstract class IxmlParsing : XdmFunction
{
    private static readonly FunctionSignature ParseSignature = new(
        [DeclaredResultTypes.Bind("xs:string")],
        DeclaredResultTypes.Bind("item()")
    );

    private readonly bool _failOnError;

    protected IxmlParsing(bool failOnError)
        : base(null, ParseSignature) => _failOnError = failOnError;

    /// <inheritdoc />
    /// <exception cref="XPathException">The argument is not a string, the input fails with <c>fail-on-error</c> (FOIX0002), or a bound is exceeded.</exception>
    public sealed override XdmSequence Invoke(XPathEvaluationContext context, ReadOnlySpan<XdmSequence> arguments)
    {
        var converted = FunctionConversion.Convert(
            arguments[0],
            new(XPathItemType.String, Occurrence.ExactlyOne),
            context.Annotations,
            context.Limits,
            context
        );
        _ = converted[0].TryGetString(out var text);
        string xml;
        try
        {
            xml = Parse(text!, context);
        }
        catch (IxmlOutputException failure)
        {
            xml = Fail(text!, -1, failure.Message);
        }
        catch (IxmlParseFailure failure)
        {
            xml = Fail(text!, failure.Position, failure.Message);
        }

        if (_failOnError && xml.StartsWith("<fail ", StringComparison.Ordinal))
        {
            throw IxmlErrors.ParseFailed(Describe(xml));
        }

        return XdmSequence.Create(XdmItem.FromNode(new XPathNode(Load(xml, context).Document)));
    }

    /// <summary>Parses a string.</summary>
    /// <returns>The XML text of the result.</returns>
    /// <exception cref="IxmlParseFailure">The input is not in the language.</exception>
    /// <exception cref="IxmlOutputException">The parse result is not well-formed XML.</exception>
    protected abstract string Parse(string text, XPathEvaluationContext context);

    private static string Describe(string xml)
    {
        var start = xml.IndexOf("<message>", StringComparison.Ordinal);
        var end = xml.IndexOf("</message>", StringComparison.Ordinal);
        return start >= 0 && end > start ? xml.Substring(start + 9, end - start - 9) : "the input does not conform";
    }

    private static XmlDocumentTree Load(string xml, XPathEvaluationContext context)
    {
        var options = XmlReaderOptions.Default.WithLimits(
            XmlReaderLimits.Default.WithMaxElementDepth(IxmlResultBuilder.MaxDepth + 2)
        );
        _ = context;
        try
        {
            return XmlDocumentLoader.LoadFromMemory(xml.AsMemory(), options);
        }
        catch (XmlParseException)
        {
            // The text is well-formed by construction, so only a limit of the XML loader can end here.
            throw IxmlErrors.Limit("size of the result document");
        }
    }

    /// <summary>Writes the failure document: the state, and where and why the parse stopped.</summary>
    protected static string Fail(string text, int position, string message)
    {
        var xml = new StringBuilder("<fail xmlns:ixml=\"")
            .Append(IxmlXmlText.Namespace)
            .Append("\" ixml:state=\"failed\">");
        if (position >= 0)
        {
            var line = 1;
            var column = 1;
            var points = CodePoints.Decode(text);
            for (var i = 0; i < position && i < points.Length; i++)
            {
                if (points[i] == '\n')
                {
                    line++;
                    column = 1;
                }
                else
                {
                    column++;
                }
            }

            _ = xml.Append("<line>").Append(line.ToString(CultureInfo.InvariantCulture)).Append("</line>");
            _ = xml.Append("<column>").Append(column.ToString(CultureInfo.InvariantCulture)).Append("</column>");
            _ = xml.Append("<pos>").Append(position.ToString(CultureInfo.InvariantCulture)).Append("</pos>");
            if (position < points.Length && CodePoints.IsXmlChar(points[position]))
            {
                _ = xml.Append("<unexpected>");
                IxmlXmlText.Escape(xml, char.ConvertFromUtf32(points[position]), attribute: false);
                _ = xml.Append("</unexpected>");
            }
        }

        _ = xml.Append("<message>");
        IxmlXmlText.Escape(xml, message, attribute: false);
        return xml.Append("</message></fail>").ToString();
    }
}
