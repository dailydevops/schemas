namespace NetEvolve.Schemas.Schematron.Loading.Inclusion;

using System;
using System.Collections.Generic;
using System.Threading;
using NetEvolve.Schemas.Schematron.Model;
using NetEvolve.Schemas.Schematron.Parsing.Core;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Embedding;
using NetEvolve.Schemas.Schematron.Xslt.Library.Exslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Modules;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Text.NameTable;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// Stage Resolve: merges every <c>include</c> and every rule-level <c>extends</c> with <c>href</c> into the schema at the position
/// of the reference, loading the documents through the shared <see cref="IModuleLoader"/> (design #137 AP-22, #202). An
/// <c>extends</c> with <c>href</c> at the top level of a schema or library is merged like an <c>include</c>, and a duplicate id in
/// such a schema is <c>SCH-ID-DUPLICATE</c> (#389).
/// </summary>
/// <remarks>
/// <para>
/// An <c>include</c> is replaced by the root element of its document: a <c>library</c> contributes its patterns, parameters,
/// variables, and foreign children at the position and its <c>rules</c>, diagnostics, and properties at the end; a <c>pattern</c>
/// or <see langword="group"/>, a <c>rule</c>, or an <c>assert</c>, <c>report</c>, or <c>p</c> takes the place of the element.
/// In a <c>schema</c> an <c>ns</c>, <c>phase</c>, <see langword="let"/>, <c>param</c>, or <c>p</c> root is spliced into the
/// list it belongs to at the position of the <c>include</c>; a <c>diagnostics</c>, <c>properties</c>, or <c>rules</c> root is
/// appended to those of the container, and a <c>title</c> root is used when the container has none (<c>ns</c> and <c>phase</c>
/// are not allowed in a <c>library</c>). An <c>extends</c>
/// with <c>href</c> names a <c>library</c> that holds exactly one abstract rule; its variables and items are copied into the
/// extending rule at the position of the <c>extends</c>, in the order the expansion by id uses. Locations keep the system
/// identifier of the module an element came from, and a relative reference is resolved against the system identifier of the
/// module that holds it. A fragment identifier selects the element with that <c>id</c> or <c>xml:id</c> in the document, which is
/// then read as the root (an <c>extends</c> with a fragment names a <c>library</c> or one abstract <c>rule</c>); no such element is
/// <c>SCH-MODULE-INVALID</c>. A library is read under the edition and query binding of the including schema.
/// </para>
/// <para>
/// Limitations: the title and paragraphs of an included library are dropped; a reference to the referencing document itself
/// (an <c>href</c> that starts with <c>#</c>) is <c>SCH-UNSUPPORTED</c>, as is an included document whose root the grammar allows at the place but no
/// stage reads (see <c>CoreParseRun.Inclusion.cs</c>); a root the grammar does not allow, a library with other than one abstract rule behind
/// <c>extends</c>, and a document that is not well formed are <c>SCH-MODULE-INVALID</c>; a cycle closed by an <c>include</c> is
/// <c>SCH-INCLUDE-CYCLE</c>, one closed by an <c>extends</c> is <c>SCH-ABSTRACT-INVALID</c>; a by-id <c>extends</c> inside a
/// library rule that is reached by <c>href</c> is looked up in the including document by the expansion stage; the
/// loads observe the token of the build; included content without
/// <c>xml:base</c> takes its own system identifier as base URI and content without <c>xml:lang</c> takes the language in effect at the
/// <c>include</c> or <c>extends</c> (the fixup of an XInclude; an explicit attribute wins). The XSLT-namespace children of included libraries are kept in the foreign children of
/// the schema at the position of the <c>include</c>; the module set of design #150 does not exist yet.
/// </para>
/// </remarks>
internal sealed class ModelResolver : IModelResolver
{
    private const string SchematronNamespace = "http://purl.oclc.org/dsdl/schematron";

    private readonly Func<SchematronSchema, XsltReferenceCondition?>? _referenceCondition;
    private readonly IXsltPackageResolver? _packageResolver;
    private readonly Func<SchematronSchema, XsltRootShadow?>? _rootShadow;
    private readonly Func<SchematronSchema, XsltLocationShadow?>? _locationShadow;

