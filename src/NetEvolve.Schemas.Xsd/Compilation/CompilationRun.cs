namespace NetEvolve.Schemas.Xsd.Compilation;

using System;
using System.Collections.Generic;
using System.Threading;
using NetEvolve.Schemas.Formats;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Regex.Parsing;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.Xsd;
using NetEvolve.Schemas.Xsd.Assertions.ComplexTypes;
using NetEvolve.Schemas.Xsd.Assertions.Facet;
using NetEvolve.Schemas.Xsd.ComplexTypes.Definitions;
using NetEvolve.Schemas.Xsd.Components;
using NetEvolve.Schemas.Xsd.Composition;
using NetEvolve.Schemas.Xsd.ConditionalInclusion;
using NetEvolve.Schemas.Xsd.ContentModels.Determinism;
using NetEvolve.Schemas.Xsd.ContentModels.Determinism11;
using NetEvolve.Schemas.Xsd.Contracts;
using NetEvolve.Schemas.Xsd.Derivation.Particles10;
using NetEvolve.Schemas.Xsd.Derivation.Subsumption11;
using NetEvolve.Schemas.Xsd.Derivation.Types;
using NetEvolve.Schemas.Xsd.Diagnostics;
using NetEvolve.Schemas.Xsd.Elements;
using NetEvolve.Schemas.Xsd.IdentityConstraints.DefaultNamespace;
using NetEvolve.Schemas.Xsd.IdentityConstraints.Definitions;
using NetEvolve.Schemas.Xsd.IdentityConstraints.Evaluation;
using NetEvolve.Schemas.Xsd.IdentityConstraints.References;
using NetEvolve.Schemas.Xsd.SchemaDocuments;
using NetEvolve.Schemas.Xsd.SimpleTypes.Definitions;
using NetEvolve.Schemas.Xsd.SimpleTypes.V11;
using NetEvolve.Schemas.Xsd.Substitution;
using NetEvolve.Schemas.Xsd.Validation.Assembly;
using NetEvolve.Schemas.Xsd.Validation.Core;
using NetEvolve.Schemas.Xsd.Versioning.Constructs;

/// <summary>
/// One run of the pipeline (Structures 5.1, design #146 DP-5): read the documents, compose them, build the components, resolve the
/// references, check the constraints, and compile the content models. Every phase collects its errors; the run ends with a schema
/// set only when there is none.
/// </summary>
/// <remarks>
/// <para>
/// A run is not reusable and not thread-safe; <see cref="SchemaCompiler"/> creates one per call. Components are built in the order
/// that their dependencies demand (<see cref="BuildContext"/>): simple types, attribute declarations, attribute groups, complex
/// types, then element declarations, model group definitions, notation declarations, and identity constraints, then the anonymous types of the elements.
/// Everything that is named is registered; the resolver binds the by-name references once all of it exists.
/// </para>
/// <para>
/// Limitations: the strict XSD 1.0 gate and the not-yet-supported gate of XSD 1.1 stop the run before any component is built
/// (design #146 DP-16); conditional inclusion
/// (<c>vc:</c> attributes) is not applied in this run, because it is part of the XSD 1.1 pipeline (XSD-78, #360); substitution group
/// affiliation of several heads (XSD-71), <c>openContent</c>, type alternatives, the assertion facet, and the
/// subsumption check of XSD 1.1 are not built or checked; the limit of external resources applies to each root document alone.
/// </para>
/// </remarks>
internal sealed class CompilationRun
{
    private static readonly SchemaNamespaceScope NoNamespace = new(string.Empty, false);

