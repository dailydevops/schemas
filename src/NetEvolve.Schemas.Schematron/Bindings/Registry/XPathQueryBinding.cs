namespace NetEvolve.Schemas.Schematron.Bindings.Registry;

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using NetEvolve.Schemas.Resources.Default;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Types;

/// <summary>
/// The binding for the XPath 2.0 contract, shared by the names <c>xpath2</c> and <c>xslt2</c>, and, with a later language version, <c>xpath3</c>, <c>xpath31</c>, <c>xslt3</c> (XPath 3.1, #3097), <c>xpath4</c>, and <c>xslt4</c> (design #137 AP-25). The
/// names <c>xslt</c>, <c>xslt1</c>, and <c>xpath</c> use the same implementation with XPath 1.0 compatibility mode on (SCH-16, #310).
/// The host of <c>xslt3</c> also sets <c>XPathHostRequirements.Xslt30Host</c>, so the
/// <c>format-number</c> function of an XPath 2.0 context follows Functions and Operators 3.1 and reads the exponent separator (AP-25 amendment, #836).
/// The names <c>xpath4</c> and <c>xslt4</c> are based on the XPath 4.0 draft, which is not a W3C Recommendation, in the state of the pinned qt4cg/qtspecs commit <c>f0c99407</c> (#50).
/// </summary>
/// <remarks>
/// <para>
/// Compilation goes through the public API of the XPath package (XP-19, #297). The static context holds the namespaces and the
/// variables of the scope; a variable is found by its slot, because <see cref="QueryStaticScope.VariableNames"/> may hold a name
/// twice and the last entry wins (<see cref="SlotReferences"/>). A static error is <see cref="SchematronDiagnosticCodes.VariableUndefined"/>
/// for an undeclared variable (XPST0008) and <see cref="SchematronDiagnosticCodes.ExpressionInvalid"/> otherwise; the XPath code is the
/// constraint.
/// </para>
/// <para>
/// Limitations: the seam does not hand the binding the location of the construct that holds the expression, so a problem is located by
/// the base URI of the scope and by the line and column within the expression text (the convention of the pattern matcher), and the
/// location of a dynamic problem has no line and column. The run starts with the decimal formats that the schema declares (#882), or with the empty set. The stylesheet functions are host functions of a derived binding (<see cref="WithFunctions"/>). Without
/// an extension the binding has the functions of XPath 2.0 only.
/// </para>
/// </remarks>
internal sealed class XPathQueryBinding : IFunctionHostBinding, ICollationBinding, IStaticContextBinding
{
    // The public code type, not the internal table of the XPath package, which the seam rule keeps out of reach.
    private static readonly XPathErrorCode UndeclaredVariable = new("XPST0008");

    private readonly bool _xpath10Compatibility;
    private readonly XPathVersion? _version;
    private readonly IXPathSchemaProvider? _schemaProvider;
    private readonly IReadOnlyDictionary<string, IXPathSchemaProvider>? _schemaRoles;
    private readonly IXPathNamedItemTypes? _namedItemTypes;
    private readonly StaticContextExtension? _extension;
    private readonly IReadOnlyList<XPathHostFunction>? _functions;
    private readonly ConditionalWeakTable<QueryStaticScope, XPathStaticContext> _byScope = new();
    private readonly ConditionalWeakTable<object, SharedContexts> _shared = new();

