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
/// <c>xsl:switch</c> (XSLT 4.0 draft, section "Conditional processing", qt4cg/qtspecs commit
/// <c>f0c99407a0db5b0f23fe892f2c6a66602aaece49</c>): a required <see langword="select"/>, one or more <c>xsl:when</c> children with a
/// <c>test</c>, and an optional last <c>xsl:otherwise</c>. The result of a branch is its <see langword="select"/> or its sequence constructor,
/// not both. The instruction reads its children directly, like <c>xsl:choose</c>.
/// </summary>
/// <remarks>
/// <para>
/// The selector is evaluated once into a slot that no name of the stylesheet can reach (a name in a reserved namespace), and each
/// <c>test</c> is compiled as the general comparison <c>selector = (test)</c>, so the comparison uses the rules of the XPath
/// <c>=</c> operator with the default collation in scope.
/// </para>
/// <para>
/// Limitation: the selector is converted to one atomic item by <c>exactly-one(data(...))</c>; the error code of a selector that is
/// not one atomic item is the one of that function, not <c>XPTY0004</c>. The instruction is registered for every binding, and under
/// a binding other than <c>xslt4</c> it fails as an unsupported element (or runs the <c>xsl:fallback</c> children, as before).
/// </para>
/// </remarks>
internal sealed class XsltSwitchInstruction : IXsltInstruction
{
    private const string SelectorNamespace = "urn:netevolve:schemas:schematron:xslt:switch";

    /// <inheritdoc />
    public XPathQName Name { get; } = new(XsltInstructionRegistry.Namespace, "switch");

    /// <inheritdoc />
    public XsltPosition Position => XsltPosition.Instruction;

    /// <inheritdoc />
    public bool TryCompile(XsltCompileContext context, out XsltExecutable executable, out SchematronProblem problem)
    {
        ArgumentNullException.ThrowIfNull(context);

        executable = null!;
        problem = default;
        if (!string.Equals(context.Binding?.Name, "xslt4", StringComparison.Ordinal))
        {
            return TryCompileOutsideXslt4(context, out executable, out problem);
        }

        var element = context.Element;
        var outer = context.Scope;
        var slot = outer.VariableNames.Count;
        var key = VariableKey.Of(
            SelectorNamespace,
            "selector-" + slot.ToString(System.Globalization.CultureInfo.InvariantCulture)
        );
        var names = new List<string>(outer.VariableNames) { key };
        var inner = new QueryStaticScope(
            outer.Namespaces,
            names.ToArray(),
            outer.BaseUri,
            outer.Edition,
            defaultElementNamespace: outer.DefaultElementNamespace,
            defaultCollation: outer.DefaultCollation,
            schemaRole: outer.SchemaRole
        );

        QueryExpression? selector = null;
        var ok = true;
        if (XsltElementReader.TryGetAttribute(element, "select", out var selectText))
        {
            ok &= FlowCompile.TryCompileExpression(
                context,
                $"exactly-one(data(({selectText})))",
                QueryExpressionKind.Value,
                out selector
            );
        }
        else
        {
            Report(
                context,
                SchematronDiagnosticCodes.AttributeMissing,
                "The xsl:switch element has no select attribute.",
                element,
                null
            );
            ok = false;
        }

        var branches = new List<XsltSwitchBranch>();
        XsltSwitchBranch? otherwise = null;
        var slotEnd = names.Count;
        for (var child = element.Node.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            if (child.Kind == XmlNodeKind.Text && !XsltElementReader.IsWhitespace(child.StringValue))
            {
                Misplaced(context, element, "The xsl:switch element has no text content.");
                ok = false;
            }
            else if (child.Kind == XmlNodeKind.Element)
            {
                var branch = new XPathNode(child);
                if (!XsltUseWhen.TryIsExcluded(context, branch, out var excluded))
                {
                    ok = false;
                    continue;
                }

                if (excluded)
                {
                    continue;
                }

                ok &= TryReadChild(context, branch, inner, key, names, branches, ref otherwise, ref slotEnd);
            }
        }

        if (branches.Count == 0 && ok)
        {
            Misplaced(context, element, "The xsl:switch element has no xsl:when child.");
            ok = false;
        }

        if (!ok)
        {
            return false;
        }

        executable = new XsltSwitchExecutable(selector!, slot, [.. branches], otherwise, slotEnd);
        return true;
    }

    // Before XSLT 4.0 the element is unknown: its xsl:fallback children run in its place, and without them it is unsupported.
    private static bool TryCompileOutsideXslt4(
        XsltCompileContext context,
        out XsltExecutable executable,
        out SchematronProblem problem
    )
    {
        var element = context.Element;
        for (var child = element.Node.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            if (XsltElementReader.IsXslt(child, "fallback"))
            {
                return new XsltFallbackInstruction().TryCompile(context, out executable, out problem);
            }
        }

        executable = null!;
        problem = new SchematronProblem(
            SchematronDiagnosticCodes.XsltUnsupported,
            "The XSLT element 'xsl:switch' is not supported.",
            XsltElementResolver.LocationOf(element, null)
        );
        return false;
    }