    private readonly XsdVersion _version;
    private readonly IResourceResolver _resolver;
    private readonly ValidationLimits _limits;
    private readonly ValidationIssueCollector _collector;
    private readonly XsdIssueReporter _reporter;
    private readonly Func<string, bool>? _isProvided;
    private readonly ComponentRegistry _registry;
    private readonly BuildContext _context;
    private readonly ComponentResolver _componentResolver;
    private readonly TypeDerivationCheck _derivation;
    private readonly IDeterminismCheck _determinism;
    private readonly ParticleRestriction? _particleRestriction;
    private readonly ContentSubsumption? _subsumption;
    private readonly List<ModelGroupDefinition> _definitions = [];
    private readonly List<RedefinitionRestriction> _restrictions = [];
    private ListenerKinds _listeners;
    private SubstitutionGroups? _substitutions;
    private readonly List<IdentityConstraintDefinition> _constraints = [];
    private readonly List<ConstraintOwner> _owners = [];
    private readonly List<PendingReference> _references = [];

    internal CompilationRun(
        XsdVersion version,
        IResourceResolver resolver,
        ValidationLimits limits,
        XsdSchemaSet? parent = null,
        Func<string, bool>? isProvided = null,
        XsdSystemXmlSchemaDeviations deviations = XsdSystemXmlSchemaDeviations.None,
        bool unboundedTemporal = false
    )
    {
        ArgumentOutOfRangeException.ThrowIfLessThan((int)version, (int)XsdVersion.V10);
        ArgumentOutOfRangeException.ThrowIfGreaterThan((int)version, (int)XsdVersion.V11);
        ArgumentNullException.ThrowIfNull(resolver);
        ArgumentNullException.ThrowIfNull(limits);

        _version = version;
        _resolver = resolver;
        _limits = limits;
        _collector = new ValidationIssueCollector(limits);
        _reporter = new XsdIssueReporter(_collector);
        _isProvided = isProvided;
        _registry = new ComponentRegistry(_reporter, parent) { UnboundedTemporal = unboundedTemporal };
        XsdBuiltInTypes.Register(_registry, version, unboundedTemporal);
        ErrorType.Register(_registry, version);
        _context = new BuildContext(version, _registry, _reporter, deviations)
        {
            PatternLimits = RegexLimits
                .Default.WithMaxPatternLength(limits.MaxPatternLength)
                .WithAnchorsInXsd((deviations & XsdSystemXmlSchemaDeviations.AcceptPatternAnchors) != 0),
        };
        _componentResolver = new ComponentResolver(version);
        var values = new ValueSpace(new DescriptorValueAssessor(version, unboundedTemporal), version);
        _derivation = new TypeDerivationCheck(version, values);
        _determinism =
            version == XsdVersion.V10
                ? new DeterminismChecker(
                    (deviations & XsdSystemXmlSchemaDeviations.AcceptSubstitutionGroupAmbiguity) != 0
                )
                : new DeterminismChecker11();
        _particleRestriction =
            version == XsdVersion.V10
                ? new ParticleRestriction(new TypeDerivationOk(version, unboundedTemporal), values)
                : null;
        _subsumption =
            version == XsdVersion.V10
                ? null
                : new ContentSubsumption(new TypeDerivationOk(version, unboundedTemporal), values, registry: _registry);
    }

    /// <summary>
    /// Gets the steps the run composes: the real implementations of the seams of the contract. The element and model group
    /// builders are bound to the namespace scope of a document, so the run creates one of each per unit; the types are listed here.
    /// </summary>
    internal IReadOnlyList<object> Steps
    {
        get
        {
            var steps = new List<object>
            {
                _componentResolver,
                _derivation,
                _determinism,
                _context.SimpleTypes,
                _context.ComplexTypes,
                _context.Attributes,
                _context.AttributeGroups,
                new ElementDeclarationBuilder(NoNamespace),
                new ModelGroupDefinitionBuilder(NoNamespace),
            };
            if (_particleRestriction is not null)
            {
                // A step of one version is composed for that version only (design #146 DP-15).
                steps.Add(_particleRestriction);
            }

            return steps;
        }
    }

