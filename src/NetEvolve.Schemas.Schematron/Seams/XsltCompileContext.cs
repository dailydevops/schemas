namespace NetEvolve.Schemas.Schematron.Seams;

using System;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>What an XSLT instruction sees while it compiles.</summary>
internal sealed class XsltCompileContext
{
    private readonly Func<XPathNode, QueryStaticScope, XsltExecutable?>? _compileChildIn;

    internal XsltCompileContext(
        XPathNode element,
        QueryStaticScope scope,
        Func<XPathNode, XsltExecutable?> compileChild,
        IProblemSink problems,
        IQueryBinding? binding = null,
        Func<XPathNode, QueryStaticScope, XsltExecutable?>? compileChildIn = null,
        IXsltAttributeSets? attributeSets = null,
        IXsltNamespaceAliases? namespaceAliases = null,
        IXsltTemplateSignatures? templates = null,
        XsltStaticValues? statics = null,
        string owner = XsltPackageViews.Principal
    )
    {
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(compileChild);
        ArgumentNullException.ThrowIfNull(problems);

        Element = element;
        Scope = scope;
        CompileChild = compileChild;
        Problems = problems;
        Binding = binding;
        _compileChildIn = compileChildIn;
        AttributeSets = attributeSets;
        NamespaceAliases = namespaceAliases;
        Templates = templates;
        Statics = statics;
        Owner = owner;
    }

    /// <summary>
    /// Gets this context with the schema role of a child that its parent compiles itself (XSLT 4.0 section 3.12.1, #3079): such a child
    /// does not pass through the registry, so its <c>[xsl:]schema-role</c> is applied here. Under another binding than <c>xslt4</c>
    /// the context is returned as it is.
    /// </summary>
    /// <param name="element">The child element.</param>
    /// <returns>The context of the expressions of the child.</returns>
    internal XsltCompileContext InRoleOf(XPathNode element)
    {
        if (
            !string.Equals(Binding?.Name, "xslt4", StringComparison.Ordinal)
            || XsltStandardScope.SchemaRoleOf(element) is not { } role
            || string.Equals(role, Scope.SchemaRole, StringComparison.Ordinal)
        )
        {
            return this;
        }

        return new XsltCompileContext(
            Element,
            Scope.WithSchemaRole(role),
            CompileChild,
            Problems,
            Binding,
            _compileChildIn,
            AttributeSets,
            NamespaceAliases,
            Templates,
            Statics,
            Owner
        );
    }

    /// <summary>
    /// Gets the owner of the declaration that holds the element: the empty string for the principal module and the modules it includes or
    /// imports, the system identifier of the package otherwise (#2767).
    /// </summary>
    internal string Owner { get; }

    /// <summary>Gets the static parameters and variables a <c>use-when</c> condition reads (#1524), or <see langword="null"/> for none.</summary>
    internal XsltStaticValues? Statics { get; }

    internal XPathNode Element { get; }

    internal QueryStaticScope Scope { get; }

    /// <summary>Compiles a child element; <see langword="null"/> when a problem was reported.</summary>
    internal Func<XPathNode, XsltExecutable?> CompileChild { get; }

    internal IProblemSink Problems { get; }

    /// <summary>
    /// Gets the binding that compiles the expressions of an instruction, or <see langword="null"/> when the compiler gave none; an
    /// instruction with an expression needs it. Design #150 EP-12 carries it on the scope; until the scope has it, the context does.
    /// </summary>
    internal IQueryBinding? Binding { get; }

    /// <summary>Gets the namespace aliases of the stylesheet, which the literal result element applies (#35), or <see langword="null"/> when the compiler gave none.</summary>
    internal IXsltNamespaceAliases? NamespaceAliases { get; }

    /// <summary>Gets the named templates of the stylesheet, which <c>xsl:call-template</c> resolves (#15), or <see langword="null"/> when the compiler gave none.</summary>
    internal IXsltTemplateSignatures? Templates { get; }

    /// <summary>
    /// Gets the attribute sets of the stylesheet that <c>use-attribute-sets</c> names (#34), or <see langword="null"/> when the compiler
    /// gave none, which is the stylesheet without an attribute set.
    /// </summary>
    internal IXsltAttributeSets? AttributeSets { get; }

    /// <summary>
    /// Compiles a child element in a scope that the parent extended, for example with the parameters of a function or a local
    /// variable that the later siblings see; <see langword="null"/> when a problem was reported.
    /// </summary>
    /// <param name="child">The child element.</param>
    /// <param name="scope">The scope of the child.</param>
    /// <returns>The executable, or <see langword="null"/>.</returns>
    /// <exception cref="InvalidOperationException">The compiler gave no callback for a scoped child.</exception>
    internal XsltExecutable? CompileChildIn(XPathNode child, QueryStaticScope scope)
    {
        ArgumentNullException.ThrowIfNull(scope);

        return (
            _compileChildIn
            ?? throw new InvalidOperationException(
                "The compiler of the context cannot compile a child in another scope."
            )
        )(child, scope);
    }
}
