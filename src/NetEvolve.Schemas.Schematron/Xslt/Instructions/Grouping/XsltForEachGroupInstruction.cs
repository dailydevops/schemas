namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Grouping;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Patterns;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Construction;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// <c>xsl:for-each-group</c> (XSLT 2.0 section 14.3): a required <see langword="select"/>, exactly one of <c>group-by</c>,
/// <c>group-adjacent</c>, <c>group-starting-with</c>, and <c>group-ending-with</c> (XTSE1080), an optional <c>collation</c> for the
/// first two (XTSE1090), the <c>xsl:sort</c> elements that order the groups, and a sequence constructor that runs once per group. The
/// expressions are compiled by the binding of the schema, and a pattern by the shared pattern matcher (design #193). Every problem is
/// reported through the context and the compile continues after one.
/// </summary>
/// <remarks>
/// Limitations: only the codepoint collation is supported, so another <c>collation</c> is the unsupported construct error (DEF-43,
/// #55); the XSLT 3.0 attribute <c>composite</c> is the unsupported construct error below the xslt3 binding and is not allowed with a
/// pattern; the pattern is limited to the subset of the shared matcher (DEF-60); the attributes <c>collation</c> and <c>composite</c> are attribute value templates (XSLT 3.0, #1578) that are
/// resolved once per execution; the other attributes are expressions and patterns, not templates.
/// A pattern is compiled with <see cref="PatternUse.RuleContext"/>, the use of a match pattern of an instruction, because the
/// matcher has no use of its own for grouping and makes no difference between its uses yet.
/// </remarks>
internal sealed class XsltForEachGroupInstruction : IXsltInstruction
{
    private const string CodepointCollation = "http://www.w3.org/2005/xpath-functions/collation/codepoint";
    private const string AttributeConstraint = "XTSE1080";
    private const string CollationConstraint = "XTSE1090";
    private static readonly string[] Booleans = ["yes", "no", "true", "false", "1", "0"];
    private static readonly string[] GroupingAttributes =
    [
        "group-by",
        "group-adjacent",
        "group-starting-with",
        "group-ending-with",
    ];

    // The attributes that XSLT 4.0 adds to the four of XSLT 2.0; they are read under the xslt4 binding only.
    private static readonly string[] Xslt4GroupingAttributes = [.. GroupingAttributes, "split-when", "merge-when"];

    /// <inheritdoc />
    public XPathQName Name { get; } = new(XsltInstructionRegistry.Namespace, "for-each-group");

    /// <inheritdoc />
    public XsltPosition Position => XsltPosition.Instruction;

    /// <inheritdoc />
    public bool TryCompile(XsltCompileContext context, out XsltExecutable executable, out SchematronProblem problem)
    {
        ArgumentNullException.ThrowIfNull(context);

        executable = null!;
        problem = default;
        var binding = context.Binding
            ?? throw new InvalidOperationException(
                "The compiler of the context gave no query binding for an expression."
            );
        var element = context.Element;
        QueryExpression? select = null;
        bool ok;
        if (XsltElementReader.TryGetAttribute(element, "select", out var text))
        {
            ok = FlowCompile.TryCompileExpression(context, text, QueryExpressionKind.Value, out select);
        }
        else
        {
            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.AttributeMissing,
                "The xsl:for-each-group element has no select attribute.",
                element
            );
            ok = false;
        }

        ok &= TryReadComposite(context, binding, out var composite, out var compositeTemplate);
        ok &= TryCompileGrouping(
            context,
            binding,
            composite,
            compositeTemplate is not null,
            out var grouping,
            out var compositeGrouping,
            out var collation
        );

        var keys = new List<XsltSortKey>();
        ok &= XsltSortInstruction.TryReadKeys(context, keys, out var first);
        ok &= FlowCompile.TryCompileBody(context, first, out var body, out var slotEnd);
        if (!ok)
        {
            return false;
        }

