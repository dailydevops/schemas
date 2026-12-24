namespace NetEvolve.Schemas.Schematron.Xslt.Functions;

using System;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// Conditional element inclusion (XSLT 2.0 section 3.12, #40): an element whose <c>use-when</c> condition is false is removed with its
/// whole subtree before it compiles. An XSLT element carries the attribute without a namespace, every other element carries
/// <c>xsl:use-when</c>.
/// </summary>
/// <remarks>
/// The condition sees no context item and no variable but the static parameters and variables (<c>static="yes"</c>, #1524) declared
/// before it; the functions of the static context are the ones of the binding, among them <c>system-property</c>,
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
    /// <param name="statics">The static parameters and variables the condition reads, or <see langword="null"/> for none.</param>
    /// <returns><see langword="false"/> when a problem was reported.</returns>
    internal static bool TryIsExcluded(
        XPathNode element,
        IQueryBinding binding,
        QueryStaticScope scope,
        IProblemSink problems,
        out bool excluded,
        XsltStaticValues? statics = null
    )
    {
        ArgumentNullException.ThrowIfNull(binding);
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(problems);

        excluded = false;
        if (IsNote(element, binding))
        {
            // xsl:note is documentation that is ignored wherever it stands (XSLT 4.0 draft, #2888); under xslt4 it is dropped
            // with its subtree here, so every site that skips an excluded element skips the note too.
            excluded = true;
            return true;
        }

        if (!TryGetStandardAttribute(element, UseWhen, out var text))
        {
            return true;
        }

        var staticScope = new QueryStaticScope(
            scope.Namespaces,
            statics is null ? [] : statics.Names,
            scope.BaseUri,
            scope.Edition,
            defaultElementNamespace: scope.DefaultElementNamespace,
            defaultCollation: scope.DefaultCollation,
            schemaRole: scope.SchemaRole
        );
        if (!binding.TryCompile(text, QueryExpressionKind.Boolean, staticScope, out var expression, out var problem))
        {
            problems.Add(in problem);
            return false;
        }

        if (!XsltStaticValues.TryAcquire(statics, binding, out var run, out var owned, out var bound))
        {
            XsltProblems.Report(problems, bound.Code, bound.Message, element, bound.Constraint);
            return false;
        }

        try
        {
            if (run.TryEvaluateBoolean(expression, default, out var value) != QueryStatus.Ok)
            {
                var failed = run.GetProblem();
                XsltProblems.Report(problems, failed.Code, failed.Message, element, failed.Constraint);
                return false;
            }

            excluded = !value;
            return true;
        }
        finally
        {
            if (owned)
            {
                run.Dispose();
            }
        }
    }

    /// <summary>Tells whether an element is an <c>xsl:note</c> under the <c>xslt4</c> binding.</summary>
    /// <param name="element">The element.</param>
    /// <param name="binding">The binding, or <see langword="null"/> for none.</param>
    /// <returns><see langword="true"/> for a note that the binding ignores.</returns>
    internal static bool IsNote(XPathNode element, IQueryBinding? binding) =>
        binding is not null
        && element.Kind == XdmNodeKind.Element
        && string.Equals(binding.Name, "xslt4", StringComparison.Ordinal)
        && XsltElementReader.IsXslt(element.Node, "note");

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
            || TryIsExcluded(child, context.Binding, context.Scope, context.Problems, out excluded, context.Statics);
    }

    /// <summary>Reads a standard attribute: unprefixed on an XSLT element, in the XSLT namespace on any other element.</summary>
    /// <param name="element">The element; a node of another kind has no attribute.</param>
    /// <param name="localName">The local name of the attribute.</param>
    /// <param name="text">The value when the result is <see langword="true"/>.</param>
    /// <returns><see langword="true"/> when the element has the attribute.</returns>
    internal static bool TryGetStandardAttribute(XPathNode element, string localName, out string text)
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
                string.Equals(names.GetString(name.Local), localName, StringComparison.Ordinal)
                && (isXslt ? name.NamespaceUri.IsEmpty : inXslt)
            )
            {
                text = attribute.StringValue;
                return true;
            }
        }

        return XsltShadowAttributes.TryGet(node, localName, !isXslt, out text);
    }
}
