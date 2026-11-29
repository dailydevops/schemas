namespace NetEvolve.Schemas.Schematron.Xslt.ContextItem;

using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.XPath.Api;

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
        var use = "optional";
        var ok = true;
        if (XsltElementReader.TryGetAttribute(element, "use", out var text))
        {
            use = text.Trim();
            if (use is not ("required" or "optional" or "absent"))
            {
                XsltProblems.Report(
                    context.Problems,
                    SchematronDiagnosticCodes.AttributeInvalid,
                    $"The use attribute of xsl:global-context-item is '{text}', not required, optional, or absent (XTSE0020).",
                    element,
                    "XTSE0020"
                );
                ok = false;
            }
        }

        XsltSequenceType? type = null;
        if (XsltElementReader.TryGetAttribute(element, "as", out var typeText))
        {
            if (use == "absent")
            {
                XsltProblems.Report(
                    context.Problems,
                    SchematronDiagnosticCodes.AttributeInvalid,
                    "The as attribute of xsl:global-context-item is not allowed with use=\"absent\" (XTSE3089).",
                    element,
                    "XTSE3089"
                );
                ok = false;
            }
            else if (
                !XsltSequenceType.TryParse(typeText, XsltElementReader.StaticContext(element), out type, out var found)
            )
            {
                XsltProblems.Report(
                    context.Problems,
                    SchematronDiagnosticCodes.ExpressionInvalid,
                    $"The type '{typeText}' of xsl:global-context-item is not valid: {found.Message}",
                    element,
                    found.Code
                );
                ok = false;
            }
        }

        if (!ok)
        {
            return false;
        }

        executable = new XsltGlobalContextItemDeclaration(
            use == "absent" ? null : type,
            XsltElementResolver.LocationOf(element, null)
        );
        return true;
    }
}