    // Conditional inclusion (Structures 1.1, 4.2.2) runs on the events, so an excluded block never reaches the syntax, the loader
    // (include, import, redefine, override), the construct gate, or the compile steps; strict 1.0 passes the events through.
    private bool RejectXml11 => (_context.Deviations & XsdSystemXmlSchemaDeviations.RejectXml11SchemaDocument) != 0;

    private IXmlSink Filter(IXmlSink inner, string? baseUri, XsdIssueReporter reporter) =>
        new ConditionalInclusionSink(inner, _version, baseUri, reporter);

    /// <summary>Reads a schema document given as characters.</summary>
    /// <param name="schema">The document.</param>
    /// <param name="baseUri">The base URI, or <see langword="null"/>.</param>
    /// <returns>The parsed document.</returns>
    internal SchemaDocument Read(ReadOnlySpan<char> schema, string? baseUri) =>
        Checked(SchemaDocumentParser.Parse(schema, baseUri, _reporter, Filter, RejectXml11));

    /// <summary>Reads a schema document given as bytes.</summary>
    /// <param name="schema">The document.</param>
    /// <param name="baseUri">The base URI, or <see langword="null"/>.</param>
    /// <returns>The parsed document.</returns>
    internal SchemaDocument Read(ReadOnlySpan<byte> schema, string? baseUri) =>
        Checked(SchemaDocumentParser.Parse(schema, baseUri, _reporter, Filter, RejectXml11));

    /// <summary>Reads a schema document given as a <see cref="SchemaInput"/>.</summary>
    /// <param name="input">The input.</param>
    /// <returns>The parsed document.</returns>
    internal SchemaDocument Read(in SchemaInput input) =>
        input.IsBytes ? Read(input.Bytes, input.BaseUri) : Read(input.Chars, input.BaseUri);

    /// <summary>Loads a schema document through the resolver as <see cref="ResourceKind.SchemaDocument"/> and reads it.</summary>
    /// <param name="input">The input with a location.</param>
    /// <param name="cancellationToken">The token passed to the resolver.</param>
    /// <returns>The parsed document; without a root when the load failed or the target namespace is not the named one.</returns>
    internal SchemaDocument ReadLocation(in SchemaInput input, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var reference = input.Location!;
        var where = new DocumentLocation(reference, 0, 0);
        var loader = new ResourceLoader(_resolver, _limits) { PassMissingBaseToResolver = true };
        var result = loader.Load(
            ResourceKind.SchemaDocument,
            reference,
            null,
            cancellationToken,
            namespaceUri: input.NamespaceName
        );
        if (result.Status != ResourceLoadStatus.Loaded)
        {
            _reporter.Add(
                new ValidationIssue(
                    result.Code,
                    IssueSeverity.Error,
                    result.Message,
                    where,
                    XsdRuleLookup.Find(XsdRuleCodes.SchemaReference).Id
                )
            );
            return new SchemaDocument(null, null, null, false);
        }

        var document = Read(result.Content.Span, result.SystemId ?? reference);
        if (
            input.NamespaceName is { } expected
            && document.Root is { } root
            && !string.Equals(root.FindAttribute("targetNamespace") ?? string.Empty, expected, StringComparison.Ordinal)
        )
        {
            _reporter.Report(
                XsdRuleCodes.SchemaReference,
                where,
                $"The target namespace of the schema document '{reference}' is not '{expected}'."
            );
            return new SchemaDocument(document.BaseUri, null, null, false);
        }

        return document;
    }

    /// <summary>Runs every phase after reading.</summary>
    /// <param name="documents">The parsed root documents.</param>
    /// <param name="cancellationToken">The token to cancel the run.</param>
    /// <returns>The outcome.</returns>
    internal SchemaCompilation Execute(IReadOnlyList<SchemaDocument> documents, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(documents);

        var units = Compose(documents, cancellationToken);
        Prepare(units);
        if (!HasGateErrors(units))
        {
            Build(units, cancellationToken);
            NumberAnonymousTypes();
            _listeners = ScanListeners(units);
            cancellationToken.ThrowIfCancellationRequested();
            Resolve();
            _substitutions = CompileChecks.Run(
                _context,
                _derivation,
                _particleRestriction,
                _definitions,
                _restrictions,
                _version,
                _reporter,
                _subsumption
            );
        }

        cancellationToken.ThrowIfCancellationRequested();
        return Finish();
    }

