namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;

using System;
using System.Runtime.InteropServices;
using NetEvolve.Schemas.Schematron.Evaluation.Assertions;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Construction;

/// <summary>
/// The attributes of one <c>xsl:sort</c> of which at least one is an attribute value template with an expression (XSLT 2.0 section
/// 5.6, #681). The templates are evaluated once per execution of the instruction that sorts, with the focus of that instruction;
/// the constants are kept so that the combination of the effective values can be checked as a whole.
/// </summary>
/// <remarks>Limitation: the lexical form of <c>lang</c> is not checked, and a <c>data-type</c> that is a QName is XTDE0030 like any other word.</remarks>
internal sealed class XsltSortAttributes
{
    private static readonly string[] Orders = ["ascending", "descending"];
    private static readonly string[] YesNo = ["yes", "no"];
    private static readonly string[] DataTypes = ["text", "number"];
    private static readonly string[] CaseOrders = ["upper-first", "lower-first"];

    private readonly Attribute _order;
    private readonly Attribute _stable;
    private readonly Attribute _dataType;
    private readonly Attribute _collation;
    private readonly Attribute _lang;
    private readonly Attribute _caseOrder;

    internal XsltSortAttributes(
        Attribute order,
        Attribute stable,
        Attribute dataType,
        Attribute collation,
        Attribute lang,
        Attribute caseOrder
    )
    {
        _order = order;
        _stable = stable;
        _dataType = dataType;
        _collation = collation;
        _lang = lang;
        _caseOrder = caseOrder;
    }

    /// <summary>Gets the slots the templates read.</summary>
    internal int[] ReferencedSlots
    {
        get
        {
            var slots = new SlotSet();
            foreach (
                var attribute in (ReadOnlySpan<Attribute>)[_order, _stable, _dataType, _collation, _lang, _caseOrder]
            )
            {
                _ = slots.Add(attribute.Template is null ? default : attribute.Template.ReferencedSlots);
            }

            return slots.ToArray();
        }
    }

    /// <summary>Evaluates the templates and checks the effective values.</summary>
    /// <param name="frame">The frame; its focus is the focus of the templates.</param>
    /// <param name="location">The location of the <c>xsl:sort</c>, for a problem.</param>
    /// <param name="descending">The effective direction when the status is <see cref="QueryStatus.Ok"/>.</param>
    /// <param name="asText">Whether the effective data type is text.</param>
    /// <param name="asNumber">Whether the effective data type is number.</param>
    /// <returns>The status; the problem is read with <see cref="XsltFrame.TakeProblem"/>.</returns>
    internal QueryStatus TryResolve(
        XsltFrame frame,
        in DocumentLocation location,
        out bool descending,
        out bool asText,
        out bool asNumber
    )
    {
        descending = false;
        asText = false;
        asNumber = false;
        if (
            TryResolve(frame, in location, "order", in _order, Orders, out var order) == QueryStatus.Problem
            || TryResolve(frame, in location, "stable", in _stable, YesNo, out _) == QueryStatus.Problem
            || TryResolve(frame, in location, "data-type", in _dataType, DataTypes, out var dataType)
                == QueryStatus.Problem
            || TryResolve(frame, in location, "collation", in _collation, null, out var collation)
                == QueryStatus.Problem
            || TryResolve(frame, in location, "lang", in _lang, null, out var lang) == QueryStatus.Problem
            || TryResolve(frame, in location, "case-order", in _caseOrder, CaseOrders, out var caseOrder)
                == QueryStatus.Problem
        )
        {
            return QueryStatus.Problem;
        }

        if (XsltSortInstruction.UnsupportedReason(dataType, collation, lang, caseOrder) is { } reason)
        {
            return frame.Fail(new SchematronProblem(SchematronDiagnosticCodes.EvaluationFailed, reason, location));
        }

        descending = string.Equals(order, "descending", StringComparison.Ordinal);
        asText = string.Equals(dataType, "text", StringComparison.Ordinal);
        asNumber = string.Equals(dataType, "number", StringComparison.Ordinal);
        return QueryStatus.Ok;
    }

    private static QueryStatus TryResolve(
        XsltFrame frame,
        in DocumentLocation location,
        string name,
        in Attribute attribute,
        string[]? allowed,
        out string? value
    ) => FlowTemplate.TryResolve(frame, in location, name, attribute.Constant, attribute.Template, allowed, out value);

    /// <summary>One attribute: its constant value, or its template.</summary>
    [StructLayout(LayoutKind.Auto)]
    internal readonly struct Attribute(string? constant, AttributeValueTemplate? template)
    {
        internal string? Constant { get; } = constant;

        internal AttributeValueTemplate? Template { get; } = template;
    }
}
