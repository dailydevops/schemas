namespace NetEvolve.Schemas.Schematron.Xslt.Templates;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// <c>xsl:apply-imports</c> (XSLT 2.0 section 6.6, #17) and <c>xsl:next-match</c> (section 6.7, #18): the content is <c>xsl:with-param</c>
/// elements. The instruction runs at run time against the current template rule, so it compiles without a lookup.
/// </summary>
/// <remarks>
/// Limitation: <see langword="use-when"/> on an <c>xsl:with-param</c> is not honored.
/// </remarks>
internal sealed class XsltApplyImportsInstruction : IXsltInstruction
{
    private readonly string _localName;
    private readonly bool _nextMatch;

    /// <summary>Initializes a new instance of the <see cref="XsltApplyImportsInstruction"/> class.</summary>
    /// <param name="nextMatch"><see langword="true"/> for <c>xsl:next-match</c>, <see langword="false"/> for <c>xsl:apply-imports</c>.</param>
    internal XsltApplyImportsInstruction(bool nextMatch = false)
    {
        _nextMatch = nextMatch;
        _localName = nextMatch ? "next-match" : "apply-imports";
        Name = new(XsltInstructionRegistry.Namespace, _localName);
    }

    /// <inheritdoc />
    public XPathQName Name { get; }

    /// <inheritdoc />
    public XsltPosition Position => XsltPosition.Instruction;

    /// <inheritdoc />
    public bool TryCompile(XsltCompileContext context, out XsltExecutable executable, out SchematronProblem problem)
    {
        ArgumentNullException.ThrowIfNull(context);

        executable = null!;
        problem = default;
        var ok = true;
        var names = new List<string>(context.Scope.VariableNames);
        var arguments = new List<XsltCallArgument>();
        for (var child = context.Element.Node.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            if (child.Kind == XmlNodeKind.Element && XsltElementReader.IsXslt(child, "with-param"))
            {
                ok &= XsltCallTemplateInstruction.TryReadArgument(context, new XPathNode(child), names, arguments);
            }
            else if (
                child.Kind == XmlNodeKind.Element
                || (child.Kind == XmlNodeKind.Text && !XsltElementReader.IsWhitespace(child.StringValue))
            )
            {
                XsltProblems.Report(
                    context.Problems,
                    SchematronDiagnosticCodes.ElementMisplaced,
                    $"The only children that xsl:{_localName} allows are xsl:with-param elements.",
                    child.Kind == XmlNodeKind.Element ? new XPathNode(child) : context.Element,
                    "XTSE0010"
                );
                ok = false;
            }
        }

        if (!ok)
        {
            return false;
        }

        executable = new XsltApplyImportsExecutable(
            arguments.ToArray(),
            names.Count,
            _nextMatch,
            XsltElementResolver.LocationOf(context.Element, null),
            PassesParametersOn(context)
        );
        return true;
    }

    // XSLT 4.0 draft, "Overriding Template Rules" (qtspecs issue 1861): the invocation parameters are passed on only under xslt4, and only
    // when the effective version of the instruction is 4.0 or greater; version="3.0" on the instruction or an ancestor restores 3.0.
    private static bool PassesParametersOn(XsltCompileContext context)
    {
        if (!QueryBindingNames.IsXslt4(context.Binding?.Name) || context.Element.Tree is not { } tree)
        {
            return false;
        }

        for (
            var current = context.Element.Node;
            !current.IsEmpty && current.Kind == XmlNodeKind.Element;
            current = current.Parent
        )
        {
            var value = XsltStandardScope.Read(current, tree.Names, "version");
            if (value is not null)
            {
                // The major version: the leading digits of the value.
                var major = 0;
                var digits = 0;
                foreach (var c in value.AsSpan().Trim())
                {
                    if (c is < '0' or > '9' || major > 1000)
                    {
                        break;
                    }

                    major = (major * 10) + (c - '0');
                    digits++;
                }

                if (digits > 0)
                {
                    return major >= 4;
                }
            }
        }

        return true;
    }
}
