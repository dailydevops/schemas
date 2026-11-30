namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Numbering;

using System;
using System.Globalization;
using NetEvolve.Schemas.Schematron.Patterns;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// <c>xsl:number</c> (XSLT 2.0 section 12, DEF-07, #19): the numbers of a <see langword="value"/> expression, or the position of a node counted at
/// the level <c>single</c>, <c>multiple</c>, or <c>any</c> with the patterns <c>count</c> and <see langword="from"/>, formatted with the
/// <c>format</c> tokens and written as text into the sink. The patterns are compiled by the shared pattern matcher (design #193), and
/// the numbers are formatted by the one integer formatter of the XPath package (XP-35, see <see cref="NumberFormat"/>).
/// </summary>
/// <remarks>
/// Limitations: the attributes are constants, not attribute value templates (#681); <c>lang</c> and <c>letter-value</c> are read and
/// have no effect, every language is English as in <c>format-integer</c>; the XSLT 3.0 attribute <c>start-at</c> is the unsupported
/// construct error; <c>ordinal</c> asks for the English ordinal form whatever its value; a pattern is limited to the subset of the shared
/// matcher (DEF-60) and is compiled with <see cref="PatternUse.RuleContext"/>, as for <c>xsl:for-each-group</c>. At the levels
/// <c>single</c> and <c>multiple</c> the nodes searched are the descendants of the nearest ancestor that matches <see langword="from"/>, and
/// nothing is counted when there is none; at the level <c>any</c> the nodes counted are the ancestors-or-self and the preceding nodes
/// that follow or are the nearest one that matches <see langword="from"/> (attributes of other elements are not on the preceding axis), and the
/// result is empty when none matches <see langword="from"/>. The count at the level <c>any</c> walks the document once per call.
/// </remarks>
internal sealed class XsltNumberInstruction : IXsltInstruction
{
    private static readonly string[] Levels = ["single", "multiple", "any"];

    /// <inheritdoc />
    public XPathQName Name { get; } = new(XsltInstructionRegistry.Namespace, "number");

    /// <inheritdoc />
    public XsltPosition Position => XsltPosition.Instruction;

    /// <inheritdoc />
    public bool TryCompile(XsltCompileContext context, out XsltExecutable executable, out SchematronProblem problem)
    {
        ArgumentNullException.ThrowIfNull(context);

        executable = null!;
        problem = default;
        var element = context.Element;
        var ok = true;
        if (XsltElementReader.TryGetAttribute(element, "start-at", out _))
        {
            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.XsltUnsupported,
                "The start-at attribute of xsl:number is an XSLT 3.0 feature and is not supported.",
                element
            );
            ok = false;
        }

        if (XsltVariableInstruction.HasContent(element))
        {
            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.ElementMisplaced,
                "The xsl:number element is empty.",
                element,
                FlowCompile.MisplacedConstraint
            );
            ok = false;
        }

        ok &= FlowCompile.TryReadChoice(context, element, "level", "xsl:number", Levels, out var level);
        ok &= TryReadExpression(context, "value", out var value, out var hasValue);
        ok &= TryReadExpression(context, "select", out var select, out var hasSelect);
        ok &= TryReadPattern(context, "count", out var count, out var hasCount);
        ok &= TryReadPattern(context, "from", out var from, out var hasFrom);
        if (hasValue && (hasSelect || hasCount || hasFrom || level is not null))
        {
            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.AttributeInvalid,
                "The xsl:number element has a value attribute together with select, level, count, or from.",
                element,
                "XTSE0975"
            );
            ok = false;
        }

        ok &= TryReadFormat(context, out var format);
        if (!ok)
        {
            return false;
        }

        executable = new XsltNumberExecutable(
            value,
            select,
            level switch
            {
                "multiple" => NumberLevel.Multiple,
                "any" => NumberLevel.Any,
                _ => NumberLevel.Single,
            },
            count?.Pattern,
            from?.Pattern,
            count?.Matcher ?? from?.Matcher,
            format!,
            XsltElementResolver.LocationOf(element, null)
        );
        return true;
    }

    private static bool TryReadExpression(
        XsltCompileContext context,
        string name,
        out QueryExpression? expression,
        out bool present
    )
    {
        expression = null;
        present = XsltElementReader.TryGetAttribute(context.Element, name, out var text);
        return !present || FlowCompile.TryCompileExpression(context, text, QueryExpressionKind.Value, out expression);
    }

    private static bool TryReadPattern(
        XsltCompileContext context,
        string name,
        out PatternAttribute? attribute,
        out bool present
    )
    {
        attribute = null;
        present = XsltElementReader.TryGetAttribute(context.Element, name, out var text);
        if (!present)
        {
            return true;
        }

        var binding = context.Binding
            ?? throw new InvalidOperationException(
                "The compiler of the context gave no query binding for an expression."
            );
        var matcher = new PatternMatcher(binding);
        if (
            !matcher.TryCompile(
                text.AsSpan(),
                PatternUse.RuleContext,
                context.Scope,
                out var pattern,
                out var patternProblem
            )
        )
        {
            context.Problems.Add(in patternProblem);
            return false;
        }

        attribute = new PatternAttribute(matcher, pattern);
        return true;
    }

    private static bool TryReadFormat(XsltCompileContext context, out NumberFormat? format)
    {
        format = null;
        var element = context.Element;
        var ok = FlowCompile.TryReadConstant(context, element, "format", "xsl:number", out var text);
        ok &= FlowCompile.TryReadConstant(context, element, "grouping-separator", "xsl:number", out var separator);
        ok &= FlowCompile.TryReadConstant(context, element, "grouping-size", "xsl:number", out var sizeText);
        ok &= FlowCompile.TryReadConstant(context, element, "ordinal", "xsl:number", out var ordinal);
        ok &= FlowCompile.TryReadChoice(
            context,
            element,
            "letter-value",
            "xsl:number",
            ["alphabetic", "traditional"],
            out _
        );
        _ = FlowCompile.TryReadConstant(context, element, "lang", "xsl:number", out _);
        var size = 0;
        if (
            sizeText is not null
            && (!int.TryParse(sizeText.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out size) || size < 1)
        )
        {
            FlowCompile.Report(
                context,
                SchematronDiagnosticCodes.AttributeInvalid,
                $"The grouping-size '{sizeText}' of the xsl:number element is not a positive integer.",
                element,
                FlowCompile.InvalidValueConstraint
            );
            ok = false;
        }

        if (!ok)
        {
            return false;
        }

        if (
            NumberFormat.TryParse(
                string.IsNullOrEmpty(text) ? "1" : text!,
                separator,
                size,
                ordinal is { Length: > 0 },
                out format,
                out var reason
            )
        )
        {
            return true;
        }

        FlowCompile.Report(
            context,
            SchematronDiagnosticCodes.AttributeInvalid,
            reason!,
            element,
            FlowCompile.InvalidValueConstraint
        );
        return false;
    }

    private sealed class PatternAttribute(PatternMatcher matcher, CompiledPattern pattern)
    {
        internal PatternMatcher Matcher { get; } = matcher;

        internal CompiledPattern Pattern { get; } = pattern;
    }
}
