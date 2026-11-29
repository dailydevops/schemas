namespace NetEvolve.Schemas.Schematron.Xslt.Functions;

using System;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// Conditional element inclusion (XSLT 2.0 section 3.12, #40): an element whose <c>use-when</c> condition is false is removed with its
/// whole subtree before it compiles. An XSLT element carries the attribute without a namespace, every other element carries
/// <c>xsl:use-when</c>.
/// </summary>
/// <remarks>
/// Limitations: the condition sees no context item and no variable, so static parameters and variables (<c>static="yes"</c>) are not
/// part of it; the functions of the static context are the ones of the binding, among them <c>system-property</c>,
/// <c>function-available</c>, <c>element-available</c>, and <c>type-available</c>.
/// </remarks>
internal static class XsltUseWhen
{
    private const string UseWhen = "use-when";

    /// <summary>Evaluates the condition of an element.</summary>
    /// <param name="element">The element.</param>
    /// <param name="binding">The binding that compiles and runs the condition.</param>
    /// <param name="scope">The scope of the element; its variables are not visible to the condition.</param>
    /// <param name="problems">The sink that receives the problem of a condition that does not compile or fails.</param>
    /// <param name="excluded"><see langword="true"/> when the element has a false condition.</param>
    /// <returns><see langword="false"/> when a problem was reported.</returns>
    internal static bool TryIsExcluded(
        XPathNode element,
        IQueryBinding binding,
        QueryStaticScope scope,
        IProblemSink problems,
        out bool excluded
    )
    {
        ArgumentNullException.ThrowIfNull(binding);
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(problems);

        excluded = false;
        if (!TryGetCondition(element, out var text))
        {
            return true;
        }

        var staticScope = new QueryStaticScope(
            scope.Namespaces,
            [],
            scope.BaseUri,
            scope.Edition,
            defaultElementNamespace: scope.DefaultElementNamespace
        );
        if (
            !binding.TryCompile(
                text.AsSpan(),
                QueryExpressionKind.Boolean,
                staticScope,
                out var expression,
                out var problem
            )
        )
        {
            problems.Add(in problem);
            return false;
        }

        using var run = binding.BeginRun(new QueryResources(DenyAllResourceResolver.Instance), default);
        if (run.TryEvaluateBoolean(expression, default, out var value) != QueryStatus.Ok)
        {
            var failed = run.GetProblem();
            XsltProblems.Report(problems, failed.Code, failed.Message, element, failed.Constraint);
            return false;
        }

        excluded = !value;
        return true;
    }

    /// <summary>Evaluates the condition of a child of the element that a context compiles.</summary>
    /// <param name="context">The compile context; without a binding no condition is evaluated.</param>
    /// <param name="child">The child.</param>
    /// <param name="excluded"><see langword="true"/> when the child has a false condition.</param>
    /// <returns><see langword="false"/> when a problem was reported.</returns>
    internal static bool TryIsExcluded(XsltCompileContext context, XPathNode child, out bool excluded)
    {
        ArgumentNullException.ThrowIfNull(context);

        excluded = false;
        return context.Binding is null
            || TryIsExcluded(child, context.Binding, context.Scope, context.Problems, out excluded);
    }

    private static bool TryGetCondition(XPathNode element, out string text)
    {
        ArgumentNullException.ThrowIfNull(element.Tree);

        text = string.Empty;
        if (element.Kind != XdmNodeKind.Element)
        {
            return false;
        }

        var names = element.Tree.Names;
        var node = element.Node;
        var isXslt =
            !node.Name.NamespaceUri.IsEmpty
            && string.Equals(
                names.GetString(node.Name.NamespaceUri),
                XsltInstructionRegistry.Namespace,
                StringComparison.Ordinal
            );
        for (var attribute = node.FirstAttribute; !attribute.IsEmpty; attribute = attribute.NextAttribute)
        {
            var name = attribute.Name;
            var inXslt =
                !name.NamespaceUri.IsEmpty
                && string.Equals(
                    names.GetString(name.NamespaceUri),
                    XsltInstructionRegistry.Namespace,
                    StringComparison.Ordinal
                );
            if (
                string.Equals(names.GetString(name.Local), UseWhen, StringComparison.Ordinal)
                && (isXslt ? name.NamespaceUri.IsEmpty : inXslt)
            )
            {
                text = attribute.StringValue;
                return true;
            }
        }

        return false;
    }
}
