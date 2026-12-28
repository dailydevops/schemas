namespace NetEvolve.Schemas.Xsd.Validation.Tree;

using System;
using System.Threading;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.Xsd.Validation.Annotations;
using NetEvolve.Schemas.Xsd.Validation.Assembly;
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
    internal XsdAnnotatedResult Validate(XmlNode node, CancellationToken cancellationToken = default) =>
        Validate(node, true, cancellationToken);

    /// <summary>Validates a node and its descendants, following the schema location hints of the validator only when asked to.</summary>
    /// <param name="node">The document node, or the element that roots the subtree.</param>
    /// <param name="configuredHints"><see langword="false"/> follows no hint and asks no resolver.</param>
    /// <param name="cancellationToken">The caller's cancellation token.</param>
    /// <returns>The annotated result.</returns>
    internal XsdAnnotatedResult Validate(XmlNode node, bool configuredHints, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(node.Tree, nameof(node));
        ArgumentOutOfRangeException.ThrowIfGreaterThan((int)node.Kind, (int)XmlNodeKind.Element, nameof(node));

        var table = new AnnotationTable(_core is ValidationCore { Psvi: true });
        var issues = new TreeIssueLog();
        ValidationResult result;
        XmlDocumentTree copy;
        if (!configuredHints && _core is ValidationCore core)
        {
            result = core.ValidateTree(node, table, issues, null, out copy, cancellationToken);
        }
        else
        {
            result = _core.ValidateTree(node, table, issues, out copy, cancellationToken);
        }

        return new XsdAnnotatedResult(
            result,
            copy,
            new AnnotationSource(table, copy, _core.Assessor, (_core as ValidationCore)?.Schema),
            issues,
            _provider?.Invoke()
        );
    }
}
