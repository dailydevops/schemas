namespace NetEvolve.Schemas.Schematron.Xslt.Functions;

using System;
using System.Text;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// <c>xsl:select</c> (XSLT 4.0 draft, section "The xsl:select Instruction", qt4cg/qtspecs commit
/// <c>f0c99407a0db5b0f23fe892f2c6a66602aaece49</c>): the expression is the text content of the element, not a sequence constructor, and the
/// result is its value after the coercion to the optional <see langword="as"/> type. <c>xsl:fallback</c> children are ignored.
/// </summary>
/// <remarks>
/// The expression is the last text node child; without one, or with only whitespace, the result is the empty sequence. The instruction
/// is registered for every binding, and under a binding other than <c>xslt4</c> it fails as an unsupported element (or runs the
/// <c>xsl:fallback</c> children, as before). Limitation: the item types of <see langword="as"/> are the built-in ones, like the
/// types of a function result.
/// </remarks>
internal sealed class XsltSelectInstruction : IXsltInstruction
{
    private const string FallbackLocalName = "fallback";

    /// <inheritdoc />
    public XPathQName Name { get; } = new(XsltInstructionRegistry.Namespace, "select");

    /// <inheritdoc />
    public XsltPosition Position => XsltPosition.Instruction;

    /// <inheritdoc />
    public bool TryCompile(XsltCompileContext context, out XsltExecutable executable, out SchematronProblem problem)
    {
        ArgumentNullException.ThrowIfNull(context);

        executable = null!;
        problem = default;
        var element = context.Element;
        if (!string.Equals(context.Binding?.Name, "xslt4", StringComparison.Ordinal))
        {
            return TryCompileOutsideXslt4(context, out executable, out problem);
        }

        var ok = true;
        string? expression = null;
        for (var child = element.Node.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            if (child.Kind == XmlNodeKind.Text)
            {
                expression = child.StringValue;
            }
            else if (!(child.Kind == XmlNodeKind.Element && XsltElementReader.IsXslt(child, FallbackLocalName)))
            {
                XsltProblems.Report(
                    context.Problems,
                    SchematronDiagnosticCodes.ElementMisplaced,
                    "The xsl:select element has no content other than xsl:fallback and the text of the expression.",
                    child.Kind == XmlNodeKind.Element ? new XPathNode(child) : element,
                    "XTSE0010"
                );
                ok = false;
            }
        }

        XsltSequenceType? type = null;
        if (
            XsltElementReader.TryGetAttribute(element, "as", out var typeText)
            && !XsltSequenceType.TryParse(
                typeText,
                XsltElementReader.StaticContext(element, context.Binding),
                out type,
                out var found
            )
        )
        {
            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.ExpressionInvalid,
                $"The type '{typeText}' of the xsl:select element is not valid: {found.Message}",
                element,
                found.Code
            );
            ok = false;
        }

        QueryExpression? value = null;
        if (expression is not null && !IsWhitespace(expression))
        {
            var binding = context.Binding
                ?? throw new InvalidOperationException(
                    "The compiler of the context gave no query binding for an expression."
                );
            if (!binding.TryCompile(expression, QueryExpressionKind.Value, context.Scope, out value, out var invalid))
            {
                context.Problems.Add(in invalid);
                ok = false;
            }
        }

        if (!ok)
        {
            return false;
        }

        executable = new XsltSelectExecutable(value, type, XsltElementResolver.LocationOf(element, null));
        return true;
    }

    private static bool IsWhitespace(string text)
    {
        foreach (var c in text)
        {
            if (c is not (' ' or '\t' or '\n' or '\r'))
            {
                return false;
            }
        }

        return true;
    }

    private static bool TryCompileOutsideXslt4(
        XsltCompileContext context,
        out XsltExecutable executable,
        out SchematronProblem problem
    )
    {
        var element = context.Element;
        for (var child = element.Node.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            if (XsltElementReader.IsXslt(child, FallbackLocalName))
            {
                return new XsltFallbackInstruction().TryCompile(context, out executable, out problem);
            }
        }

        executable = null!;
        problem = new SchematronProblem(
            SchematronDiagnosticCodes.XsltUnsupported,
            "The XSLT element 'xsl:select' is not supported.",
            XsltElementResolver.LocationOf(element, null)
        );
        return false;
    }
}
