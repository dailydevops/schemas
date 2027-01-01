namespace NetEvolve.Schemas.Schematron.Xslt.Accumulators;

using System;
using System.Collections.Generic;
using NetEvolve.Arguments;
using NetEvolve.Schemas.Schematron.Patterns;
using NetEvolve.Schemas.Schematron.Scopes;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// <c>xsl:accumulator</c> (XSLT 3.0 section 18.2): a top-level declaration with a <c>name</c>, a required <c>initial-value</c>, an
/// optional <see langword="as"/>, and one or more <c>xsl:accumulator-rule</c> children. A rule has a <c>match</c> pattern, a <c>phase</c> of
/// <c>start</c> (the default) or <c>end</c>, and the new value as <see langword="select"/> or as content, which read the previous value as
/// <c>$value</c>. The patterns are compiled by the shared pattern matcher, as the patterns of <c>xsl:key</c> are. The compile scope
/// of the element is the scope the compiler gives a declaration of the second pass, so <c>initial-value</c> and the rules see the
/// global variables and call stylesheet functions. Every problem is reported through the context and the compile continues after
/// one; a failed compile returns <see langword="false"/> with a default problem, which means that the problems are already reported.
/// </summary>
/// <remarks>
/// <c>streamable</c> is not read here; it says whether a streamed document may use the accumulator (#2509). Limitations: the package has no
/// <c>use-accumulators</c> restriction for trees, so an accumulator applies to every document loaded as a tree; the rule of a phase that fires for a node is the last
/// matching one in declaration order, the default priority of a pattern does not take part.
/// </remarks>
internal sealed class XsltAccumulatorInstruction : IXsltInstruction
{
    private const string ValueName = "value";
    private const string AttributeConstraint = "XTSE0020";
    private const string ContentConstraint = "XTSE0010";

    /// <inheritdoc />
    public XPathQName Name { get; } = new(XsltInstructionRegistry.Namespace, "accumulator");

    /// <inheritdoc />
    public XsltPosition Position => XsltPosition.Declaration;

    /// <inheritdoc />
    public bool TryCompile(XsltCompileContext context, out XsltExecutable executable, out SchematronProblem problem)
    {
        ArgumentNullException.ThrowIfNull(context);

        executable = null!;
        problem = default;
        var element = context.Element;
        var ok = TryReadName(context, out var name, out var written);
        ok &= TryReadType(context, written, out var type);
        ok &= TryCompileInitial(context, out var initial);

        var names = new List<string>(context.Scope.VariableNames);
        var valueSlot = names.Count;
        var rules = new List<XsltAccumulatorRule>();
        var slotEnd = valueSlot + 1;
        ok &= TryReadRules(context, names, rules, ref slotEnd);
        if (!ok)
        {
            return false;
        }

        executable = new XsltAccumulatorDeclaration(
            new XsltAccumulatorComponent(
                name,
                written,
                initial!,
                type,
                rules.ToArray(),
                valueSlot,
                slotEnd - valueSlot,
                XsltElementResolver.LocationOf(element, null)
            )
        );
        return true;
    }

    private static bool TryReadName(XsltCompileContext context, out XPathQName name, out string written)
    {
        name = default;
        var element = context.Element;
        if (!XsltElementReader.TryReadVariableName(context.Problems, element, "xsl:accumulator", out written))
        {
            return false;
        }

        _ = XsltElementReader.TryParseQName(written, out var prefix, out var local);
        var namespaceName = string.Empty;
        if (prefix is not null && !XsltElementReader.TryResolvePrefix(element, prefix, out namespaceName))
        {
            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.AttributeInvalid,
                $"The name '{written}' of the accumulator uses the prefix '{prefix}', which is not bound to a namespace.",
                element,
                "XTSE0280"
            );
            return false;
        }

