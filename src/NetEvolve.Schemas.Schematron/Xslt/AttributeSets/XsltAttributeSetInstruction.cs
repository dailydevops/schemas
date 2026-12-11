namespace NetEvolve.Schemas.Schematron.Xslt.AttributeSets;

using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Construction;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// <c>xsl:attribute-set</c> (XSLT 2.0 section 7.1): a top-level declaration with a required <c>name</c>, an optional
/// <c>use-attribute-sets</c>, and <c>xsl:attribute</c> children. The instructions that name the set expand it from the
/// <see cref="XsltAttributeSetTable"/>; this compile checks the declaration itself: the name, the children, every attribute of the
/// set (so that a static error shows also for a set that nothing uses), and the names and the cycles of its own
/// <c>use-attribute-sets</c>. Every problem is reported through the context and the compile continues after one; a failed compile
/// returns <see langword="false"/> with a default problem, which means that the problems are already reported.
/// </summary>
/// <remarks>Limitation: the XSLT 3.0 attribute <c>streamable</c> is the unsupported construct error, and so is <c>visibility</c> outside a used package and an <c>xsl:override</c>.</remarks>
internal sealed class XsltAttributeSetInstruction : IXsltInstruction
{
    private const string InvalidValueConstraint = "XTSE0020";
    private const string ChildConstraint = "XTSE0010";

    /// <inheritdoc />
    public XPathQName Name { get; } = new(XsltInstructionRegistry.Namespace, "attribute-set");

    /// <inheritdoc />
    public XsltPosition Position => XsltPosition.Declaration;

    /// <inheritdoc />
    public bool TryCompile(XsltCompileContext context, out XsltExecutable executable, out SchematronProblem problem)
    {
        ArgumentNullException.ThrowIfNull(context);

        executable = null!;
        problem = default;
        var element = context.Element;
        var ok = TryReadName(context, out var key);
        foreach (var attribute in new[] { "visibility", "streamable" })
        {
            // The linker reads the visibility of a set that a package or an xsl:override declares (#2344).
            if (attribute == "visibility" && IsComponentPlace(element))
            {
                continue;
            }

            if (XsltElementReader.TryGetAttribute(element, attribute, out _))
            {
                ConstructionCompile.ReportUnsupported(
                    context,
                    element,
                    attribute,
                    "xsl:attribute-set",
                    "the XSLT 3.0 attribute is not supported"
                );
                ok = false;
            }
        }

        ok &= TryCompileChildren(context);
        if (
            ok
            && XsltElementReader.TryGetAttribute(element, "use-attribute-sets", out var used)
            && context.AttributeSets is { } sets
        )
        {
            ok &= sets.TryCompile(element, used, [.. context.Scope.VariableNames], context.Problems, key, out _);
        }

        if (!ok)
        {
            return false;
        }

        executable = new XsltAttributeSetDeclaration();
        return true;
    }

    private static bool IsComponentPlace(XPathNode element)
    {
        var parent = element.Node.Parent;
        return !parent.IsEmpty
            && (XsltElementReader.IsXslt(parent, "package") || XsltElementReader.IsXslt(parent, "override"));
    }

    private static bool TryReadName(XsltCompileContext context, out string? key)
    {
        key = null;
        var element = context.Element;
        if (!XsltElementReader.TryReadVariableName(context.Problems, element, "xsl:attribute-set", out var name))
        {
            return false;
        }

        if (XsltAttributeSetTable.TryKey(element, name, out var resolved))
        {
            key = resolved;
            return true;
        }

        XsltProblems.Report(
            context.Problems,
            SchematronDiagnosticCodes.AttributeInvalid,
            $"The prefix of the name '{name}' of the xsl:attribute-set element is not bound to a namespace.",
            element,
            InvalidValueConstraint
        );
        return false;
    }

    // Only xsl:attribute elements and white space are content; the attributes compile in the scope of the declaration, which sees the globals.
    private static bool TryCompileChildren(XsltCompileContext context)
    {
        var ok = true;
        var element = context.Element;
        for (var child = element.Node.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            if (child.Kind == XmlNodeKind.Text)
            {
                if (!XsltElementReader.IsWhitespace(child.StringValue))
                {
                    XsltProblems.Report(
                        context.Problems,
                        SchematronDiagnosticCodes.ElementMisplaced,
                        "The xsl:attribute-set element has character data as a child; only xsl:attribute is allowed.",
                        element,
                        ChildConstraint
                    );
                    ok = false;
                }
            }
            else if (child.Kind == XmlNodeKind.Element)
            {
                var node = new XPathNode(child);
                if (!XsltElementReader.IsXslt(child, "attribute"))
                {
                    XsltProblems.Report(
                        context.Problems,
                        SchematronDiagnosticCodes.ElementMisplaced,
                        "The xsl:attribute-set element has a child other than xsl:attribute.",
                        node,
                        ChildConstraint
                    );
                    ok = false;
                }
                else if (!XsltUseWhen.TryIsExcluded(context, node, out var excluded))
                {
                    ok = false;
                }
                else if (!excluded)
                {
                    ok &= context.CompileChildIn(node, context.Scope) is not null;
                }
            }
        }

        return ok;
    }
}
