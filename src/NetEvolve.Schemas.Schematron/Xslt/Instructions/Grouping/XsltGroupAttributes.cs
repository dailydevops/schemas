namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Grouping;

using System;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Construction;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;

/// <summary>
/// The attributes of one <c>xsl:for-each-group</c> that are attribute value templates with an expression (XSLT 3.0 section 14.3, #1578):
/// <c>collation</c> and <c>composite</c>. They are resolved once per execution with the focus of the instruction.
/// </summary>
internal sealed class XsltGroupAttributes(
    AttributeValueTemplate? collation,
    AttributeValueTemplate? composite,
    XsltGrouping? compositeGrouping
)
{
    private const string CodepointCollation = "http://www.w3.org/2005/xpath-functions/collation/codepoint";
    private static readonly string[] Booleans = ["yes", "no", "true", "false", "1", "0"];

    /// <summary>Gets the slots the templates read.</summary>
    internal int[] ReferencedSlots =>
        new SlotSet()
            .Add(collation is null ? default : collation.ReferencedSlots)
            .Add(composite is null ? default : composite.ReferencedSlots)
            .ToArray();

    /// <summary>Resolves the templates and picks the grouping.</summary>
    /// <param name="frame">The frame; its focus is the focus of the templates.</param>
    /// <param name="location">The location of the instruction, for a problem.</param>
    /// <param name="grouping">The grouping of the constant composite value.</param>
    /// <param name="chosen">The grouping to run when the status is <see cref="QueryStatus.Ok"/>.</param>
    /// <returns>The status; the problem is read with <see cref="XsltFrame.TakeProblem"/>.</returns>
    internal QueryStatus TryResolve(
        XsltFrame frame,
        in DocumentLocation location,
        XsltGrouping grouping,
        out XsltGrouping chosen
    )
    {
        chosen = grouping;
        if (
            FlowTemplate.TryResolve(frame, in location, "collation", null, collation, null, out var uri)
            == QueryStatus.Problem
        )
        {
            return QueryStatus.Problem;
        }

        if (uri is not null && !string.Equals(uri, CodepointCollation, StringComparison.Ordinal))
        {
            return frame.Fail(
                new SchematronProblem(
                    SchematronDiagnosticCodes.EvaluationFailed,
                    $"The collation '{uri}' is not supported; only the codepoint collation is (DEF-43, #55).",
                    location
                )
            );
        }

        if (
            FlowTemplate.TryResolve(frame, in location, "composite", null, composite, Booleans, out var value)
            == QueryStatus.Problem
        )
        {
            return QueryStatus.Problem;
        }

        if (value is not ("yes" or "true" or "1"))
        {
            return QueryStatus.Ok;
        }

        if (compositeGrouping is null)
        {
            return frame.Fail(
                new SchematronProblem(
                    SchematronDiagnosticCodes.EvaluationFailed,
                    "The composite attribute of xsl:for-each-group needs a group-by or a group-adjacent attribute.",
                    location,
                    "XTSE1090"
                )
            );
        }

        chosen = compositeGrouping;
        return QueryStatus.Ok;
    }
}
