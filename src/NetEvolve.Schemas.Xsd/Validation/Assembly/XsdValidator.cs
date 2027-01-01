namespace NetEvolve.Schemas.Xsd.Validation.Assembly;

using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Formats;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.Xsd.Validation.Tree;
using NetEvolve.Schemas.Xsd.XPathSchema;
using ValidationResult = NetEvolve.Schemas.ValidationResult;

/// <summary>The immutable, thread-safe XSD validator: every input kind of the base class ends in the one core.</summary>
/// <remarks>
/// The asynchronous stream overload is validated incrementally in chunks (#2403); the synchronous one is buffered completely before the core runs (see <see cref="SchemaValidatorBase"/>). The limitations of
/// tree validation are those of <see cref="IXsdValidator.ValidateTree(XmlTree, CancellationToken)"/>.
/// </remarks>
internal sealed class XsdValidator : SchemaValidatorBase, IXsdValidator
{
    private readonly IValidationCore _core;
    private readonly TreeValidator _tree;
    private IXPathSchemaProvider? _xpathProvider;
    private IXPathDocumentValidator? _xpathDocumentValidator;

    internal XsdValidator(
        IValidationCore core,
        XsdVersion version,
        ValidationLimits limits,
        IResourceResolver resolver,
        ValidatorRecipe? recipe = null
    )
        : base(limits, resolver)
    {
        ArgumentNullException.ThrowIfNull(core);

        _core = core;
        Recipe = recipe;
        _tree = new TreeValidator(core, () => core is ValidationCore ? XPathSchemaProvider : null);
        Version = version;
    }

    /// <inheritdoc />
    public XsdVersion Version { get; }

    /// <summary>Gets what the validator was built from, <see langword="null"/> for a validator that a test double built.</summary>
    internal ValidatorRecipe? Recipe { get; }

    /// <summary>Gets the limits of the validator.</summary>
    internal ValidationLimits ValidatorLimits => Limits;

    /// <summary>Gets the resolver of the validator.</summary>
    internal IResourceResolver ValidatorResolver => Resolver;

    /// <summary>Gets the tree validator of the one core.</summary>
    internal TreeValidator Tree => _tree;

    /// <summary>Gets the compiled schema of the validator, <see langword="null"/> for a core that is no <see cref="ValidationCore"/>.</summary>
    internal Components.XsdSchemaSet? Schema => (_core as ValidationCore)?.Schema;

    /// <summary>Gets the simple types of the schema as an XPath schema provider; one instance is shared by every caller.</summary>
    internal IXPathSchemaProvider XPathSchemaProvider =>
        _xpathProvider
        ?? Interlocked.CompareExchange(
            ref _xpathProvider,
            new XsdXPathSchemaProvider(((ValidationCore)_core).Schema, _core.Assessor, _tree),
            null
        )
        ?? _xpathProvider;

    /// <summary>Gets this validator as the validator of the documents that an XPath evaluation loads.</summary>
    /// <remarks>One instance is shared by every caller, so that a host that asks for it twice hands the same validator to the compilation and the evaluation of a query.</remarks>
    internal IXPathDocumentValidator XPathDocumentValidator =>
        _xpathDocumentValidator
        ?? Interlocked.CompareExchange(
            ref _xpathDocumentValidator,
            new XsdDocumentValidator(_tree, ((ValidationCore)_core).Schema, this),
            null
        )
        ?? _xpathDocumentValidator;

    /// <inheritdoc />
    public XsdAnnotatedResult ValidateTree(XmlTree document, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(document);

        return _tree.Validate(document.Document, cancellationToken);
    }

    /// <inheritdoc />
    public XsdAnnotatedResult ValidateTree(
        XmlTree document,
        XmlNode element,
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(element.Tree, nameof(element));
        ArgumentOutOfRangeException.ThrowIfNotEqual(element.Tree.TreeId, document.TreeId, nameof(element));
        ArgumentOutOfRangeException.ThrowIfNotEqual((int)element.Kind, (int)XmlNodeKind.Element, nameof(element));

        return _tree.Validate(element, cancellationToken);
    }

    /// <inheritdoc />
    protected override ValueTask<ValidationResult> ValidateStreamAsync(
        Stream stream,
        string? systemId,
        CancellationToken cancellationToken
    ) =>
        _core is ValidationCore incremental
            ? incremental.ValidateAsync(stream, systemId, cancellationToken)
            : base.ValidateStreamAsync(stream, systemId, cancellationToken);

    /// <inheritdoc />
    protected override ValidationResult ValidateCore(in DocumentSource source, CancellationToken cancellationToken) =>
        _core.Validate(in source, cancellationToken);
}