    /// <summary>Initializes a new instance of the <see cref="XPathQueryBinding"/> class.</summary>
    /// <param name="name">The canonical lower-case name.</param>
    /// <param name="allowsXsltInstructions">Whether XSLT instructions are allowed; <see langword="false"/> for the <c>xpath</c> family.</param>
    /// <param name="xpath10Compatibility">Whether XPath 1.0 compatibility mode is on.</param>
    /// <param name="extension">Adds the host functions to every static context, or <see langword="null"/> for none.</param>
    /// <param name="functions">The host functions of one schema (the stylesheet functions), or <see langword="null"/> for none.</param>
    /// <param name="version">The language version of every expression, or <see langword="null"/> for the XPath 2.0 contract.</param>
    /// <param name="schemaProvider">The simple types that <c>xsl:import-schema</c> imported, or <see langword="null"/> for the built-in types only.</param>
    /// <param name="namedItemTypes">The named item types that <c>xsl:item-type</c> declared, or <see langword="null"/> for none.</param>
    /// <param name="schemaRoles">The simple types of the schemas that <c>xsl:import-schema</c> imported for a schema role, or <see langword="null"/> for none.</param>
    internal XPathQueryBinding(
        string name,
        bool allowsXsltInstructions,
        bool xpath10Compatibility = false,
        StaticContextExtension? extension = null,
        IReadOnlyList<XPathHostFunction>? functions = null,
        XPathVersion? version = null,
        IXPathSchemaProvider? schemaProvider = null,
        IXPathNamedItemTypes? namedItemTypes = null,
        IReadOnlyDictionary<string, IXPathSchemaProvider>? schemaRoles = null
    )
    {
        ArgumentNullException.ThrowIfNull(name);

        Name = name;
        AllowsXsltInstructions = allowsXsltInstructions;
        _xpath10Compatibility = xpath10Compatibility;
        _extension = extension;
        _functions = functions;
        _version = version;
        _schemaProvider = schemaProvider;
        _namedItemTypes = namedItemTypes;
        _schemaRoles = schemaRoles;
    }

    /// <summary>
    /// Adds the host functions of a composition to the static context of an expression. The layering rule keeps the XSLT library out of
    /// reach of a binding, so the composition (<c>Pipeline</c>) hands the functions in.
    /// </summary>
    /// <param name="binding">The binding that compiles.</param>
    /// <param name="statics">The static context of the scope.</param>
    /// <param name="activeHost">The slots and flags that the host provides.</param>
    /// <returns>The static context with the functions.</returns>
    internal delegate XPathStaticContext StaticContextExtension(
        IQueryBinding binding,
        XPathStaticContext statics,
        out XPathHostRequirements activeHost
    );

    public string Name { get; }

    public bool AllowsXsltInstructions { get; }

    /// <inheritdoc />
    public IQueryBinding WithFunctions(IReadOnlyList<XPathHostFunction> functions)
    {
        ArgumentNullException.ThrowIfNull(functions);

        // The functions add to those of this binding: a caller registration (#1371) and the stylesheet functions both reach the context.
        var all = new List<XPathHostFunction>(_functions ?? []);
        all.AddRange(functions);
        return new XPathQueryBinding(
            Name,
            AllowsXsltInstructions,
            _xpath10Compatibility,
            _extension,
            all,
            _version,
            _schemaProvider,
            _namedItemTypes,
            _schemaRoles
        );
    }

    /// <inheritdoc />
    public IQueryBinding WithSchemaProvider(IXPathSchemaProvider provider)
    {
        ArgumentNullException.ThrowIfNull(provider);

        return new XPathQueryBinding(
            Name,
            AllowsXsltInstructions,
            _xpath10Compatibility,
            _extension,
            _functions,
            _version,
            provider,
            _namedItemTypes,
            _schemaRoles
        );
    }

    /// <inheritdoc />
    public IQueryBinding WithSchemaRoles(IReadOnlyDictionary<string, IXPathSchemaProvider> providers)
    {
        ArgumentNullException.ThrowIfNull(providers);

        return new XPathQueryBinding(
            Name,
            AllowsXsltInstructions,
            _xpath10Compatibility,
            _extension,
            _functions,
            _version,
            _schemaProvider,
            _namedItemTypes,
            providers
        );
    }

    /// <inheritdoc />
    public IQueryBinding WithNamedItemTypes(IXPathNamedItemTypes types)
    {
        ArgumentNullException.ThrowIfNull(types);

        return new XPathQueryBinding(
            Name,
            AllowsXsltInstructions,
            _xpath10Compatibility,
            _extension,
            _functions,
            _version,
            _schemaProvider,
            types,
            _schemaRoles
        );
    }