        name = new XPathQName(namespaceName, local);
        return true;
    }

    private static bool TryReadType(XsltCompileContext context, string written, out XsltSequenceType? type)
    {
        type = null;
        var element = context.Element;
        if (!XsltElementReader.TryGetAttribute(element, "as", out var typeText))
        {
            return true;
        }

        if (
            XsltSequenceType.TryParse(
                typeText,
                XsltElementReader.StaticContext(element, context.Binding),
                out type,
                out var diagnostic
            )
        )
        {
            return true;
        }

        XsltProblems.Report(
            context.Problems,
            SchematronDiagnosticCodes.ExpressionInvalid,
            $"The type '{typeText}' of the accumulator '{written}' is not valid: {diagnostic.Message}",
            element,
            diagnostic.Code
        );
        return false;
    }

    private static bool TryCompileInitial(XsltCompileContext context, out QueryExpression? initial)
    {
        initial = null;
        if (XsltElementReader.TryGetAttribute(context.Element, "initial-value", out var text))
        {
            return Compile(context, text, context.Scope.VariableNames, out initial);
        }

        XsltProblems.Report(
            context.Problems,
            SchematronDiagnosticCodes.AttributeMissing,
            "The xsl:accumulator element has no initial-value attribute.",
            context.Element,
            AttributeConstraint
        );
        return false;
    }

    private static bool Compile(
        XsltCompileContext context,
        string text,
        IReadOnlyList<string> names,
        out QueryExpression? expression
    )
    {
        var outer = context.Scope;
        var binding = context.Binding
            ?? throw new InvalidOperationException(
                "The compiler of the context gave no query binding for an expression."
            );
        var scope = new QueryStaticScope(
            outer.Namespaces,
            names,
            outer.BaseUri,
            outer.Edition,
            defaultCollation: outer.DefaultCollation,
            schemaRole: outer.SchemaRole
        );
        if (binding.TryCompile(text, QueryExpressionKind.Value, scope, out expression, out var found))
        {
            return true;
        }

        context.Problems.Add(in found);
        return false;
    }

    // The content is one or more xsl:accumulator-rule elements (XTSE0010); the rules are compiled in a scope with $value.
    private static bool TryReadRules(
        XsltCompileContext context,
        List<string> names,
        List<XsltAccumulatorRule> rules,
        ref int slotEnd
    )
    {
        var ok = true;
        var seen = false;
        for (var child = context.Element.Node.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            if (child.Kind == XmlNodeKind.Element && XsltElementReader.IsXslt(child, "accumulator-rule"))
            {
                seen = true;
                var scope = new List<string>(names) { ValueName };
                var rule = TryReadRule(context, new XPathNode(child), scope);
                slotEnd = Math.Max(slotEnd, scope.Count);
                if (rule is null)
                {
                    ok = false;
                }
                else
                {
                    rules.Add(rule);
                }
            }
            else if (
                child.Kind == XmlNodeKind.Element
                || (child.Kind == XmlNodeKind.Text && !XsltElementReader.IsWhitespace(child.StringValue))
            )
            {
                XsltProblems.Report(
                    context.Problems,
                    SchematronDiagnosticCodes.ElementMisplaced,
                    "The xsl:accumulator element has only xsl:accumulator-rule children.",
                    new XPathNode(child),
                    ContentConstraint
                );
                ok = false;
            }
        }

        if (!seen)
        {
            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.ElementMisplaced,
                "The xsl:accumulator element has no xsl:accumulator-rule child.",
                context.Element,
                ContentConstraint
            );
            ok = false;
        }

        return ok;
    }

    private static XsltAccumulatorRule? TryReadRule(XsltCompileContext context, XPathNode element, List<string> names)
    {
        context = context.InRoleOf(element);
        var ok = TryCompileMatch(context, element, out var match);
        ok &= TryReadPhase(context, element, out var atEnd);
        ok &= TryReadCapture(context, element, atEnd, out var capture);
        QueryExpression? use = null;
        XsltBodyExecutable? body = null;
        var hasSelect = XsltElementReader.TryGetAttribute(element, "select", out var text);
        var hasContent = XsltVariableInstruction.HasContent(element);
        if (hasSelect && hasContent)
        {
            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.ElementMisplaced,
                "The xsl:accumulator-rule element has either a select attribute or content, not both.",
                element,
                "XTSE3190"
            );
            ok = false;
        }
        else if (hasSelect)
        {
            ok &= Compile(context, text, names, out use);
        }
        else
        {
            ok &= XsltSequenceConstructor.TryCompile(context, element.Node.FirstChild, names, out body);
        }

        return ok ? new XsltAccumulatorRule(match!, atEnd, use, body, capture) : null;
    }

    // The capture attribute exists under xslt4 only (XSLT 4.0, capturing accumulators); under xslt3 it is ignored.
    private static bool TryReadCapture(XsltCompileContext context, XPathNode element, bool atEnd, out bool capture)
    {
        capture = false;
        if (
            !string.Equals(context.Binding?.Name, "xslt4", StringComparison.Ordinal)
            || !XsltElementReader.TryGetAttribute(element, "capture", out var text)
        )
        {
            return true;
        }

        switch (text.Trim())
        {
            case "yes" or "true" or "1":
                capture = true;
                break;
            case "no" or "false" or "0":
                break;
            default:
                XsltProblems.Report(
                    context.Problems,
                    SchematronDiagnosticCodes.AttributeInvalid,
                    $"The value '{text}' of the capture attribute of xsl:accumulator-rule is not a boolean.",
                    element,
                    AttributeConstraint
                );
                return false;
        }

        if (capture && !atEnd)
        {
            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.AttributeInvalid,
                "The xsl:accumulator-rule element specifies capture=\"yes\" without phase=\"end\".",
                element,
                "XTSE3355"
            );
            capture = false;
            return false;
        }

        return true;
    }

    private static bool TryReadPhase(XsltCompileContext context, XPathNode element, out bool atEnd)
    {
        atEnd = false;
        if (!XsltElementReader.TryGetAttribute(element, "phase", out var phase) || phase == "start")
        {
            return true;
        }

        if (phase == "end")
        {
            atEnd = true;
            return true;
        }

        XsltProblems.Report(
            context.Problems,
            SchematronDiagnosticCodes.AttributeInvalid,
            $"The value '{phase}' of the phase attribute of xsl:accumulator-rule is neither start nor end.",
            element,
            AttributeConstraint
        );
        return false;
    }

    private static bool TryCompileMatch(XsltCompileContext context, XPathNode element, out CompiledPattern? match)
    {
        match = null;
        if (!XsltElementReader.TryGetAttribute(element, "match", out var text))
        {
            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.AttributeMissing,
                "The xsl:accumulator-rule element has no match attribute.",
                element,
                AttributeConstraint
            );
            return false;
        }

        var binding = context.Binding
            ?? throw new InvalidOperationException(
                "The compiler of the context gave no query binding for an expression."
            );
        var matcher = new PatternMatcher(binding);
        if (matcher.TryCompile(text, PatternUse.KeyMatch, context.Scope, out var compiled, out var found))
        {
            match = compiled;
            return true;
        }

        context.Problems.Add(in found);
        return false;
    }
}
