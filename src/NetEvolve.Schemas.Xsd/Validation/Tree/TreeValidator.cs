namespace NetEvolve.Schemas.Xsd.Validation.Tree;

using System;
using System.Threading;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.Xsd.Contracts;
using NetEvolve.Schemas.Xsd.Validation.Annotations;
using NetEvolve.Schemas.Xsd.Validation.Assembly;
using NetEvolve.Schemas.Xsd.XPathSchema;
using ValidationResult = NetEvolve.Schemas.ValidationResult;

/// <summary>Validates a document or an element subtree of the document model and returns the annotated result (XSD-79, #361).</summary>
internal sealed class TreeValidator
{
    private readonly IValidationCore _core;
    private readonly Func<IXPathSchemaProvider?>? _provider;

    internal TreeValidator(IValidationCore core, Func<IXPathSchemaProvider?>? provider = null)
    {
        ArgumentNullException.ThrowIfNull(core);

        _core = core;
        _provider = provider;
    }

    /// <summary>Validates a node and its descendants.</summary>
    /// <param name="node">The document node, or the element that roots the subtree.</param>
    /// <param name="cancellationToken">The caller's cancellation token.</param>
    /// <returns>The annotated result.</returns>
    internal XsdAnnotatedResult Validate(XmlNode node, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(node.Tree, nameof(node));
        ArgumentOutOfRangeException.ThrowIfGreaterThan((int)node.Kind, (int)XmlNodeKind.Element, nameof(node));

        var table = new AnnotationTable(_core is ValidationCore { Psvi: true });
        var issues = new TreeIssueLog();
        var result = _core.ValidateTree(node, table, issues, out var copy, cancellationToken);

        return Annotated(result, copy, table, issues);
    }

    /// <summary>Validates a loaded document or an element, whose load options decide about hints and lax assessment instead of the builder.</summary>
    /// <param name="node">The document node, or the element that roots the subtree.</param>
    /// <param name="hintResolver">The resolver of the schema location hints; <see langword="null"/> follows no hint and asks no resolver.</param>
    /// <param name="laxRoot">Whether a root element without a declaration is accepted.</param>
    /// <param name="rootType">The type that the document element is validated against instead of a declaration, or <see langword="null"/> for none.</param>
    /// <param name="cancellationToken">The caller's cancellation token.</param>
    /// <param name="detachElement">Whether the copy of an element node is a fragment whose root is the parentless element.</param>
    /// <returns>The annotated result.</returns>
    internal XsdAnnotatedResult ValidateLoaded(
        XmlNode node,
        IResourceResolver? hintResolver,
        bool laxRoot,
        IXsdComponent? rootType,
        CancellationToken cancellationToken,
        bool detachElement = false
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(node.Tree, nameof(node));

        // The one core of a built validator; only a ValidationCore reaches the XPath document validator.
        var core = (ValidationCore)_core;
        var table = new AnnotationTable(core.Psvi);
        var issues = new TreeIssueLog();
        var result = core.ValidateLoadedTree(
            node,
            table,
            issues,
            hintResolver,
            laxRoot,
            rootType,
            out var copy,
            cancellationToken,
            detachElement
        );

        return Annotated(result, copy, table, issues);
    }

    private XsdAnnotatedResult Annotated(
        ValidationResult result,
        XmlDocumentTree copy,
        AnnotationTable table,
        TreeIssueLog issues
    )
    {
        var provider = _provider?.Invoke();
        return new(
            result,
            copy,
            new AnnotationSource(table, copy, _core.Assessor, (_core as ValidationCore)?.Schema)
            {
                UserTypes = provider as XsdXPathSchemaProvider,
            },
            issues,
            provider
        );
    }
}