    /// <summary>Initializes a new instance of the <see cref="ModelResolver"/> class.</summary>
    /// <param name="referenceCondition">
    /// Supplies the <c>use-when</c> condition of an <c>xsl:include</c> or <c>xsl:import</c> for a schema; <see langword="null"/> keeps every reference.
    /// </param>
    /// <param name="packageResolver">The locator of the packages of <c>xsl:use-package</c>; <see langword="null"/> resolves none.</param>
    /// <param name="rootShadow">Supplies the evaluation of the shadow attributes of a module root for a schema; <see langword="null"/> reads none.</param>
    /// <param name="locationShadow">Supplies the evaluation of the shadow attributes of <c>xsl:package-location</c> for a schema; <see langword="null"/> reads none.</param>
    internal ModelResolver(
        Func<SchematronSchema, XsltReferenceCondition?>? referenceCondition = null,
        IXsltPackageResolver? packageResolver = null,
        Func<SchematronSchema, XsltRootShadow?>? rootShadow = null,
        Func<SchematronSchema, XsltLocationShadow?>? locationShadow = null
    )
    {
        _rootShadow = rootShadow;
        _referenceCondition = referenceCondition;
        _packageResolver = packageResolver;
        _locationShadow = locationShadow;
    }

    public bool TryResolve(ParsedModule root, IModuleLoader loader, IProblemSink problems, out ResolvedModel model) =>
        TryResolve(root, loader, problems, default, out model);

    /// <summary>Resolves the module with a token that the loads of every <c>include</c>, <c>extends</c>, <c>xsl:include</c>, and <c>xsl:import</c> observe.</summary>
    /// <param name="root">The parsed root module.</param>
    /// <param name="loader">The loader of the included modules.</param>
    /// <param name="problems">The sink of the problems.</param>
    /// <param name="cancellationToken">The token that cancels the loads.</param>
    /// <param name="model">The resolved model.</param>
    /// <returns><see langword="true"/> when no problem was reported.</returns>
    internal bool TryResolve(
        ParsedModule root,
        IModuleLoader loader,
        IProblemSink problems,
        CancellationToken cancellationToken,
        out ResolvedModel model
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(loader);
        ArgumentNullException.ThrowIfNull(problems);

        var schema = new ResolveRun(root.Schema, loader, problems, cancellationToken).Run();
        var modules = XsltModuleSet.Empty;
        var ok = schema is not null && TryLink(schema, loader, problems, cancellationToken, out modules);
        model = new ResolvedModel(schema ?? root.Schema, modules);
        return ok;
    }

    // The XSLT-namespace children of the schema, which include those of the included libraries, are the principal module. The tree of
    // the module is built by the content writer of the construction folder, so the linker reads the same node model as the compiler.
    private bool TryLink(
        SchematronSchema schema,
        IModuleLoader loader,
        IProblemSink problems,
        CancellationToken cancellationToken,
        out XsltModuleSet modules
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        modules = XsltModuleSet.Empty;
        if (!CoreParseRun.IsXsltBinding(schema.QueryBinding))
        {
            return true;
        }

        var declarations = new List<SchematronNode>();
        var exslt = string.Equals(schema.QueryBinding, "exslt", StringComparison.Ordinal);
        foreach (var element in schema.ForeignElements)
        {
            if (string.Equals(element.NamespaceUri, XsltInstructionRegistry.Namespace, StringComparison.Ordinal))
            {
                declarations.Add(element);
            }
            else if (exslt && ExsltFunctions.IsFunction(element))
            {
                declarations.Add(ExsltFunctions.ToXslt(element));
            }
        }

        if (declarations.Count == 0)
        {
            return true;
        }

        // The declarations are children of a schema element, which is what makes a variable or a parameter of them a global one.
        var holder = new SchematronForeignElement(schema.Location, SchematronNamespace, "schema", [], declarations);
        var names = new SpanInterningNameTable(XmlReaderLimits.Default.MaxDistinctNames);
        if (
            !LetContentTree.TryBuild(
                names,
                [holder],
                out var document,
                out var found,
                schema.BaseUri ?? schema.Location.Source
            )
        )
        {
            problems.Add(new SchematronProblem(found.Code, found.Message, schema.Location, found.Constraint));
            return false;
        }

        _ = document.TryGetNode(out var tree);
        var top = new List<XPathNode>();
        for (var child = tree.Node.FirstChild.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            top.Add(new XPathNode(child));
        }

        return new XsltModuleLinker(
            loader,
            problems,
            cancellationToken,
            _referenceCondition?.Invoke(schema),
            _packageResolver,
            schema.Namespaces,
            string.Equals(schema.QueryBinding, "xslt4", StringComparison.OrdinalIgnoreCase),
            string.Equals(schema.QueryBinding, "xslt4", StringComparison.OrdinalIgnoreCase),
            _rootShadow?.Invoke(schema),
            _locationShadow?.Invoke(schema)
        ).TryLink(top, schema.Location.Source, out modules);
    }
}
