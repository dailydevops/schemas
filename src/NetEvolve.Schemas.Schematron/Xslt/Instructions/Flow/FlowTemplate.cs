namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;

using System;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Construction;

/// <summary>The run-time side of the attribute value templates of the flow instructions (#681).</summary>
internal static class FlowTemplate
{
    internal const string InvalidEffectiveValueConstraint = "XTDE0030";

    /// <summary>Evaluates a template with the focus of the frame, and checks the effective value against the permitted words.</summary>
    /// <param name="frame">The frame.</param>
    /// <param name="location">The location of the instruction, for a problem.</param>
    /// <param name="name">The attribute name, for a problem.</param>
    /// <param name="constant">The value when there is no template.</param>
    /// <param name="template">The template, or <see langword="null"/> for a constant.</param>
    /// <param name="allowed">The permitted words, or <see langword="null"/> for any value.</param>
    /// <param name="value">The effective value, without surrounding white space when a word list is given.</param>
    /// <returns><see cref="QueryStatus.Problem"/> when the evaluation failed or the value is not permitted (XTDE0030).</returns>
    internal static QueryStatus TryResolve(
        XsltFrame frame,
        in DocumentLocation location,
        string name,
        string? constant,
        AttributeValueTemplate? template,
        string[]? allowed,
        out string? value
    )
    {
        ArgumentNullException.ThrowIfNull(frame);

        value = constant;
        if (template is null)
        {
            return QueryStatus.Ok;
        }

        if (template.TryEvaluate(frame, in location, out var text) == QueryStatus.Problem)
        {
            return QueryStatus.Problem;
        }

        if (allowed is not null)
        {
            text = text.Trim();
            if (Array.IndexOf(allowed, text) < 0)
            {
                return frame.Fail(
                    new SchematronProblem(
                        SchematronDiagnosticCodes.EvaluationFailed,
                        $"The effective value '{text}' of the attribute '{name}' is none of: {string.Join(", ", allowed)}.",
                        location,
                        InvalidEffectiveValueConstraint
                    )
                );
            }
        }

        value = text;
        return QueryStatus.Ok;
    }
}