    /// <summary>
    /// Creates the static context of the expressions in <paramref name="scope"/>: the prefixed namespace declarations, the visible
    /// variables, the base URI when it is absolute, and the compatibility mode when asked for.
    /// </summary>
    /// <param name="scope">The compile-time scope.</param>
    /// <param name="xpath10Compatibility">Whether XPath 1.0 compatibility mode is on.</param>
    /// <returns>The static context.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="scope"/> is <see langword="null"/>.</exception>
    internal static XPathStaticContext CreateStaticContext(QueryStaticScope scope, bool xpath10Compatibility) =>
        WithVariables(CreateBaseContext(scope, xpath10Compatibility), scope);

    private static XPathStaticContext CreateBaseContext(QueryStaticScope scope, bool xpath10Compatibility)
    {
        ArgumentNullException.ThrowIfNull(scope);

        var builder = XPathStaticContext.Default.ToBuilder().WithXPath10Compatibility(xpath10Compatibility);

        // The prefix xs is predeclared by the default static context; a declaration of the schema below wins.
        for (var i = 0; i < scope.Namespaces.Count; i++)
        {
            var declaration = scope.Namespaces[i];
            if (declaration.Prefix.Length > 0)
            {
                _ = builder.WithNamespace(declaration.Prefix, declaration.NamespaceName);
            }
        }

        if (UriReference.AbsoluteOrNull(scope.BaseUri) is { } baseUri)
        {
#pragma warning disable CA2234 // As text on purpose: System.Uri limits the length on some runtimes (#1985).
            _ = builder.WithBaseUri(baseUri);
#pragma warning restore CA2234
        }

        if (scope.IsAnyElementNamespace)
        {
            _ = builder.WithAnyElementNamespace();
        }
        else if (scope.DefaultElementNamespace is not null)
        {
            _ = builder.WithDefaultElementNamespace(scope.DefaultElementNamespace);
        }

        return builder.Build();
    }

    private static bool HasVariables(QueryStaticScope scope)
    {
        for (var i = 0; i < scope.VariableNames.Count; i++)
        {
            if (scope.VariableNames[i].Length > 0)
            {
                return true;
            }
        }

        return false;
    }

    private static XPathStaticContext WithVariables(XPathStaticContext statics, QueryStaticScope scope)
    {
        if (!HasVariables(scope))
        {
            return statics;
        }

        var builder = statics.ToBuilder();

        // An empty entry is a slot that is not visible at this position. The index is the slot of the run, which the engine reads
        // directly; a later entry of one name wins, as the slot that is visible where the expression is written.
        for (var i = 0; i < scope.VariableNames.Count; i++)
        {
            if (scope.VariableNames[i].Length > 0)
            {
                _ = builder.WithVariable(VariableKey.ToQName(scope.VariableNames[i]), i);
            }
        }

        return builder.Build();
    }

    /// <inheritdoc />
    public XPathCollation? DefaultCollationOf(QueryStaticScope scope)
    {
        ArgumentNullException.ThrowIfNull(scope);

        return scope.DefaultCollation is null
            ? null
            : QueryCollations.FirstSupported(StaticContextOf(scope, out _), scope.DefaultCollation);
    }

    /// <inheritdoc />
    public bool TryGetStaticContext(QueryStaticScope scope, out XPathStaticContext context)
    {
        context = StaticContextOf(scope, out _);
        return true;
    }

    /// <summary>Gets the static context of the expressions in <paramref name="scope"/>, with the host functions of this binding.</summary>
    /// <param name="scope">The compile-time scope.</param>
    /// <param name="activeHost">The slots and flags that the host provides.</param>
    /// <returns>The static context.</returns>
    internal XPathStaticContext StaticContextOf(QueryStaticScope scope, out XPathHostRequirements activeHost)
    {
        ArgumentNullException.ThrowIfNull(scope);

        var shared = _shared.GetValue(scope.Namespaces, static _ => new SharedContexts()).GetOrAdd(this, scope);

        activeHost = shared.ActiveHost;
        if (!HasVariables(scope))
        {
            return shared.Context;
        }

        if (_byScope.TryGetValue(scope, out var cached))
        {
            return cached;
        }

        var statics = WithVariables(shared.Context, scope);
        return _byScope.GetValue(scope, _ => statics);
    }

