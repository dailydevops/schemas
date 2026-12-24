namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// <c>xsl:try</c> (XSLT 3.0 section 8.3): a sequence constructor or a <see langword="select"/>, then one or more <c>xsl:catch</c>
/// elements; only <c>xsl:fallback</c> may follow the first catch (<c>XTSE0010</c>), and a <see langword="select"/> excludes content
/// (<c>XTSE3140</c> on <c>xsl:try</c>, <c>XTSE3150</c> on <c>xsl:catch</c>). The attribute <c>rollback-output</c> is <c>yes</c> or <c>no</c> and defaults to <c>yes</c>.
/// </summary>
/// <remarks>
/// Limitation: the variables <c>err:value</c> and <c>err:additional</c> are always the empty sequence, because the XPath run reports no
/// error value. Under <c>xslt4</c> (#2902) <c>err:stack-trace</c> lists at most 16 frames, innermost first, each a map of <c>module</c> and
/// <c>line-number</c> of the function or template that runs, and <c>err:map</c> holds all error variables under their local names; <c>err:module</c>, <c>err:line-number</c>, and <c>err:column-number</c> are the location of the failing expression and
/// empty when it is unknown.
/// </remarks>
internal sealed class XsltTryInstruction : IXsltInstruction
{
    private const string CatchLocalName = "catch";
    private const string FallbackLocalName = "fallback";
    private const string ContentConstraint = "XTSE3140";
    private const string CatchContentConstraint = "XTSE3150";
    private const string PrefixConstraint = "XTSE0280";

    private static readonly string[] Booleans = ["yes", "no", "true", "false", "1", "0"];

    /// <inheritdoc />
    public XPathQName Name { get; } = new(XsltInstructionRegistry.Namespace, "try");

    /// <inheritdoc />
    public XsltPosition Position => XsltPosition.Instruction;

    /// <inheritdoc />
    public bool TryCompile(XsltCompileContext context, out XsltExecutable executable, out SchematronProblem problem)
    {
        ArgumentNullException.ThrowIfNull(context);

        problem = default;
        executable = null!;
        var element = context.Element;
        var ok = FlowCompile.TryReadChoice(context, element, "rollback-output", "xsl:try", Booleans, out var rollback);

        QueryExpression? select = null;
        var hasSelect = XsltElementReader.TryGetAttribute(element, "select", out var selectText);
        if (hasSelect)
        {
            ok &= FlowCompile.TryCompileExpression(context, selectText, QueryExpressionKind.Value, out select);
        }

        ok &= TryScan(context, element, hasSelect, out var catches);
        if (catches.Count == 0 && ok)
        {
            Misplaced(context, element, "The xsl:try element has no xsl:catch child.");
            ok = false;
        }

        XsltBodyExecutable? body = null;
        var slotEnd = context.Scope.VariableNames.Count;
        if (!hasSelect)
        {
            ok &= FlowCompile.TryCompileBody(context, element.Node.FirstChild, out body, out slotEnd, CatchLocalName);
        }

        var clauses = new List<XsltCatchClause>();
        foreach (var catchNode in catches)
        {
            ok &= TryReadCatch(context, catchNode, out var clause, out var end);
            slotEnd = Math.Max(slotEnd, end);
            if (clause is not null)
            {
                clauses.Add(clause);
            }
        }

        if (!ok)
        {
            return false;
        }

        executable = new XsltTryExecutable(
            select,
            body,
            clauses.ToArray(),
            rollback is null || rollback is "yes" or "true" or "1",
            slotEnd
        );
        return true;
    }

    // Checks the order of the content and collects the catch elements.
    private static bool TryScan(
        XsltCompileContext context,
        XPathNode element,
        bool hasSelect,
        out List<XPathNode> catches
    )
    {
        catches = [];
        var ok = true;
        var seenCatch = false;
        var reportedContent = false;
        for (var child = element.Node.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            if (child.Kind == XmlNodeKind.Text && XsltElementReader.IsWhitespace(child.StringValue))
            {
                continue;
            }

            var isCatch = child.Kind == XmlNodeKind.Element && XsltElementReader.IsXslt(child, CatchLocalName);
            if (isCatch)
            {
                var node = new XPathNode(child);
                if (!XsltUseWhen.TryIsExcluded(context, node, out var excluded))
                {
                    ok = false;
                }
                else if (!excluded)
                {
                    catches.Add(node);
                }

                seenCatch = true;
            }
            else if (child.Kind == XmlNodeKind.Element && XsltElementReader.IsXslt(child, FallbackLocalName))
            {
                continue;
            }
            else if (seenCatch)
            {
                Misplaced(
                    context,
                    element,
                    "The xsl:try element allows only xsl:catch and xsl:fallback after the first xsl:catch."
                );
                ok = false;
            }
            else if (hasSelect && !reportedContent)
            {
                FlowCompile.Report(
                    context,
                    SchematronDiagnosticCodes.ElementMisplaced,
                    "An xsl:try element has either a select attribute or content, not both.",
                    element,
                    ContentConstraint
                );
                reportedContent = true;
                ok = false;
            }
        }

        return ok;
    }

