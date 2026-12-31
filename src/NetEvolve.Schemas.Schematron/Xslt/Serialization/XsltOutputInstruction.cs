namespace NetEvolve.Schemas.Schematron.Xslt.Serialization;

using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// <c>xsl:output</c> (XSLT 3.0 section 26.1): an empty top-level declaration. The attributes <c>name</c>, <c>method</c>,
/// <c>use-character-maps</c> and the boolean serialization parameters are checked; the other parameters are free text. The declaration
/// is then ignored (#33): it is not applied to the SVRL output.
/// </summary>
internal sealed class XsltOutputInstruction : IXsltInstruction
{
    private const string Display = "xsl:output";
    private const string MethodConstraint = "XTSE1570";

    private static readonly string[] Booleans =
    [
        "allow-duplicate-names",
        "byte-order-mark",
        "escape-uri-attributes",
        "include-content-type",
        "indent",
        "omit-xml-declaration",
        "undeclare-prefixes",
    ];

    // The boolean parameters that XSLT 4.0 adds; they are checked under xslt4 only (xslt3 ignores them).
    private static readonly string[] Booleans4 =
    [
        "canonical",
        "escape-solidus",
        "indent-attributes",
        "json-lines",
        "csv-header",
    ];

    /// <inheritdoc />
    public XPathQName Name { get; } = new(XsltInstructionRegistry.Namespace, "output");

    /// <inheritdoc />
    public XsltPosition Position => XsltPosition.Declaration;

    /// <inheritdoc />
    public bool TryCompile(XsltCompileContext context, out XsltExecutable executable, out SchematronProblem problem)
    {
        ArgumentNullException.ThrowIfNull(context);

        executable = null!;
        problem = default;
        var ok = XsltSerializationReader.CheckQName(context, Display, "name");
        ok &= XsltSerializationReader.CheckQNames(context, Display, "use-character-maps");
        ok &= CheckMethod(context);
        foreach (var attribute in Booleans)
        {
            ok &= XsltSerializationReader.CheckBoolean(context, Display, attribute, false);
        }

        ok &= XsltSerializationReader.CheckBoolean(context, Display, "standalone", true);
        if (string.Equals(context.Binding?.Name, "xslt4", StringComparison.Ordinal))
        {
            foreach (var attribute in Booleans4)
            {
                ok &= XsltSerializationReader.CheckBoolean(context, Display, attribute, false);
            }
        }

        ok &= CheckEmpty(context);
        if (!ok)
        {
            return false;
        }

        executable = new XsltSerializationDeclaration();
        return true;
    }

    // XTSE1570: an unprefixed method is a standard name; a prefixed QName is implementation-defined and accepted.
    private static bool CheckMethod(XsltCompileContext context)
    {
        if (!XsltElementReader.TryGetAttribute(context.Element, "method", out var value))
        {
            return true;
        }

        var method = value.Trim();
        if (
            method is "xml" or "html" or "xhtml" or "text" or "json" or "adaptive"
            || (method == "csv" && string.Equals(context.Binding?.Name, "xslt4", StringComparison.Ordinal))
        )
        {
            return true;
        }

        if (!XsltElementReader.TryParseQName(method, out var prefix, out _) || prefix is null)
        {
            XsltSerializationReader.Report(
                context,
                Display,
                $"The method '{method}' is not xml, html, xhtml, text, json, adaptive, or a prefixed QName.",
                MethodConstraint
            );
            return false;
        }

        return XsltSerializationReader.CheckQName(context, Display, "method");
    }

    private static bool CheckEmpty(XsltCompileContext context)
    {
        for (var child = context.Element.Node.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            if (
                child.Kind == XmlNodeKind.Element
                || (child.Kind == XmlNodeKind.Text && !XsltElementReader.IsWhitespace(child.StringValue))
            )
            {
                XsltProblems.Report(
                    context.Problems,
                    SchematronDiagnosticCodes.ElementMisplaced,
                    "The xsl:output element must be empty.",
                    context.Element,
                    XsltSerializationReader.ContentConstraint
                );
                return false;
            }
        }

        return true;
    }
}
