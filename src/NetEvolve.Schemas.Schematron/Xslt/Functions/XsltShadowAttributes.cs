namespace NetEvolve.Schemas.Schematron.Xslt.Functions;

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Schematron.Evaluation.Assertions;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Construction;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// Shadow attributes (XSLT 3.0 section 3.13, #1636): the attribute <c>_name</c> on an XSLT element, or <c>xsl:_name</c> on any other
/// element, is a static value template that takes the place of the attribute <c>name</c>. Each expression between curly brackets is
/// evaluated at build time over the static parameters and variables declared so far, the items are joined by one space, and the result is
/// kept in a side table of the tree, keyed by the shadow attribute node, that the attribute readers fall back to. The tree stays as parsed.
/// </summary>
/// <remarks>
/// Limitations: the expressions see the namespaces of the declaration, not the ones that a nested element declares, and the shadow
/// <c>use-attribute-sets</c> of a literal result element is not supported. The side table belongs to the tree, and a tree belongs to one
/// build, which evaluates every shadow attribute again before it reads one.
/// </remarks>
internal static class XsltShadowAttributes
{
    private static readonly ConditionalWeakTable<XmlTree, Values> Table = new();
    private static readonly int MaxLength = XmlReaderLimits.Default.MaxTextNodeLength;

    /// <summary>Reads the value of the shadow attribute <c>_name</c> of an element.</summary>
    /// <param name="element">The element; a node of another kind has no attribute.</param>
    /// <param name="local">The local name of the attribute without the underscore.</param>
    /// <param name="inXsltNamespace"><see langword="true"/> when the shadow attribute is in the XSLT namespace, as on a literal result element.</param>
    /// <param name="value">The evaluated value when the result is <see langword="true"/>.</param>
    /// <returns><see langword="true"/> when the element has the shadow attribute and its value was evaluated.</returns>
    internal static bool TryGet(XmlNode element, string local, bool inXsltNamespace, out string value)
    {
        value = string.Empty;
        if (
            element.Tree is not { } tree
            || element.Kind != XmlNodeKind.Element
            || !Table.TryGetValue(tree, out var values)
        )
        {
            return false;
        }

        var names = tree.Names;
        for (var attribute = element.FirstAttribute; !attribute.IsEmpty; attribute = attribute.NextAttribute)
        {
            var name = attribute.Name;
            var text = names.GetString(name.Local);
            if (
                text.Length == local.Length + 1
                && text[0] == '_'
                && text.EndsWith(local, StringComparison.Ordinal)
                && IsInXslt(names, name) == inXsltNamespace
                && values.TryGetValue(attribute.Index, out value!)
            )
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Reads the value of a shadow attribute node that was evaluated.</summary>
    /// <param name="attribute">The attribute node.</param>
    /// <param name="value">The evaluated value when the result is <see langword="true"/>.</param>
    /// <returns><see langword="true"/> when the attribute was evaluated as a shadow attribute.</returns>
    internal static bool TryGetValue(XmlNode attribute, out string value)
    {
        value = string.Empty;
        return attribute.Tree is { } tree
            && Table.TryGetValue(tree, out var values)
            && values.TryGetValue(attribute.Index, out value!);
    }

    /// <summary>Evaluates the shadow attributes of an element, not the ones of its descendants.</summary>
    /// <param name="element">The element.</param>
    /// <param name="binding">The binding that compiles and runs the expressions.</param>
    /// <param name="scope">The scope of the element.</param>
    /// <param name="problems">The sink that receives the problems.</param>
    /// <param name="statics">The static parameters and variables the expressions read, or <see langword="null"/> for none.</param>
    /// <returns><see langword="false"/> when a problem was reported.</returns>
    internal static bool TryApply(
        XPathNode element,
        IQueryBinding binding,
        QueryStaticScope scope,
        IProblemSink problems,
        XsltStaticValues? statics
    )
    {
        ArgumentNullException.ThrowIfNull(binding);
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(problems);

        ArgumentNullException.ThrowIfNull(element.Tree);

        var node = element.Node;
        var tree = element.Tree;
        var names = tree.Names;
        var isXslt = IsInXslt(names, node.Name);
        var ok = true;
        for (var attribute = node.FirstAttribute; !attribute.IsEmpty; attribute = attribute.NextAttribute)
        {
            var name = attribute.Name;
            var local = names.GetString(name.Local);
            if (local.Length < 2 || local[0] != '_' || IsInXslt(names, name) == isXslt)
            {
                continue;
            }

            var target = local.Substring(1);
            if (HasPlain(node, names, target, isXslt))
            {
                XsltProblems.Report(
                    problems,
                    SchematronDiagnosticCodes.AttributeInvalid,
                    $"The element has the attribute '{target}' and the shadow attribute '{local}'.",
                    element,
                    "XTSE0020"
                );
                ok = false;
            }
            else if (TryEvaluate(attribute.StringValue, element, binding, scope, problems, statics, out var value))
            {
                Table.GetOrCreateValue(tree)[attribute.Index] = value;
            }
            else
            {
                ok = false;
            }
        }

        return ok;
    }

    /// <summary>
    /// Evaluates the shadow attributes of the descendants of an element in document order. The subtree of an element whose
    /// <c>use-when</c> condition is false is skipped, and so is the subtree of one whose attributes do not evaluate.
    /// </summary>
    /// <param name="element">The element whose descendants are visited.</param>
    /// <param name="binding">The binding that compiles and runs the expressions.</param>
    /// <param name="scope">The scope of the element.</param>
    /// <param name="problems">The sink that receives the problems.</param>
    /// <param name="statics">The static parameters and variables the expressions read, or <see langword="null"/> for none.</param>
    /// <returns><see langword="false"/> when a problem was reported.</returns>
    internal static bool TryApplyDescendants(
        XPathNode element,
        IQueryBinding binding,
        QueryStaticScope scope,
        IProblemSink problems,
        XsltStaticValues? statics
    )
    {
        var root = element.Node;
        var ok = true;
        var discard = new DiscardSink();
        var node = root.FirstChild;
        while (!node.IsEmpty)
        {
            var descend = false;
            if (node.Kind == XmlNodeKind.Element)
            {
                var child = new XPathNode(node);
                var applied = TryApply(child, binding, scope, problems, statics);
                ok &= applied;

                // The condition is read again by the compile of the element, which reports its problem.
                descend =
                    applied
                    && XsltUseWhen.TryIsExcluded(child, binding, scope, discard, out var excluded, statics)
                    && !excluded;
            }

            if (descend && !node.FirstChild.IsEmpty)
            {
                node = node.FirstChild;
                continue;
            }

            while (node.NextSibling.IsEmpty)
            {
                node = node.Parent;
                if (node == root)
                {
                    return ok;
                }
            }

            node = node.NextSibling;
        }

        return ok;
    }

    private static bool IsInXslt(XmlNameTable names, XmlName name) =>
        !name.NamespaceUri.IsEmpty
        && string.Equals(
            names.GetString(name.NamespaceUri),
            XsltInstructionRegistry.Namespace,
            StringComparison.Ordinal
        );

    // The attribute that the shadow attribute replaces: unprefixed on an XSLT element, in the XSLT namespace on another element.
    private static bool HasPlain(XmlNode element, XmlNameTable names, string local, bool isXslt)
    {
        for (var attribute = element.FirstAttribute; !attribute.IsEmpty; attribute = attribute.NextAttribute)
        {
            var name = attribute.Name;
            if (
                string.Equals(names.GetString(name.Local), local, StringComparison.Ordinal)
                && IsInXslt(names, name) != isXslt
            )
            {
                return true;
            }
        }

        return false;
    }

    // A static value template (XSLT 3.0 section 3.13): the curly brackets hold expressions over the static values, {{ and }} escape them.
    private static bool TryEvaluate(
        string text,
        XPathNode element,
        IQueryBinding binding,
        QueryStaticScope scope,
        IProblemSink problems,
        XsltStaticValues? statics,
        out string value
    )
    {
        value = string.Empty;
        var staticScope = new QueryStaticScope(
            scope.Namespaces,
            statics is null ? [] : statics.Names,
            scope.BaseUri,
            scope.Edition,
            defaultElementNamespace: scope.DefaultElementNamespace,
            defaultCollation: scope.DefaultCollation,
            schemaRole: scope.SchemaRole
        );
        var builder = new StringBuilder();
        IQueryRun? run = null;
        var owned = false;
        try
        {
            for (var i = 0; i < text.Length; i++)
            {
                var c = text[i];
                if (c is not ('{' or '}'))
                {
                    _ = builder.Append(c);
                }
                else if (i + 1 < text.Length && text[i + 1] == c)
                {
                    _ = builder.Append(c);
                    i++;
                }
                else if (c == '}')
                {
                    return Fail(problems, element, "has a right curly bracket without a matching left one", "XTSE0370");
                }
                else
                {
                    var end = AttributeValueTemplate.FindEnd(text, i + 1);
                    if (end < 0)
                    {
                        return Fail(
                            problems,
                            element,
                            "has a left curly bracket without a matching right one",
                            "XTSE0350"
                        );
                    }

                    if (
                        !binding.TryCompile(
                            text.Substring(i + 1, end - i - 1),
                            QueryExpressionKind.Value,
                            staticScope,
                            out var expression,
                            out var problem
                        )
                    )
                    {
                        problems.Add(in problem);
                        return false;
                    }

                    if (run is null)
                    {
                        if (!XsltStaticValues.TryAcquire(statics, binding, out run, out owned, out var bound))
                        {
                            XsltProblems.Report(problems, bound.Code, bound.Message, element, bound.Constraint);
                            return false;
                        }
                    }

                    if (!TryAppend(run, expression, element, problems, builder))
                    {
                        return false;
                    }

                    i = end;
                }
            }
        }
        finally
        {
            if (owned)
            {
                run?.Dispose();
            }
        }

        value = builder.ToString();
        return true;
    }

    private static bool TryAppend(
        IQueryRun run,
        QueryExpression expression,
        XPathNode element,
        IProblemSink problems,
        StringBuilder builder
    )
    {
        using var text = new TextSink(MaxLength);
        using var join = new JoinSink(text, " ");
        if (run.TryEvaluate(expression, default, join) != QueryStatus.Ok)
        {
            var failed = run.GetProblem();
            XsltProblems.Report(problems, failed.Code, failed.Message, element, failed.Constraint);
            return false;
        }

        join.Complete();
        if (join.Failure is not null || text.IsTruncated)
        {
            XsltProblems.Report(
                problems,
                SchematronDiagnosticCodes.EvaluationFailed,
                join.Failure ?? "The value of a shadow attribute is longer than the limit.",
                element
            );
            return false;
        }

        _ = builder.Append(text.ToString());
        return true;
    }

    private static bool Fail(IProblemSink problems, XPathNode element, string reason, string constraint)
    {
        XsltProblems.Report(
            problems,
            SchematronDiagnosticCodes.AttributeInvalid,
            $"A shadow attribute of the element {reason}.",
            element,
            constraint
        );
        return false;
    }

    private sealed class Values : Dictionary<int, string> { }

    private sealed class DiscardSink : IProblemSink
    {
        public void Add(in SchematronProblem problem) { }
    }
}