    private SharedContext CreateShared(QueryStaticScope scope)
    {
        var statics = CreateBaseContext(scope, _xpath10Compatibility);
        if (_version is { } version)
        {
            // Before the functions and the extension: type-available, function-available, and the as types read the version (#3097).
            statics = statics.ToBuilder().WithVersion(version).Build();
        }

        var activeHost = XPathEngine.AllSlots;

        // The functions come first, so the extension (its function-available) sees them too (#1371).
        if (_functions is { Count: > 0 })
        {
            statics = statics
                .ToBuilder()
                .WithLibrary(new XPathFunctionLibrary("stylesheet-functions", _functions))
                .Build();
        }

        if (_extension is not null)
        {
            statics = _extension(this, statics, out activeHost);
        }

        // The unnamed role sees the default imports only, a named role sees the imports of that role only (XSLT 4.0 section 3.12.1).
        var schemaProvider = scope.SchemaRole is { } role
            ? (_schemaRoles is not null && _schemaRoles.TryGetValue(role, out var ofRole) ? ofRole : null)
            : _schemaProvider;
        if (schemaProvider is not null)
        {
            statics = statics.ToBuilder().WithSchemaProvider(schemaProvider).Build();
        }

        if (_namedItemTypes is not null)
        {
            // The labeled record types of xsl:record-type (#2886) are in the same table as the named item types.
            statics = statics
                .ToBuilder()
                .WithNamedItemTypes(_namedItemTypes)
                .WithLabeledRecordTypes(_namedItemTypes as IXPathLabeledRecordTypes)
                .Build();
        }

        // After the extension, so a collation that it registered counts; the first URI of the list that the context knows is the default.
        if (QueryCollations.FirstSupported(statics, scope.DefaultCollation) is { } collation)
        {
            statics = statics.ToBuilder().WithDefaultCollation(collation.Uri).Build();
        }

        return new SharedContext(
            scope.Namespaces,
            scope.BaseUri,
            scope.DefaultElementNamespace,
            scope.DefaultCollation,
            scope.SchemaRole,
            statics,
            activeHost
        );
    }

    // The registry shares one binding between concurrent builds, so the base contexts are kept per namespace list (dropped with it)
    // and per base URI and default element namespace; a build of another document never evicts the entry of this one (#1645).
    private sealed class SharedContexts
    {
        private readonly List<SharedContext> _entries = [];

        internal SharedContext GetOrAdd(XPathQueryBinding owner, QueryStaticScope scope)
        {
            lock (_entries)
            {
                foreach (var entry in _entries)
                {
                    if (
                        string.Equals(entry.BaseUri, scope.BaseUri, StringComparison.Ordinal)
                        && string.Equals(
                            entry.DefaultElementNamespace,
                            scope.DefaultElementNamespace,
                            StringComparison.Ordinal
                        )
                        && string.Equals(entry.DefaultCollation, scope.DefaultCollation, StringComparison.Ordinal)
                        && string.Equals(entry.SchemaRole, scope.SchemaRole, StringComparison.Ordinal)
                    )
                    {
                        return entry;
                    }
                }

                var created = owner.CreateShared(scope);
                _entries.Add(created);
                return created;
            }
        }
    }

    private sealed class SharedContext(
        object namespaces,
        string? baseUri,
        string? defaultElementNamespace,
        string? defaultCollation,
        string? schemaRole,
        XPathStaticContext context,
        XPathHostRequirements activeHost
    )
    {
        internal object Namespaces { get; } = namespaces;

        internal string? BaseUri { get; } = baseUri;

        internal string? DefaultElementNamespace { get; } = defaultElementNamespace;

        internal string? DefaultCollation { get; } = defaultCollation;

        internal string? SchemaRole { get; } = schemaRole;

        internal XPathStaticContext Context { get; } = context;

        internal XPathHostRequirements ActiveHost { get; } = activeHost;
    }