    private static bool TryReadChild(
        XsltCompileContext context,
        XPathNode child,
        QueryStaticScope scope,
        string key,
        List<string> names,
        List<XsltSwitchBranch> branches,
        ref XsltSwitchBranch? otherwise,
        ref int slotEnd
    )
    {
        if (XsltElementReader.IsXslt(child.Node, "when"))
        {
            if (otherwise is not null)
            {
                Misplaced(context, child, "The xsl:when element is not allowed after xsl:otherwise.");
                return false;
            }

            if (!TryReadBranch(context, child, scope, key, names, "xsl:when", true, out var branch, out var end))
            {
                slotEnd = Math.Max(slotEnd, end);
                return false;
            }

            branches.Add(branch);
            slotEnd = Math.Max(slotEnd, end);
            return true;
        }

        if (XsltElementReader.IsXslt(child.Node, "otherwise"))
        {
            if (otherwise is not null)
            {
                Misplaced(context, child, "The xsl:switch element has more than one xsl:otherwise.");
                return false;
            }

            var ok = TryReadBranch(
                context,
                child,
                scope,
                key,
                names,
                "xsl:otherwise",
                false,
                out var branch,
                out var end
            );
            otherwise = ok ? branch : null;
            slotEnd = Math.Max(slotEnd, end);
            return ok;
        }

        // XSLT 4.0 ignores xsl:fallback children of xsl:switch.
        if (XsltElementReader.IsXslt(child.Node, "fallback"))
        {
            return true;
        }

        Misplaced(
            context,
            child,
            "The xsl:switch element has no content other than xsl:when, xsl:otherwise, and xsl:fallback."
        );
        return false;
    }

    private static bool TryReadBranch(
        XsltCompileContext context,
        XPathNode element,
        QueryStaticScope scope,
        string key,
        List<string> names,
        string elementName,
        bool withTest,
        out XsltSwitchBranch branch,
        out int slotEnd
    )
    {
        context = context.InRoleOf(element);
        scope = scope.WithSchemaRole(context.Scope.SchemaRole);
        branch = null!;
        var ok = true;
        QueryExpression? test = null;
        if (withTest)
        {
            if (XsltElementReader.TryGetAttribute(element, "test", out var testText))
            {
                // The comparison of the XPath = operator between the selector and the sequence of the test.
                var variable = "$Q{" + SelectorNamespace + "}" + VariableKey.ToQName(key).LocalName;
                ok &= FlowCompile.TryCompileExpression(
                    context,
                    $"{variable} = ({testText})",
                    QueryExpressionKind.Boolean,
                    out test,
                    scope
                );
            }
            else
            {
                XsltProblems.Report(
                    context.Problems,
                    SchematronDiagnosticCodes.AttributeMissing,
                    $"The {elementName} element has no test attribute.",
                    element
                );
                ok = false;
            }
        }

        QueryExpression? select = null;
        var hasSelect = XsltElementReader.TryGetAttribute(element, "select", out var selectText);
        if (hasSelect)
        {
            ok &= FlowCompile.TryCompileExpression(context, selectText, QueryExpressionKind.Value, out select, scope);
        }

        var local = new List<string>(names);
        var bodyOk = XsltSequenceConstructor.TryCompile(context, element.Node.FirstChild, local, out var body);
        slotEnd = local.Count;
        ok &= bodyOk;
        if (hasSelect && HasContent(element))
        {
            Misplaced(
                context,
                element,
                $"The {elementName} element has both a select attribute and a sequence constructor."
            );
            ok = false;
        }

        if (!ok)
        {
            return false;
        }

        branch = new XsltSwitchBranch(test, select, hasSelect ? null : body);
        return true;
    }

    private static bool HasContent(XPathNode element)
    {
        for (var child = element.Node.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            if (
                child.Kind == XmlNodeKind.Element
                || (child.Kind == XmlNodeKind.Text && !XsltElementReader.IsWhitespace(child.StringValue))
            )
            {
                return true;
            }
        }

        return false;
    }

    private static void Misplaced(XsltCompileContext context, XPathNode element, string message) =>
        Report(context, SchematronDiagnosticCodes.ElementMisplaced, message, element, FlowCompile.MisplacedConstraint);

    private static void Report(
        XsltCompileContext context,
        DiagnosticCode code,
        string message,
        XPathNode element,
        string? constraint
    ) => FlowCompile.Report(context, code, message, element, constraint);
}