    private SchemaDocument Checked(SchemaDocument document)
    {
        if (document.Root is null && document.ReadError is not null)
        {
            _reporter.Report(
                XsdRuleCodes.SchemaReference,
                new DocumentLocation(
                    document.BaseUri,
                    document.ReadError.Position.Line,
                    document.ReadError.Position.Column,
                    document.ReadError.Position.CharOffset
                ),
                $"The schema document '{document.BaseUri ?? "(unnamed)"}' could not be read: {document.ReadError.Message}."
            );
        }

        return document;
    }

    // Include, import, redefine, and override of every root document; a document that two roots reach is one unit.
    private List<UnitScope> Compose(IReadOnlyList<SchemaDocument> documents, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var units = new List<UnitScope>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var imports = new ImportScope();
        // Deviation from the standard (AcceptReferenceToNamespaceNotImported): System.Xml.Schema does not restrict the namespaces of a document.
        var restrictImports =
            (_context.Deviations & XsdSystemXmlSchemaDeviations.AcceptReferenceToNamespaceNotImported) == 0;
        _componentResolver.Imports = restrictImports ? imports : null;
        _componentResolver.AcceptProhibitedAbsentElement =
            (_context.Deviations & XsdSystemXmlSchemaDeviations.AcceptProhibitedReferenceToAbsentElement) != 0;
        _context.Imports = restrictImports ? imports : null;
        foreach (var document in documents)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (document.Root is null)
            {
                continue;
            }

            var set = new SchemaDocumentLoader(
                _resolver,
                _limits,
                _collector,
                _isProvided,
                Filter,
                _version,
                (_context.Deviations & XsdSystemXmlSchemaDeviations.AcceptUnreadableSchemaLocation) != 0,
                (_context.Deviations & XsdSystemXmlSchemaDeviations.AcceptMalformedImportedSchemaDocument) != 0,
                RejectXml11,
                (_context.Deviations & XsdSystemXmlSchemaDeviations.AcceptCircularRedefinition) != 0
            ).Load(document, cancellationToken);
            // XSD 1.1 (Structures 3.17.6.2, clause 4.2) knows no namespace besides the own, the imported, and the schema ones.
            if (documents.Count > 1 && _version == XsdVersion.V10)
            {
                imports.AllowEverywhere(set.Units[0].EffectiveNamespace);
            }

            _restrictions.AddRange(set.Restrictions);
            foreach (var unit in set.Units)
            {
                var uri = unit.Document.BaseUri;
                imports.Declare(uri, unit.EffectiveNamespace);
                foreach (var included in unit.Included)
                {
                    imports.Include(uri, included.Document.BaseUri);
                }

                foreach (var imported in unit.Imports)
                {
                    imports.Allow(uri, imported);
                }

                if (
                    uri is null
                    || seen.Add(
                        $"{uri}\u0000{unit.EffectiveNamespace}{(unit.Overrides is null ? string.Empty : $"\u0001{unit.Overrides.Key}")}"
                    )
                )
                {
                    units.Add(new UnitScope(unit, _version, _registry.UnboundedTemporal));
                }
            }
        }

