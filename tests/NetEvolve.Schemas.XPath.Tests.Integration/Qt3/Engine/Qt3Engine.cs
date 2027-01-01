namespace NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Engine;

using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Dtd.Contracts;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Documents;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Assertions.Static;
using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Runner;
using NetEvolve.Schemas.XPath.Tests.Integration.Qt4;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.Xsd;
using QName = NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Assertions.Static.QName;

/// <summary>
/// The XPath engine behind the runner seam: it loads the environment of a case through the Xml package, compiles the query with the
/// public API, evaluates it, and turns the sequence into the items of an <see cref="EngineResult"/>.
/// </summary>
/// <remarks>
/// <para>
/// An <c>xs:boolean</c> item is a <see cref="bool"/>, an <c>xs:string</c> item a <see cref="string"/>, every other item an
/// <see cref="XdmItem"/>. A static or dynamic error of the specifications is an error result. A condition that is no error of the
/// specifications is never an error result, because <c>error code="*"</c> would pass it: an engine condition (a limit), a document
/// that does not load, and an unexpected exception all give a not-bound result with its own reason, which fails every active case.
/// </para>
/// <para>
/// Limitations: the prefixes <c>xs</c>, <c>xsi</c>, <c>fn</c>, <c>math</c>, <c>map</c> and <c>array</c> are declared in every static context, the implicit timezone and the
/// clock are the defaults of the library, and the static base URI is absent unless the environment gives one, so that a result never
/// depends on the checkout path. Source documents are loaded with their internal document type declaration processed and are not
/// validated unless the environment declares a schema and the source a <c>validation</c>. The schemas are XSD 1.0, are registered through the provider of the
/// validator, and only the document of the context item supplies type annotations, because an evaluation holds one typed document.
/// </para>
/// </remarks>
internal sealed class Qt3Engine : IQt3Engine
{
    // The XSLT runner of the Schematron package serves fn:transform; its type is internal, so it is resolved through its registration.
    private static readonly IXPathTransformProvider TransformProvider = new ServiceCollection()
        .AddXPathTransformProvider()
        .BuildServiceProvider()
        .GetRequiredService<IXPathTransformProvider>();

    private static readonly XPathQName Result = new(string.Empty, "result");

    // The cases whose source only fn:doc reads, with its internal DTD processed; the library itself keeps refusing a DOCTYPE (#2737).
    private static readonly HashSet<string> DtdCases = new(StringComparer.Ordinal)
    {
        "fn-doc/fn-doc-25",
        "fn-doc/fn-doc-26",
        "fn-doc/fn-doc-27",
        "fn-doc/fn-doc-28",
        "fn-doc/fn-doc-29",
    };

    // The XPath 4.0 test sets whose cases read a file that the catalog places relative to the test-set file; the other test sets keep the
    // static base URI of their environment, because some of them expect it to be absent. A case that declares the base as #UNDEFINED keeps that.
    private static readonly HashSet<string> ResourceTestSets = new(StringComparer.Ordinal)
    {
        "fn-char",
        "fn-csv-doc",
        "fn-highest",
        "fn-html-doc",
        "fn-json-doc",
        "fn-location",
        "fn-lowest",
        "fn-parse-json",
        "fn-parse-xml",
        "fn-parse-xml-fragment",
        "fn-unparsed-text",
        "fn-unparsed-text-available",
        "fn-unparsed-text-lines",
        "fn-update",
    };

    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static readonly Dictionary<(XPathVersion, bool), Qt3Engine> s_shared = [];

    private readonly string _suiteRoot;
    private readonly XPathVersion _version;
    private readonly bool _staticTyping;
    private readonly Qt3EnvironmentCatalog _environments;
    private readonly ConcurrentDictionary<string, Lazy<XmlDocumentTree>> _documents = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, Lazy<IXsdValidator>> _validators = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, XPathFileAccess> _fileAccess = new(StringComparer.Ordinal);