    private static bool TryReadCatch(
        XsltCompileContext context,
        XPathNode catchNode,
        out XsltCatchClause? clause,
        out int slotEnd
    )
    {
        clause = null;
        var ok = TryReadErrors(context, catchNode, out var tests);
        var outer = context.Scope;
        var names = new List<string>(outer.VariableNames);
        var firstSlot = names.Count;
        foreach (var variable in XsltCatchClause.Variables)
        {
            names.Add(VariableKey.Of(XsltCatchClause.ErrorNamespace, variable));
        }

        var xslt4 = string.Equals(context.Binding?.Name, "xslt4", StringComparison.Ordinal);
        if (xslt4)
        {
            foreach (var variable in XsltCatchClause.Xslt4Variables)
            {
                names.Add(VariableKey.Of(XsltCatchClause.ErrorNamespace, variable));
            }
        }

        var scope = new QueryStaticScope(
            outer.Namespaces,
            names.ToArray(),
            outer.BaseUri,
            outer.Edition,
            defaultCollation: outer.DefaultCollation,
            schemaRole: outer.SchemaRole
        );
        QueryExpression? select = null;
        XsltBodyExecutable? body = null;
        if (XsltElementReader.TryGetAttribute(catchNode, "select", out var selectText))
        {
            ok &= FlowCompile.TryCompileExpression(context, selectText, QueryExpressionKind.Value, out select, scope);
            if (XsltVariableInstruction.HasContent(catchNode))
            {
                FlowCompile.Report(
                    context,
                    SchematronDiagnosticCodes.ElementMisplaced,
                    "An xsl:catch element has either a select attribute or content, not both.",
                    catchNode,
                    CatchContentConstraint
                );
                ok = false;
            }
        }
        else
        {
            ok &= XsltSequenceConstructor.TryCompile(context, catchNode.Node.FirstChild, names, out body);
        }

        slotEnd = names.Count;
        if (ok)
        {
            clause = new XsltCatchClause(
                tests,
                select,
                body,
                firstSlot,
                context.Binding
                    ?? throw new InvalidOperationException("The compiler of the context gave no query binding."),
                scope,
                xslt4
            );
        }

        return ok;
    }

    // The errors attribute: a list of name tests, or no test when the attribute is absent.
    private static bool TryReadErrors(
        XsltCompileContext context,
        XPathNode catchNode,
        out (string? Namespace, string? Local)[]? tests
    )
    {
        tests = null;
        if (!XsltElementReader.TryGetAttribute(catchNode, "errors", out var text))
        {
            return true;
        }

        var tokens = text.Split([' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
        var list = new List<(string?, string?)>();
        foreach (var token in tokens)
        {
            if (!TryParseTest(catchNode, token, out var test, out var message, out var constraint))
            {
                FlowCompile.Report(context, SchematronDiagnosticCodes.AttributeInvalid, message, catchNode, constraint);
                return false;
            }

            list.Add(test);
        }

        if (list.Count == 0)
        {
            FlowCompile.Report(
                context,
                SchematronDiagnosticCodes.AttributeInvalid,
                "The errors attribute of the xsl:catch element has no name test.",
                catchNode,
                FlowCompile.InvalidValueConstraint
            );
            return false;
        }

        tests = list.ToArray();
        return true;
    }

    // A name test: * | *:local | prefix:* | prefix:local | Q{uri}* | Q{uri}local | local (no namespace). A null part matches anything.
    private static bool TryParseTest(
        XPathNode catchNode,
        string token,
        out (string? Namespace, string? Local) test,
        out string message,
        out string constraint
    )
    {
        test = default;
        message = string.Empty;
        constraint = FlowCompile.InvalidValueConstraint;
        if (token == "*")
        {
            return true;
        }

        string? uri;
        string local;
        var close = token.AsSpan().IndexOf('}');
        if (token.StartsWith("Q{", StringComparison.Ordinal) && close > 0)
        {
            uri = token.Substring(2, close - 2);
            local = token.Substring(close + 1);
        }
        else
        {
            var colon = token.AsSpan().IndexOf(':');
            if (colon < 0)
            {
                uri = string.Empty;
                local = token;
            }
            else
            {
                var prefix = token.Substring(0, colon);
                local = token.Substring(colon + 1);
                if (prefix == "*")
                {
                    uri = null;
                }
                else if (!TryResolvePrefix(catchNode, prefix, out uri))
                {
                    message =
                        $"The prefix '{prefix}' in the errors attribute of the xsl:catch element is not declared.";
                    constraint = PrefixConstraint;
                    return false;
                }
            }
        }

        if (local.Length == 0 || local.AsSpan().IndexOfAny(':', '{', '}') >= 0)
        {
            message = $"The name test '{token}' in the errors attribute of the xsl:catch element is not valid.";
            return false;
        }

        test = (uri, local == "*" ? null : local);
        return true;
    }

    private static bool TryResolvePrefix(XPathNode element, string prefix, out string? uri)
    {
        ArgumentNullException.ThrowIfNull(element.Tree);

        var names = element.Tree.Names;
        for (var node = element.Node.FirstNamespace; !node.IsEmpty; node = node.NextNamespace)
        {
            var name = node.Name;
            if (!name.Local.IsEmpty && string.Equals(names.GetString(name.Local), prefix, StringComparison.Ordinal))
            {
                uri = node.StringValue;
                return true;
            }
        }

        uri = null;
        return false;
    }

    private static void Misplaced(XsltCompileContext context, XPathNode element, string message) =>
        FlowCompile.Report(
            context,
            SchematronDiagnosticCodes.ElementMisplaced,
            message,
            element,
            FlowCompile.MisplacedConstraint
        );
}