        return units;
    }

    // Each document is prepared once, also when several units share it.
    private void Prepare(List<UnitScope> units)
    {
        var prepared = new HashSet<SchemaDocument>();
        foreach (var unit in units)
        {
            if (prepared.Add(unit.Unit.Document))
            {
                DocumentPreparation.Prepare(unit.Unit.Document.Root!, _version, _reporter);
            }
        }
    }

    // Strict 1.0 mode rejects every 1.1 construct of every document, and the default version every one that is not supported yet;
    // nothing is built after that (design #146 DP-16).
    private bool HasGateErrors(List<UnitScope> units)
    {
        var gate = new ValidationIssueCollector(_limits);
        var reporter = new XsdIssueReporter(gate);
        var checkedDocuments = new HashSet<SchemaDocument>();
        foreach (var unit in units)
        {
            if (checkedDocuments.Add(unit.Unit.Document))
            {
                Strict10Constructs.Check(unit.Unit.Document.Root!, _version, reporter);
                Strict10Constructs.CheckLanguages(unit.Unit.Document, _version, reporter);
                Xsd11ConstructGate.Check(unit.Unit.Document.Root!, _version, reporter);
            }
        }

        var issues = gate.ToResult().Issues;
        foreach (var issue in issues)
        {
            _collector.Add(issue);
        }

        return issues.Count > 0;
    }

    // The listeners that the schema documents demand (design #146 DP-12); a document that several units share is scanned once.
    private static ListenerKinds ScanListeners(List<UnitScope> units)
    {
        var kinds = ListenerKinds.None;
        var scanned = new HashSet<SchemaDocument>();
        foreach (var unit in units)
        {
            if (scanned.Add(unit.Unit.Document))
            {
                kinds |= ListenerDemand.Scan(unit.Unit.Document.Root!);
            }
        }

        return kinds;
    }

    private void Build(List<UnitScope> units, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        _context.Index(units);
        BuildDefinitions("simpleType", cancellationToken);
        BuildDefinitions("attribute", cancellationToken);
        BuildDefinitions("attributeGroup", cancellationToken);
        foreach (var group in _context.BuiltAttributeGroups)
        {
            group.Resolve(_registry, _reporter, _version);
        }

        BuildDefinitions("complexType", cancellationToken);
        foreach (var unit in units)
        {
            cancellationToken.ThrowIfCancellationRequested();
            BuildDeclarations(unit);
        }

        while (_context.PendingElements.Count > 0 || _context.PendingAlternatives.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (_context.PendingElements.Count > 0)
            {
                var pending = _context.PendingElements.Dequeue();
                pending.Key.BindInlineType(
                    BuildAnonymous((SchemaSyntaxNode)pending.Key.InlineTypeSyntax!, pending.Value)
                );
            }
            else
            {
                var pending = _context.PendingAlternatives.Dequeue();
                pending.Key.BindInlineType(
                    BuildAnonymous((SchemaSyntaxNode)pending.Key.InlineTypeSyntax!, pending.Value)
                );
            }
        }
    }

    private IXsdComponent BuildAnonymous(SchemaSyntaxNode syntax, UnitScope unit) =>
        SyntaxValues.IsSchemaElement(syntax, "complexType")
            ? _context.ComplexTypes.BuildAnonymous(syntax, unit)
            : _context.SimpleTypes.BuildAnonymous(syntax, unit);

    private void BuildDefinitions(string localName, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        foreach (var definition in _context.Definitions)
        {
            if (!string.Equals(definition.Node.Name.LocalName, localName, StringComparison.Ordinal))
            {
                continue;
            }

            cancellationToken.ThrowIfCancellationRequested();
            switch (localName)
            {
                case "attribute":
                    _ = _context.Attributes.Ensure(definition);
                    break;
                case "attributeGroup":
                    _ = _context.AttributeGroups.Ensure(definition);
                    break;
                default:
                    _ = _context.EnsureType(definition);
                    break;
            }
        }
    }

    // The element declarations and model group definitions of a unit, and the identity constraints below its elements.
    private void BuildDeclarations(UnitScope unit)
    {
        for (var i = 0; i < unit.Unit.Components.Count; i++)
        {
            var node = unit.Unit.Components[i];
            switch (node.Name.LocalName)
            {
                case "element":
                    _context.ComplexTypes.Scan(
                        (ElementDeclaration)unit.Elements.Build(node, _registry, _reporter),
                        unit
                    );
                    break;
                case "group":
                    var definition = (ModelGroupDefinition)unit.Groups.Build(node, _registry, _reporter);
                    _definitions.Add(definition);
                    _context.ComplexTypes.Scan(definition.ModelGroup, unit);
                    break;
                case "notation":
                    _ = unit.Notations.Build(node, _registry, _reporter);
                    break;
                default:
                    break;
            }

            AddConstraints(node, unit);
        }
    }

    private void AddConstraints(SchemaSyntaxNode node, UnitScope unit)
    {
        for (var i = 0; i < node.ChildCount; i++)
        {
            var child = node.GetChildNode(i);
            if (
                SyntaxValues.IsSchemaElement(node, "element")
                && (
                    SyntaxValues.IsSchemaElement(child, "key")
                    || SyntaxValues.IsSchemaElement(child, "unique")
                    || SyntaxValues.IsSchemaElement(child, "keyref")
                )
            )
            {
                if (_version == XsdVersion.V11 && child.FindAttribute("ref") is not null)
                {
                    // The reuse of a constraint (XSD 1.1): resolved after the registry holds every named constraint.
                    if (IdentityConstraintReference.Create(child, unit.Scope, _version, _reporter) is { } reference)
                    {
                        _references.Add(new PendingReference(reference, node.Location, unit, node));
                    }

                    continue;
                }

                XPathDefaultNamespace.Apply(child, unit.Scope, _version);
                // The document parser reported an empty name (a name is an NCName); the factory of the definition expects a non-empty one.
                var constraint = child.FindAttribute("name") is { Length: 0 }
                    ? null
                    : IdentityConstraintDefinition.Create(child, unit.Scope, _registry, _reporter);
                if (constraint is not null)
                {
                    _constraints.Add(constraint);
                    ElementDeclarationBuilder.DeclarationOf(node)?.AddIdentityConstraint(constraint);
                    _owners.Add(new ConstraintOwner(node.Location, unit, constraint));
                }
            }
            else
            {
                AddConstraints(child, unit);
            }
        }
    }

    // One sequence per schema document in start-tag order (line, then column); a chameleon document included twice keeps build order.
    private void NumberAnonymousTypes()
    {
        var counters = new Dictionary<string, int>(StringComparer.Ordinal);
        var ordered = new List<(IXsdComponent Type, int Index)>(_context.AnonymousTypes.Count);
        for (var i = 0; i < _context.AnonymousTypes.Count; i++)
        {
            ordered.Add((_context.AnonymousTypes[i], i));
        }

        ordered.Sort(
            static (x, y) =>
            {
                var byLine = x.Type.Location.Line.CompareTo(y.Type.Location.Line);
                if (byLine != 0)
                {
                    return byLine;
                }

                var byColumn = x.Type.Location.Column.CompareTo(y.Type.Location.Column);
                return byColumn != 0 ? byColumn : x.Index.CompareTo(y.Index);
            }
        );

        foreach (var (type, _) in ordered)
        {
            var source = type.Location.Source ?? string.Empty;
            _ = counters.TryGetValue(source, out var count);
            counters[source] = ++count;
            switch (type)
            {
                case ComplexTypeDefinition complex:
                    complex.AnonymousOrdinal = count;
                    break;
                case SimpleTypeDefinition simple:
                    simple.AnonymousOrdinal = count;
                    break;
            }
        }
    }

    private void Resolve()
    {
        _componentResolver.Resolve(_registry, _reporter);
        foreach (var component in _context.Anonymous)
        {
            for (var i = 0; i < component.ReferenceCount; i++)
            {
                var reference = component.GetReference(i);
                if (_componentResolver.IsProhibitedAbsent(_registry, in reference))
                {
                    continue;
                }

                if (_componentResolver.TryResolve(_registry, in reference, _reporter, out var target))
                {
                    component.Bind(i, target!);
                }
            }
        }

        foreach (var constraint in _constraints)
        {
            constraint.ResolveRefer(_registry, _reporter, _componentResolver.Imports);
        }

        // A reference shares the constraint it names, whose own refer was resolved above, so the element that reuses it owns it too.
        foreach (var pending in _references)
        {
            if (pending.Reference.Resolve(_registry, _reporter) && pending.Reference.Target is { } target)
            {
                ElementDeclarationBuilder.DeclarationOf(pending.Element)?.AddIdentityConstraint(target);
                _owners.Add(new ConstraintOwner(pending.Location, pending.Unit, target));
            }
        }
    }

    // The set is frozen, the content models are compiled for it, and the unique particle attribution of each is checked.
    private SchemaCompilation Finish()
    {
        var set = _registry.Freeze(_version);
        var model = ValidationModel.Build(set, _registry.Components, _reporter, _substitutions);
        Func<int, XPathQName> nameOf = model.NameOf;
        foreach (var type in _context.BuiltComplexTypes)
        {
            if (model.GetProgram(type) is { Automaton: { } automaton } program)
            {
                _ = _determinism.Check(automaton, program.Terms, nameOf, _reporter, type.Location);
            }
        }

        var result = _collector.ToResult();
        return result.IsValid
            ? new SchemaCompilation(
                set,
                model,
                result,
                ConstraintsOfElements(),
                _listeners,
                _registry.Components,
                _context.ComplexTypeAssertions.Count == 0
                    ? null
                    : new ComplexTypeAssertions(_context.ComplexTypeAssertions),
                _context.SimpleTypeAssertions.Count == 0 ? null : new FacetAssertions(_context.SimpleTypeAssertions),
                _context.FoundElements.Exists(static e => e.TypeTable is not null),
                _substitutions
            )
            : new SchemaCompilation(null, null, result);
    }

    // An element declaration owns the constraints that are children of the element syntax it was read from: same document position
    // and same unit, which keeps the two copies of a chameleon included document apart.
    private Dictionary<ElementDeclaration, IReadOnlyList<IdentityConstraintDefinition>> ConstraintsOfElements()
    {
        var owned = new Dictionary<ElementDeclaration, IReadOnlyList<IdentityConstraintDefinition>>();
        foreach (var element in _context.FoundElements)
        {
            if (!_context.ElementUnits.TryGetValue(element, out var unit))
            {
                continue;
            }

            List<IdentityConstraintDefinition>? constraints = null;
            foreach (var owner in _owners)
            {
                if (owner.Unit == unit && owner.Location == element.Location)
                {
                    (constraints ??= []).Add(owner.Constraint);
                }
            }

            if (constraints is not null)
            {
                owned[element] = constraints;
            }
        }

        return owned;
    }

    private readonly struct PendingReference
    {
        internal PendingReference(
            IdentityConstraintReference reference,
            DocumentLocation location,
            UnitScope unit,
            SchemaSyntaxNode element
        )
        {
            Reference = reference;
            Location = location;
            Unit = unit;
            Element = element;
        }

        internal IdentityConstraintReference Reference { get; }

        internal DocumentLocation Location { get; }

        internal UnitScope Unit { get; }

        internal SchemaSyntaxNode Element { get; }
    }

    private readonly struct ConstraintOwner
    {
        internal ConstraintOwner(DocumentLocation location, UnitScope unit, IdentityConstraintDefinition constraint)
        {
            ArgumentNullException.ThrowIfNull(unit);
            ArgumentNullException.ThrowIfNull(constraint);

            Location = location;
            Unit = unit;
            Constraint = constraint;
        }

        internal DocumentLocation Location { get; }

        internal UnitScope Unit { get; }

        internal IdentityConstraintDefinition Constraint { get; }
    }
}