        executable = new XsltForEachGroupExecutable(
            select!,
            grouping!,
            new XsltGroupAttributes(collation, compositeTemplate, compositeGrouping),
            keys.ToArray(),
            body,
            slotEnd,
            XsltElementResolver.LocationOf(element, null)
        );
        return true;
    }

    // The XSLT 3.0 attribute composite: a boolean that only the xslt3 binding knows (DEF-54, #66).
    private static bool TryReadComposite(
        XsltCompileContext context,
        IQueryBinding binding,
        out bool composite,
        out AttributeValueTemplate? template
    )
    {
        composite = false;
        template = null;
        if (!XsltElementReader.TryGetAttribute(context.Element, "composite", out _))
        {
            return true;
        }

        if (!QueryBindingNames.IsXslt3OrLater(binding.Name))
        {
            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.XsltUnsupported,
                "The composite attribute of xsl:for-each-group is an XSLT 3.0 feature and needs the xslt3 query binding.",
                context.Element
            );
            return false;
        }

        if (
            !FlowCompile.TryReadChoiceTemplate(
                context,
                context.Element,
                "composite",
                "xsl:for-each-group",
                Booleans,
                out var value,
                out template
            )
        )
        {
            return false;
        }

        composite = value is "yes" or "true" or "1";
        return true;
    }

    // Exactly one of the four attributes (XTSE1080); the collation is for the two that compare keys (XTSE1090).
    private static bool TryCompileGrouping(
        XsltCompileContext context,
        IQueryBinding binding,
        bool composite,
        bool compositeIsTemplate,
        out XsltGrouping? grouping,
        out XsltGrouping? compositeGrouping,
        out AttributeValueTemplate? collation
    )
    {
        grouping = null;
        compositeGrouping = null;
        var element = context.Element;
        var names = string.Equals(binding.Name, "xslt4", StringComparison.Ordinal)
            ? Xslt4GroupingAttributes
            : GroupingAttributes;
        var texts = new string[names.Length];
        var found = 0;
        var which = -1;
        var keyed = false;
        for (var i = 0; i < texts.Length; i++)
        {
            if (XsltElementReader.TryGetAttribute(element, names[i], out texts[i]))
            {
                found++;
                which = i;
                keyed |= i < 2;
            }
        }

        var ok = TryCheckCollation(context, keyed, out collation);
        if (found != 1)
        {
            XsltProblems.Report(
                context.Problems,
                found == 0 ? SchematronDiagnosticCodes.AttributeMissing : SchematronDiagnosticCodes.AttributeInvalid,
                found == 0
                    ? $"The xsl:for-each-group element has none of the attributes {Listed(names)}."
                    : $"The xsl:for-each-group element has more than one of the attributes {Listed(names)}.",
                element,
                AttributeConstraint
            );
            return false;
        }

        if (composite && which >= 2)
        {
            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.AttributeInvalid,
                "The composite attribute of xsl:for-each-group needs a group-by or a group-adjacent attribute.",
                element,
                CollationConstraint
            );
            return false;
        }

        ok &= TryCompileChosen(context, binding, which, texts[which], composite, out grouping);

        // A composite that is decided at run time needs the grouping of both kinds; a pattern has no composite form.
        if (ok && compositeIsTemplate && which < 2)
        {
            ok = TryCompileChosen(context, binding, which, texts[which], true, out compositeGrouping);
        }

        return ok;
    }

    // The names as the messages list them: "a, b, and c" for the four of XSLT 2.0, "a, b, c, and d" with a comma before the last.
    private static string Listed(string[] names) =>
        string.Join(", ", names, 0, names.Length - 1) + ", and " + names[names.Length - 1];

    // The key expression of group-by (0) and group-adjacent (1), or the pattern of group-starting-with (2) and group-ending-with (3).
    private static bool TryCompileChosen(
        XsltCompileContext context,
        IQueryBinding binding,
        int which,
        string text,
        bool composite,
        out XsltGrouping? grouping
    )
    {
        grouping = null;
        var location = XsltElementResolver.LocationOf(context.Element, null);
        var atomicEqual = QueryBindingNames.IsXslt4(binding.Name);
        if (which < 2)
        {
            if (!FlowCompile.TryCompileExpression(context, text, QueryExpressionKind.Value, out var key))
            {
                return false;
            }

            grouping =
                which == 0
                    ? new XsltGroupByGrouping(key, location, composite, atomicEqual)
                    : new XsltGroupAdjacentGrouping(key, location, composite, atomicEqual);
            return true;
        }

        if (which > 3)
        {
            return TryCompileCondition(context, which == 5, text, location, out grouping);
        }

        var matcher = new PatternMatcher(binding);
        if (!matcher.TryCompile(text, PatternUse.RuleContext, context.Scope, out var pattern, out var patternProblem))
        {
            context.Problems.Add(in patternProblem);
            return false;
        }

        grouping = new XsltPatternGrouping(matcher, pattern, ending: which == 3, location);
        return true;
    }

    // The condition of split-when (variables group and next) or merge-when (variables group-a and group-b): the variables are the
    // two slots after the ones of the scope, and the grouping binds them for every evaluation.
    private static bool TryCompileCondition(
        XsltCompileContext context,
        bool merge,
        string text,
        DocumentLocation location,
        out XsltGrouping? grouping
    )
    {
        grouping = null;
        var outer = context.Scope;
        var names = new List<string>(outer.VariableNames);
        var firstSlot = names.Count;
        names.Add(VariableKey.Of(string.Empty, merge ? "group-a" : "group"));
        names.Add(VariableKey.Of(string.Empty, merge ? "group-b" : "next"));
        var scope = new QueryStaticScope(
            outer.Namespaces,
            names.ToArray(),
            outer.BaseUri,
            outer.Edition,
            defaultElementNamespace: outer.DefaultElementNamespace,
            defaultCollation: outer.DefaultCollation
        );
        if (!FlowCompile.TryCompileExpression(context, text, QueryExpressionKind.Boolean, out var condition, scope))
        {
            return false;
        }

        grouping = merge
            ? new XsltMergeWhenGrouping(condition, firstSlot, location)
            : new XsltSplitWhenGrouping(condition, firstSlot, location);
        return true;
    }

    private static bool TryCheckCollation(XsltCompileContext context, bool keyed, out AttributeValueTemplate? template)
    {
        if (!FlowCompile.TryReadTemplate(context, context.Element, "collation", out var collation, out template))
        {
            return false;
        }

        if (collation is null && template is null)
        {
            return true;
        }

        if (!keyed)
        {
            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.AttributeInvalid,
                "The collation attribute of xsl:for-each-group needs a group-by or a group-adjacent attribute.",
                context.Element,
                CollationConstraint
            );
            return false;
        }

        if (template is not null || string.Equals(collation, CodepointCollation, StringComparison.Ordinal))
        {
            return true;
        }

        XsltProblems.Report(
            context.Problems,
            SchematronDiagnosticCodes.XsltUnsupported,
            $"The collation '{collation}' is not supported; only the codepoint collation is (DEF-43, #55).",
            context.Element
        );
        return false;
    }
}