    /// <summary>Initializes a new instance of the <see cref="Qt3Engine"/> class.</summary>
    /// <param name="suiteRoot">The directory of the QT3 suite, <c>catalog.xml</c> inside.</param>
    /// <param name="version">The language version every query of this engine is compiled under.</param>
    /// <param name="staticTyping">Whether the queries of the cases (not the expressions of their assertions) are compiled with static typing on.</param>
    public Qt3Engine(string suiteRoot, XPathVersion version = XPathVersion.V20, bool staticTyping = false)
    {
        _suiteRoot = suiteRoot;
        _environments = new Qt3EnvironmentCatalog(suiteRoot);
        _version = version;
        _staticTyping = staticTyping;
    }

    /// <summary>
    /// Gets the engine for the pinned suite, shared by all tests so that a source document loads once; the archive is downloaded once and
    /// cached by checksum.
    /// </summary>
    /// <param name="cancellationToken">A token to cancel the fetch.</param>
    /// <param name="version">The language version of the queries; one shared engine per version and typing option.</param>
    /// <param name="staticTyping">Whether the queries are compiled with static typing on.</param>
    /// <returns>The engine.</returns>
    public static async Task<Qt3Engine> GetSharedAsync(
        CancellationToken cancellationToken,
        XPathVersion version = XPathVersion.V20,
        bool staticTyping = false
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        await Gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!s_shared.TryGetValue((version, staticTyping), out var engine))
            {
                engine = new Qt3Engine(
                    await Qt3Suite.GetRootAsync(cancellationToken).ConfigureAwait(false),
                    version,
                    staticTyping
                );
                s_shared[(version, staticTyping)] = engine;
            }
            return engine;
        }
        finally
        {
            _ = Gate.Release();
        }
    }

    public EngineResult Evaluate(Qt3Case testCase)
    {
        try
        {
            return EvaluateCore(testCase);
        }
        catch (InvalidDataException)
        {
            return EngineResult.NotBoundBecause("a source document did not load");
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            return EngineResult.NotBoundBecause($"an unexpected exception: {exception.GetType().Name}");
        }
    }

    private static string? DefaultLanguageOf(Qt3Case testCase)
    {
        foreach (var dependency in testCase.Dependencies)
        {
            if (dependency is { Satisfied: true, Type: "default-language" })
            {
                return dependency.Value;
            }
        }

        return null;
    }

    private EngineResult EvaluateCore(Qt3Case testCase)
    {
        var environment = _environments.Resolve(testCase);

        // A case that needs a directory as a collection URI gets the test-set directory as its base and as the root of the directories served.
        var directoryRoot = testCase.Dependencies.Any(d =>
            d is { Satisfied: true, Type: "feature", Value: "directory-as-collection-uri" }
        )
            ? _environments.TestSetDirectory(testCase)
            : null;
        // A fn:transform case resolves its stylesheet and output URIs against static-base-uri(), so it gets the test-set directory as its base.
        directoryRoot ??= testCase.Dependencies.Any(d =>
            d is { Satisfied: true, Type: "feature" }
            && d.Value.StartsWith("fn-transform-XSLT", StringComparison.Ordinal)
        )
            ? _environments.TestSetDirectory(testCase)
            : null;
        // fn:parse-xml gives the static base URI to the parsed document and resolves an external entity against it, so its test sets get
        // the test-set directory as the base, and the files below it are served to the resolver.
        // The cases of fn:system-properties that probe DTD validation read a document and its external subset from below the test-set directory.
        var serveFiles =
            testCase.TestSet.StartsWith("fn-parse-xml", StringComparison.Ordinal)
            || (_version == XPathVersion.V40 && testCase.TestSet is "fn-system-properties");
        if (serveFiles)
        {
            directoryRoot ??= _environments.TestSetDirectory(testCase);
        }
        // The XPath 4.0 test sets of fn:doc and fn:doc-available read the documents below the suite (../docs/...) relative to the test-set
        // file, so the test-set directory is the base and the whole suite is served; the lower tiers keep their baselines.
        var servesSuiteDocuments =
            _version == XPathVersion.V40
            && (
                testCase.TestSet is "fn-doc" or "fn-doc-available"
                || ResourceTestSets.Contains(testCase.TestSet) && !environment.StaticBaseUriUndefined
            );
        var serveRoot = directoryRoot;
        // The XPath 4.0 cases of fn:resolve-uri without a base resolve against the URI of the test-set file (QT4 fn-resolve-uri-35, 37).
        if (_version == XPathVersion.V40 && testCase.TestSet is "fn-resolve-uri" && environment.StaticBaseUri is null)
        {
            directoryRoot ??= _environments.TestSetDirectory(testCase);
        }
        // The XPath 4.0 result of fn:json-to-xml has the static base URI as its base URI (QT4 json-to-xml-041), so the cases that give none get
        // the test-set directory as the base. The test set reads no file, so nothing is served; a case that declares the base as #UNDEFINED keeps that.
        if (
            _version == XPathVersion.V40
            && testCase.TestSet is "fn-json-to-xml"
            && environment.StaticBaseUri is null
            && !environment.StaticBaseUriUndefined
        )
        {
            directoryRoot ??= _environments.TestSetDirectory(testCase);
        }
        if (servesSuiteDocuments)
        {
            directoryRoot ??= _environments.TestSetDirectory(testCase);
            serveRoot = _suiteRoot;
            serveFiles = true;
        }
        if (directoryRoot is not null && environment.StaticBaseUri is null)
        {
            environment = environment with
            {
                StaticBaseUri = new Uri(
                    Path.TrimEndingDirectorySeparator(directoryRoot) + Path.DirectorySeparatorChar
                ).AbsoluteUri,
            };
        }
        // An XPath 4.0 fn:transform case whose query is a file resolves against that file, not against the test set (QT4 fn-transform-94).
        if (_version == XPathVersion.V40 && testCase is { TestSet: "fn-transform", QueryFile: { } queryFile })
        {
            environment = environment with { StaticBaseUri = new Uri(Path.GetFullPath(queryFile)).AbsoluteUri };
        }

        var query = testCase.QueryFile is null ? testCase.Query : File.ReadAllText(testCase.QueryFile);

        var provider = SchemaProvider(environment);
        var statics = Statics(
            environment,
            provider,
            hasResult: testCase.ResultVariable is not null,
            compatibility: testCase.Dependencies.Any(d =>
                d is { Satisfied: true, Type: "feature", Value: "xpath-1.0-compatibility" }
            )
        );
        var compiled = Compile(
            query,
            statics,
            (_staticTyping || testCase.StaticTyping) && testCase.ResultVariable is null
        );
        if (!compiled.Success)
        {
            return Failure(compiled.Diagnostic);
        }

        using var context = new XPathEvaluationContext
        {
            // The cases of fn:generate that a consumer reads without an end would otherwise keep millions of growing states in memory.
            WorkBudget = testCase.TestSet == "fn-generate" ? new XPathWorkBudget(200_000) : null,
            // The runner serves only the sources and resources of the environment, so an external entity is read only from those.
            AllowExternalEntities = true,
            // A case that names a default language gets it as the default language of the dynamic context.
            DefaultLanguage = DefaultLanguageOf(testCase),
            // The expath-file cases read and write a private copy of their sandpit; every other case keeps file access denied.
            FileAccess = FileAccessOf(testCase),
            ResourceResolver = new Qt3SourceResolver(
                environment.Sources.Concat(environment.Collections.SelectMany(c => c.Sources)),
                environment.Resources,
                environment.StaticBaseUri,
                serveRoot,
                serveFiles
            ),
        };
        // The XQuery processor behind fn:load-xquery-module serves the modules that the case and its environment list, and no others.
        context.ModuleProvider = new XQueryModuleProvider(
            new Qt3ModuleResolver(_environments.Modules(testCase), _environments.TestSetDirectory(testCase))
        );
        context.Host.DecimalFormats = new Qt3DecimalFormats(environment, VariableName);
        context.Host.Transform = TransformProvider;
        // The validator of the environment is the imported schema of fn:xsd-validator, which also validates the documents that fn:doc loads with an xsd-validation option.
        // A case that describes a processor without schema validation (the dependency schemaValidation with satisfied="false") gets none.
        if (!testCase.Dependencies.Any(d => d is { Satisfied: false, Type: "feature", Value: "schemaValidation" }))
        {
            context.Host.DocumentValidator = GetValidator(environment).ToXPathDocumentValidator();
        }
        foreach (var collection in environment.Collections)
        {
            context.AvailableCollections[collection.ContextUri] = [.. collection.Sources.Select(s => s.DocumentUri)];
            if (collection.Uri.Length == 0)
            {
                context.DefaultCollection = collection.ContextUri;
            }
        }
        if (DtdCases.Contains(testCase.Id))
        {
            PoolWithDtd(environment, context);
            // Not bound as the context item, so a file that fn:doc has to reject does not fail the case before it runs.
            environment = environment with { Sources = [] };
        }
        var variables = Bind(environment, provider, context);
        if (testCase.ResultVariable is { } items)
        {
            var sequence = new XdmItem[items.Count];
            for (var i = 0; i < sequence.Length; i++)
            {
                sequence[i] = ToItem(items[i]);
            }
            variables.Add((Result, XdmSequence.Create(sequence)));
            // Under XPath 4.0 an assertion expression starts at the result when it is a single item (for example ?columns or
            // /html); an environment that binds its own context item keeps it, and a sequence leaves the context item absent.
            if (_version == XPathVersion.V40 && sequence.Length == 1 && !HasContextItemSource(environment))
            {
                context.SetContextItem(sequence[0]);
            }
        }
        foreach (var (name, value) in variables)
        {
            context.Variables.Set(name, value);
        }

        var result = compiled.Expression!.TryEvaluate(context);
        return result.Status == XPathEvaluationStatus.Ok ? Value(result.Value) : Failure(result.Diagnostic);
    }

    // The query of a case gets a new sandbox; the assertions of the case are later evaluations and see the files that the query wrote.
    private XPathFileAccess? FileAccessOf(Qt3Case testCase)
    {
        var needsFiles =
            testCase.TestSet.StartsWith("file-", StringComparison.Ordinal)
            || testCase.Dependencies.Any(d => d is { Satisfied: true, Type: "feature", Value: "expath-file" });
        if (_version != XPathVersion.V40 || !needsFiles)
        {
            return null;
        }

        var sandpit = Path.Combine(_environments.TestSetDirectory(testCase), "sandpit");
        return testCase.ResultVariable is null
            ? _fileAccess[testCase.Id] = Qt4FileSandbox.Create(sandpit)
            : _fileAccess.GetOrAdd(testCase.Id, _ => Qt4FileSandbox.Create(sandpit));
    }

    // The internal overload compiles under XPath 3.0 and 3.1; the public one stays XPath 2.0. The prefix math is predeclared from XPath 3.0 on.
    private XPathCompileResult Compile(string query, XPathStaticContext statics, bool staticTyping = false)
    {
        var builder = statics.ToBuilder().WithVersion(_version).WithStaticTyping(staticTyping);
        if (_version != XPathVersion.V20)
        {
            _ = builder.WithNamespace("math", "http://www.w3.org/2005/xpath-functions/math");
        }

        return XPathExpression.TryCompile(query, builder.Build(), XPathEngine.AllSlots);
    }

    private static XPathStaticContext Statics(
        Qt3Environment environment,
        IXPathSchemaProvider? provider,
        bool hasResult,
        bool compatibility = false
    )
    {
        var builder = XPathStaticContext
            .Default.ToBuilder()
            .WithSchemaProvider(provider)
            .WithXPath10Compatibility(compatibility)
            .WithNamespace("xs", "http://www.w3.org/2001/XMLSchema")
            .WithNamespace("xsi", "http://www.w3.org/2001/XMLSchema-instance")
            .WithNamespace("fn", "http://www.w3.org/2005/xpath-functions")
            .WithNamespace("math", "http://www.w3.org/2005/xpath-functions/math")
            .WithNamespace("map", "http://www.w3.org/2005/xpath-functions/map")
            .WithNamespace("array", "http://www.w3.org/2005/xpath-functions/array");
        foreach (var binding in environment.Namespaces)
        {
            _ =
                binding.Prefix.Length == 0
                    ? builder.WithDefaultElementNamespace(binding.Uri)
                    : builder.WithNamespace(binding.Prefix, binding.Uri);
        }
        if (environment.StaticBaseUri is { } baseUri && Uri.TryCreate(baseUri, UriKind.Absolute, out var uri))
        {
            _ = builder.WithBaseUri(uri);
        }
        foreach (var source in environment.Sources)
        {
            if (IsVariableRole(source.Role))
            {
                _ = builder.WithVariable(VariableName(source.Role[1..], environment));
            }
        }
        foreach (var parameter in environment.Params)
        {
            _ = builder.WithVariable(VariableName(parameter.Name, environment));
        }
        return (hasResult ? builder.WithVariable(Result) : builder).Build();
    }

    // The pool of the context keeps the first tree of a URI, so fn:doc gets the one read here with the DTD processed.
    private static void PoolWithDtd(Qt3Environment environment, XPathEvaluationContext context)
    {
        // Some QT3 and QT4 sources are XML 1.1; the option applies only to a document that declares that version.
        var options = XmlReaderOptions.Default.WithDtdProcessing(true).WithXml11Processing(true);
        foreach (var source in environment.Sources)
        {
            _ = ResourceUris.Resolve(source.DocumentUri, environment.StaticBaseUri, out var absolute);
            _ = DocumentPool
                .For(context)
                .GetDocument(
                    context.ResourceResolver!,
                    source.DocumentUri,
                    environment.StaticBaseUri,
                    absolute!,
                    options
                );
        }
    }

    // The sources bind the context item and the variables; the parameters are then evaluated with that context item, before any variable is set.
    private List<(XPathQName Name, XdmSequence Value)> Bind(
        Qt3Environment environment,
        IXPathSchemaProvider? provider,
        XPathEvaluationContext context
    )
    {
        var variables = new List<(XPathQName, XdmSequence)>();
        foreach (var source in environment.Sources)
        {
            var document = XdmItem.FromNode(new XPathNode(LoadOrThrow(source, environment, context).Document));
            if (string.Equals(source.Role, ".", StringComparison.Ordinal))
            {
                context.SetContextItem(document);
            }
            else if (IsVariableRole(source.Role))
            {
                variables.Add((VariableName(source.Role[1..], environment), XdmSequence.Create(document)));
            }
        }

        var statics = Statics(environment, provider, hasResult: false);
        foreach (var parameter in environment.Params)
        {
            if (parameter.Select is not null)
            {
                var select = Compile(parameter.Select, statics);
                variables.Add((VariableName(parameter.Name, environment), Copy(select.Expression!.Evaluate(context))));
            }
        }
        return variables;
    }

    private XmlDocumentTree LoadOrThrow(Qt3Source source, Qt3Environment environment, XPathEvaluationContext context)
    {
        try
        {
            var tree = Load(source);
            return source.Validation is "strict" or "lax" && environment.Schemas.Count > 0
                ? Validate(tree, source, environment, context)
                : tree;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            throw new InvalidDataException($"The source document {source.File} did not load.", exception);
        }
    }

    // A strict or lax source is validated against the schemas of its environment; an invalid one is no document of the case, so the case is not bound.
    private XmlDocumentTree Validate(
        XmlDocumentTree tree,
        Qt3Source source,
        Qt3Environment environment,
        XPathEvaluationContext context
    )
    {
        var result = GetValidator(environment).ValidateTree(tree);
        if (!result.Result.IsValid)
        {
            throw new InvalidDataException($"The source document {source.File} is not valid against its schemas.");
        }

        if (string.Equals(source.Role, ".", StringComparison.Ordinal))
        {
            context.TypedDocument = result;
        }
        return result.Document;
    }

    private IXPathSchemaProvider? SchemaProvider(Qt3Environment environment) =>
        environment.Schemas.Count == 0 ? null : GetValidator(environment).ToXPathSchemaProvider();

    private IXsdValidator GetValidator(Qt3Environment environment) =>
        _validators
            .GetOrAdd(string.Join("\n", environment.Schemas.Select(static s => s.File)), key => new Lazy<IXsdValidator>(
                () =>
                {
                    var builder = SchemaValidator.ForXsd();
                    foreach (var schema in environment.Schemas)
                    {
                        _ = builder.AddSchema(File.ReadAllBytes(schema.File), new Uri(schema.File).AbsoluteUri);
                    }
                    return builder.Build();
                },
                LazyThreadSafetyMode.ExecutionAndPublication
            ))
            .Value;

    private XmlDocumentTree Load(Qt3Source source) =>
        _documents
            .GetOrAdd($"{source.File}\n{source.Uri}", _ => new Lazy<XmlDocumentTree>(
                () => LoadBytes(File.ReadAllBytes(source.File), source),
                LazyThreadSafetyMode.ExecutionAndPublication
            ))
            .Value;

    // xml:id typing is on; a source whose xml:id attribute is invalid or duplicated (fn-doc-30, fn-doc-available-3) still loads, without the typing.
    private static XmlDocumentTree LoadBytes(byte[] bytes, Qt3Source source)
    {
        var baseUri = Uri.TryCreate(source.DocumentUri, UriKind.Absolute, out var uri) ? uri : null;
        // An external entity and an external subset are read only from the folder of the source file; nothing else is served.
        var access = DtdValidationOptions
            .Default.WithAllowExternalGeneralEntities(true)
            .WithAllowExternalSubset(true)
            .WithResolver(
                new Qt3SourceResolver(
                    [],
                    [],
                    null,
                    Path.GetDirectoryName(Path.GetFullPath(source.File)),
                    serveFiles: true
                )
            );
        var options = XmlReaderOptions
            .Default.WithDtdProcessing(true)
            .WithXml11Processing(true)
            .WithExternalAccess(access);
        try
        {
            return XmlDocumentLoader.LoadFromMemory(bytes, options.WithXmlId(true), baseUri);
        }
        catch (XmlParseException)
        {
            return XmlDocumentLoader.LoadFromMemory(bytes, options, baseUri);
        }
    }

    private static bool IsVariableRole(string role) => role.Length > 0 && role[0] == '$';

    private static bool HasContextItemSource(Qt3Environment environment)
    {
        foreach (var source in environment.Sources)
        {
            if (string.Equals(source.Role, ".", StringComparison.Ordinal))
            {
                return true;
            }
        }
        return false;
    }

    internal static XPathQName VariableName(string name, Qt3Environment environment)
    {
        if (name.StartsWith("Q{", StringComparison.Ordinal))
        {
            var end = name.IndexOf('}', StringComparison.Ordinal);
            return new XPathQName(name[2..end], name[(end + 1)..]);
        }

        var colon = name.IndexOf(':', StringComparison.Ordinal);
        if (colon > 0)
        {
            var prefix = name[..colon];
            foreach (var binding in environment.Namespaces)
            {
                if (string.Equals(binding.Prefix, prefix, StringComparison.Ordinal))
                {
                    return new XPathQName(binding.Uri, name[(colon + 1)..]);
                }
            }
        }
        return new XPathQName(string.Empty, name);
    }

    private static XdmSequence Copy(XdmSequence value)
    {
        var items = new XdmItem[value.Count];
        for (var i = 0; i < items.Length; i++)
        {
            items[i] = value[i];
        }
        return XdmSequence.Create(items);
    }

    private static EngineResult Value(XdmSequence value)
    {
        var items = new object[value.Count];
        for (var i = 0; i < items.Length; i++)
        {
            var item = value[i];
            items[i] =
                item.TryGetBoolean(out var boolean) ? boolean
                : item.TypeId == XdmTypeId.XsString && item.TryGetString(out var text) ? text!
                : item;
        }
        return EngineResult.Value(items);
    }

    private static XdmItem ToItem(object item) =>
        item switch
        {
            XdmItem xdm => xdm,
            bool boolean => XdmItem.FromBoolean(boolean),
            string text => XdmItem.FromString(text),
            int integer => XdmItem.FromInteger(integer),
            long integer => XdmItem.FromInteger(integer),
            double number => XdmItem.FromDouble(number),
            _ => throw new ArgumentException($"Unsupported item {item.GetType()}", nameof(item)),
        };

    // A diagnostic outside the specifications is no error result: error code="*" would pass it. The range size limit carries the
    // specification code XPDY0130, so a limit is told by its identity: an explicit expectation of that code is met, the wildcard is not.
    private static EngineResult Failure(XPathDiagnostic diagnostic)
    {
        var code = new QName(diagnostic.QName.Namespace, diagnostic.QName.LocalName);
        return diagnostic.QName == XPathLimitErrors.RangeSizeExceeded
                ? EngineResult.LimitBreach("the evaluation hit an engine limit", code)
            : diagnostic.Kind == XPathErrorKind.Engine
                ? EngineResult.NotBoundBecause("the evaluation hit an engine limit")
            : EngineResult.Error(code);
    }
}