    public bool TryCompile(
        string text,
        QueryExpressionKind kind,
        QueryStaticScope scope,
        out QueryExpression expression,
        out SchematronProblem problem
    )
    {
        ArgumentNullException.ThrowIfNull(scope);

        var statics = StaticContextOf(scope, out var activeHost);
        if (_version is null && kind == QueryExpressionKind.FunctionItem && !_xpath10Compatibility)
        {
            // Inline functions and dynamic calls are XPath 3.0; only this kind reads them, so the other expressions stay XPath 2.0 (#1626).
            statics = statics.ToBuilder().WithVersion(XPathVersion.V31).Build();
        }

        // The four atomic types of the first release keep their dedicated check; any other sequence type is bound here (#392). XSLT 4.0
        // binds the four too, so that its coercion rules apply; the URI form does not depend on what the schema binds xs to.
        SequenceTypeCheck? typeCheck = null;
        if (scope.DeclaredType is { } declared)
        {
            var atomic = SequenceTypeCheck.IsCanonicalAtomic(declared);
            var bound = atomic ? "Q{http://www.w3.org/2001/XMLSchema}" + declared.Split(':')[1] : declared;
            if (
                (!atomic || QueryBindingNames.IsXslt4(Name))
                && !SequenceTypeCheck.TryCreate(bound, statics, out typeCheck, out var typeDiagnostic)
            )
            {
                expression = null!;
                problem = StaticProblem(declared, scope, typeDiagnostic);
                return false;
            }
        }

        // One copy of the text: the compiled expression keeps it and a static problem reads it.
        var source = text;
        var result = XPathExpression.TryCompile(text.AsSpan(), source, statics, activeHost, out var syntax);
        if (!result.Success)
        {
            expression = null!;
            problem = StaticProblem(source, scope, result.Diagnostic);
            return false;
        }

        SlotReferences.Collect(syntax!, scope, out var slots, out var names, out var deferred);
        expression = new XPathQueryExpression(
            result.Expression!,
            new DocumentLocation(scope.BaseUri, 0, 0),
            slots,
            names,
            scope.DeclaredType,
            typeCheck,
            // XSLT 4.0 lets a global variable read itself in a function body; the earlier versions treat every self-reference as a circularity.
            QueryBindingNames.IsXslt4(Name)
                ? deferred
                : null
        );
        problem = default;
        return true;
    }

    public IQueryRun BeginRun(QueryResources resources, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(resources);

        // XSLT 3.0 starts an invoked template without the current group of its caller (section 14.2.1); XSLT 2.0 keeps it.
        return new XPathQueryRun(resources, cancellationToken)
        {
            ClearsGroupInTemplates = QueryBindingNames.IsXslt3OrLater(Name),
            // The schema of xsl:import-schema validates the documents loaded with xsd-validation; only XSLT 4.0 has the option (#3145).
            DocumentValidator = QueryBindingNames.IsXslt4(Name) ? _schemaProvider as IXPathDocumentValidator : null,
        };
    }

    private static SchematronProblem StaticProblem(string source, QueryStaticScope scope, in XPathDiagnostic diagnostic)
    {
        var (line, column) = LineAndColumn(source, diagnostic.Offset);
        return new SchematronProblem(
            diagnostic.QName == UndeclaredVariable
                ? SchematronDiagnosticCodes.VariableUndefined
                : SchematronDiagnosticCodes.ExpressionInvalid,
            diagnostic.Message,
            new DocumentLocation(scope.BaseUri, line, column),
            diagnostic.QName.LocalName
        );
    }

    // The same convention as the pattern matcher (namespace Patterns, which the layering rule keeps out of reach of a binding).
    private static (int Line, int Column) LineAndColumn(string text, int offset)
    {
        var line = 1;
        var column = 1;
        for (var i = 0; i < offset && i < text.Length; i++)
        {
            if (text[i] == '\n')
            {
                line++;
                column = 1;
            }
            else
            {
                column++;
            }
        }

        return (line, column);
    }
}
