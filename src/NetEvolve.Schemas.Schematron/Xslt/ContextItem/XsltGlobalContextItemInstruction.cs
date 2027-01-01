namespace NetEvolve.Schemas.Schematron.Xslt.ContextItem;

using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// <c>xsl:global-context-item</c> (XSLT 3.0 section 6.6.3): a top-level declaration with the optional attributes <see langword="as"/>
/// (a sequence type, default <c>item()</c>) and <see langword="use"/> ("required", "optional", or "absent", default
/// "optional"). The element is read here; the run checks the validated document against it.
/// </summary>
/// <remarks>
/// Limitation: a Schematron run always has the validated document, so use="absent" is accepted without a check and the document
/// stays the context item of the globals.
/// </remarks>
internal sealed class XsltGlobalContextItemInstruction : IXsltInstruction
{
    /// <inheritdoc />
    public XPathQName Name { get; } = new(XsltInstructionRegistry.Namespace, "global-context-item");

    /// <inheritdoc />
    public XsltPosition Position => XsltPosition.Declaration;

    /// <inheritdoc />
    public bool TryCompile(XsltCompileContext context, out XsltExecutable executable, out SchematronProblem problem)
    {
        ArgumentNullException.ThrowIfNull(context);

        executable = null!;
        problem = default;
        var element = context.Element;
        if (!TryRead(context, element, "xsl:global-context-item", out var use, out var type))
        {
            return false;
        }

        executable = new XsltGlobalContextItemDeclaration(
            use == XsltContextItemUse.Absent ? null : type,
            XsltElementResolver.LocationOf(element, null)
        );
        return true;
    }

    /// <summary>Reads the <c>use</c> and <see langword="as"/> attributes of <c>xsl:global-context-item</c> or <c>xsl:context-item</c>; every problem is reported.</summary>
    /// <param name="context">The compile context.</param>
    /// <param name="element">The <c>xsl:context-item</c> or <c>xsl:global-context-item</c> element.</param>
    /// <param name="name">The element name for messages.</param>
    /// <param name="use">The use.</param>
    /// <param name="type">The declared type, or <see langword="null"/> for none.</param>
    /// <returns><see langword="true"/> when both attributes are valid.</returns>
    internal static bool TryRead(
        XsltCompileContext context,
        XPathNode element,
        string name,
        out XsltContextItemUse use,
        out XsltSequenceType? type
    )
    {
        use = XsltContextItemUse.Optional;
        type = null;
        var ok = true;
        if (XsltElementReader.TryGetAttribute(element, "use", out var text))
        {
            switch (text.Trim())
            {
                case "required":
                    use = XsltContextItemUse.Required;
                    break;
                case "optional":
                    break;
                case "absent":
                    use = XsltContextItemUse.Absent;
                    break;
                default:
                    XsltProblems.Report(
                        context.Problems,
                        SchematronDiagnosticCodes.AttributeInvalid,
                        $"The use attribute of {name} is '{text}', not required, optional, or absent (XTSE0020).",
                        element,
                        "XTSE0020"
                    );
                    ok = false;
                    break;
            }
        }

        if (XsltElementReader.TryGetAttribute(element, "as", out var typeText))
        {
            if (use == XsltContextItemUse.Absent)
            {
                XsltProblems.Report(
                    context.Problems,
                    SchematronDiagnosticCodes.AttributeInvalid,
                    $"The as attribute of {name} is not allowed with use=\"absent\" (XTSE3089).",
                    element,
                    "XTSE3089"
                );
                ok = false;
            }
            else if (
                !XsltSequenceType.TryParse(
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
                    $"The type '{typeText}' of {name} is not valid: {found.Message}",
                    element,
                    found.Code
                );
                ok = false;
            }
        }

        return ok;
    }
}
