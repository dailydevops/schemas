namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;

using System;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// <c>xsl:assert</c> (XSLT 3.0 section "Assertions"): a required <c>test</c>, an optional <c>error-code</c> attribute value template, and
/// the message as <c>xsl:message</c> builds it (an optional <see langword="select"/> and a sequence constructor). Assertions are off
/// unless the validator builder enables them, which the specification allows (#27).
/// </summary>
internal sealed class XsltAssertInstruction : IXsltInstruction
{
    /// <inheritdoc />
    public XPathQName Name { get; } = new(XsltInstructionRegistry.Namespace, "assert");

    /// <inheritdoc />
    public XsltPosition Position => XsltPosition.Instruction;

    /// <inheritdoc />
    public bool TryCompile(XsltCompileContext context, out XsltExecutable executable, out SchematronProblem problem)
    {
        ArgumentNullException.ThrowIfNull(context);

        executable = null!;
        problem = default;
        var element = context.Element;
        QueryExpression? test = null;
        bool ok;
        if (XsltElementReader.TryGetAttribute(element, "test", out var testText))
        {
            ok = FlowCompile.TryCompileExpression(context, testText, QueryExpressionKind.Boolean, out test);
        }
        else
        {
            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.AttributeMissing,
                "The xsl:assert element has no test attribute.",
                element
            );
            ok = false;
        }

        ok &= FlowCompile.TryReadTemplate(context, element, "error-code", out var code, out var codeTemplate);
        QueryExpression? select = null;
        if (XsltElementReader.TryGetAttribute(element, "select", out var selectText))
        {
            ok &= FlowCompile.TryCompileExpression(context, selectText, QueryExpressionKind.Value, out select);
        }

        ok &= FlowCompile.TryCompileBody(context, element.Node.FirstChild, out var body, out var slotEnd);
        if (!ok)
        {
            return false;
        }

        var location = XsltElementResolver.LocationOf(element, null);
        executable = new XsltAssertExecutable(
            test!,
            code,
            codeTemplate,
            new XsltMessageExecutable(
                select,
                body,
                false,
                XsltMessageInstruction.ConstructsNodes(element),
                null,
                slotEnd,
                location
            ),
            slotEnd,
            location
        );
        return true;
    }
}
