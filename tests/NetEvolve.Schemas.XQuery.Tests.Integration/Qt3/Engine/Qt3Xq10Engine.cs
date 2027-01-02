namespace NetEvolve.Schemas.XQuery.Tests.Integration.Qt3.Engine;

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
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Assertions.Static;
using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Engine;
using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Runner;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;
using NetEvolve.Schemas.XQuery.Modules;
using NetEvolve.Schemas.XQuery.Tests.Integration.Qt3.Selection;
using NetEvolve.Schemas.Xsd;
using QName = NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Assertions.Static.QName;

/// <summary>
/// The XQuery engine of one language level behind the runner seam: it loads the environment of a case through the Xml package, compiles the query as a main
/// module through the XQuery compile entry, evaluates it, and turns the sequence into the items of an <see cref="EngineResult"/>.
/// </summary>
/// <remarks>
/// <para>
/// The static context declares the prefixes of XQuery 1.0 that the library does not predeclare itself (<c>xs</c>, <c>xsi</c>, <c>fn</c>) and the
/// bindings of the environment; <c>math</c>, <c>map</c> and <c>array</c> are not declared, so a use is the static error of the specification.
/// The expression of an assertion (<c>$result</c> is bound) is an XPath expression of the test harness, not an XQuery query: it is compiled
/// under the latest language level, like the assertions of the XPath runner.
/// </para>
/// <para>
/// An <c>xs:boolean</c> item is a <see cref="bool"/>, an <c>xs:string</c> item a <see cref="string"/>, every other item an
/// <see cref="XdmItem"/>. A static or dynamic error of the specifications is an error result. A condition that is no error of the
/// specifications (a limit, a document that does not load, an unexpected exception) is never an error result, because <c>error code="*"</c>
/// would pass it: it gives a not-bound result with its own reason, which fails every active case.
/// </para>
/// <para>
/// Limitations: collections and the XSLT transform are not bound (the cases that need them are excluded or known
/// failures); source documents are loaded with their internal document type declaration processed and are validated only when the environment declares a schema and the source asks for `strict` or `lax` validation (the host validates, the engine reads the annotations; #3131); the static base URI
/// is the one of the environment, or the location of the test-set file when it gives none.
/// </para>
/// </remarks>
internal sealed class Qt3Xq10Engine : IQt3Engine
{
    // The catalog check loads every test-set file of the suite and reads every file that the catalog and the test sets name (about 2,100 resources in
    // the pinned QT4 suite, of which about 1,500 are distinct data files); the limit leaves room above that. Only this case gets it, read-only and
    // below the suite root; the limit of every other case and the default of the library are unchanged.
    private const int CatalogCheckResourceLimit = 4096;

    // The XSLT runner of the Schematron package serves fn:transform; its type is internal, so it is resolved through its registration.
    private static readonly IXPathTransformProvider TransformProvider = new ServiceCollection()
        .AddXPathTransformProvider()
        .BuildServiceProvider()
        .GetRequiredService<IXPathTransformProvider>();

    private static readonly XPathQName Result = new(string.Empty, "result");
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static readonly Dictionary<XQueryVersion, Qt3Xq10Engine> Shared = [];

    private readonly Qt3EnvironmentCatalog _environments;
    private readonly string _suiteRoot;
    private readonly XQueryVersion _level;
    private readonly ConcurrentDictionary<string, Lazy<XmlDocumentTree>> _documents = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, Lazy<IXsdValidator>> _validators = new(StringComparer.Ordinal);

    // The expressions of the harness (assertions, parameter selects) run under the latest level that the run uses: 3.0 for the levels 1.0 and 3.0, so
    // their results do not move, 3.1 for the XQuery 3.1 run, and 4.0 for the XQuery 4.0 run.
    private XQueryVersion AssertionLevel =>
        _level is XQueryVersion.V31 or XQueryVersion.V40 ? _level : XQueryVersion.V30;

    /// <summary>Initializes a new instance of the <see cref="Qt3Xq10Engine"/> class.</summary>
    /// <param name="suiteRoot">The directory of the QT3 suite, <c>catalog.xml</c> inside.</param>
    /// <param name="level">The language level of the queries.</param>
    public Qt3Xq10Engine(string suiteRoot, XQueryVersion level)
    {
        _level = level;
        _suiteRoot = suiteRoot;
        _environments = new Qt3EnvironmentCatalog(suiteRoot);
    }

    /// <summary>Gets the engine for the pinned suite, shared by all tests so that a source document loads once.</summary>
    /// <param name="level">The language level of the queries.</param>
    /// <param name="cancellationToken">A token to cancel the fetch.</param>
    /// <returns>The engine.</returns>
    public static async Task<Qt3Xq10Engine> GetSharedAsync(XQueryVersion level, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await Gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!Shared.TryGetValue(level, out var engine))
            {
                engine = new Qt3Xq10Engine(
                    await Qt3Xq10Suite.GetRootAsync(level, cancellationToken).ConfigureAwait(false),
                    level
                );
                Shared.Add(level, engine);
            }

            return engine;
        }
        finally
        {
            _ = Gate.Release();
        }
    }

    /// <summary>Gets a value indicating whether <c>assert-xml</c> ignores the white space that the expected XML uses for layout; the XQuery 3.0, 3.1 and 4.0 runs do (#3577, #3453).</summary>
    public bool IgnoresLayoutWhiteSpace => _level is XQueryVersion.V30 or XQueryVersion.V31 or XQueryVersion.V40;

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

    private EngineResult EvaluateCore(Qt3Case testCase)
    {
        var environment = _environments.Resolve(testCase);
        var baseUriUndefined =
            _level == XQueryVersion.V40
            && CaseEnvironmentElements.DeclaresUndefinedBaseUri(
                CaseEnvironmentElements.Of(_suiteRoot, _environments.TestSetFile(testCase), testCase.Name)
            );

        // A case whose environment names no static base URI is run at the location of its test-set file, the base URI the catalog assumes:
        // a relative base URI declaration then resolves against it, and a case may expect static-base-uri() to end with the file path.
        // An environment that declares the base URI as undefined keeps it undefined: its cases expect FOUT1170 for a relative reference.
        // Under XQuery 4.0 the folder that the reader assumes for an environment with source URIs does not replace the location of a query file.
        var fromQueryFile = _level == XQueryVersion.V40 && testCase.QueryFile is not null;
        if (
            !environment.StaticBaseUriUndefined
            && (environment.StaticBaseUri is null || (fromQueryFile && environment.StaticBaseUriAssumed))
        )
        {
            // Under XQuery 4.0 a query that is read from a file (the test element has a file attribute) is located at that file, so that a relative
            // reference in it (doc("scene.xml") next to render.xq) resolves where the catalog places the resource.
            var location = fromQueryFile ? testCase.QueryFile! : _environments.TestSetFile(testCase);
            environment = environment with { StaticBaseUri = new Uri(Path.GetFullPath(location)).AbsoluteUri };
        }
        var query = testCase.QueryFile is null ? testCase.Query : File.ReadAllText(testCase.QueryFile);
        var isAssertion = testCase.ResultVariable is not null;
        // The XQuery 3.x and 4.0 runs bind the collations, the context item, the default language and fn:transform that the case declares (#3453).
        // The 3.x runs alone read an assertion as XPath 3 and serve the parse-xml data files from below the suite root.
        var hostServices = _level is XQueryVersion.V30 or XQueryVersion.V31 or XQueryVersion.V40;
        var isLevel3 = _level is XQueryVersion.V30 or XQueryVersion.V31;
        var declared = hostServices
            ? CaseEnvironmentElements.Of(_suiteRoot, _environments.TestSetFile(testCase), testCase.Name)
            : [];
        var collations = CaseEnvironmentElements.CollationsOf(declared);
        var contextItemSelect = CaseEnvironmentElements.ContextItemSelectOf(declared);
        var statics = Statics(environment, isAssertion, collations);

        // The expression of an assertion is compiled under the latest level, like the assertions of the XPath runner.
        // The engine reads no module file itself: the runner serves the modules that the case and its environment list, and nothing else.

        // fn:load-xquery-module reads the same modules, except in the cases that expect a processor without the feature (they depend on it being unsatisfied).
        var withoutLoader = testCase.Dependencies.Any(d =>
            d is { Type: "feature", Value: "fn-load-xquery-module", Satisfied: false }
        );
        var modules = Qt3Xq10ModuleResolver.ForCase(
            _suiteRoot,
            _environments.TestSetFile(testCase),
            testCase.Name,
            matchesCatalogPath: _level == XQueryVersion.V40
        );
        // The expression of an assertion is compiled by the query compiler first, as before. Under XQuery 4.0 an expression that is no query of a main
        // module but valid XPath 4.0 (a QName literal after an opening parenthesis reads as the start of a pragma, for one) is then compiled as an XPath
        // 4.0 expression, the language of the harness; an expression that only the query compiler accepts (a direct constructor, a character reference
        // in a string literal) stays with it.
        // Under XQuery 3.0 and 3.1 the expression of an assertion is XPath, the language of the harness: a string literal keeps a reference such as
        // &lt; as text, where a query would expand it. An expression that only the query compiler accepts falls back to it.
        var assertionXPath =
            isAssertion && isLevel3
                ? XPathExpression.TryCompile(
                    query.AsSpan(),
                    statics
                        .ToBuilder()
                        .WithVersion(_level == XQueryVersion.V31 ? XPathVersion.V31 : XPathVersion.V30)
                        .Build(),
                    XPathEngine.AllSlots
                )
                : default;
        // The XQuery 3.x runs opt in to schema awareness per case (#3521); the opt-in is off for an assertion expression and for a case that describes a
        // processor without the feature.
        var schemaAware = isLevel3 && !isAssertion && WantsSchemaAwareness(testCase);
        var compiled = XQueryCompiler.TryCompile(
            query,
            statics,
            modules.IsEmpty ? null : modules,
            // A case of the 4.0 run may load more modules at run time than the default limit of the library admits (K2-ComputeConAttr-66a loads
            // one module for each of about 120 keywords); the limit of the library stays as it is.
            _level == XQueryVersion.V40
                ? new XQueryModuleOptions(maxModuleCount: 256)
                : null,
            version: isAssertion ? AssertionLevel : _level,
            // A case without a module of its own still gets a resolver that serves nothing, so that fn:load-xquery-module reads
            // the content option and denies every location (FOQM0002); only a case that expects a processor without the function is denied it.
            dynamicResolver: withoutLoader ? null : modules,
            schemaResolver: schemaAware
                ? new BoundSchemaResolver(
                    new EnvironmentSchemas(environment.Schemas),
                    CancellationToken.None,
                    GetValidator(environment).ToXPathDocumentValidator()
                )
                : null
        );
        Func<XPathEvaluationContext, EngineResult> evaluate;
        if (assertionXPath is { Success: true, Expression: { } assertionExpression })
        {
            evaluate = context =>
            {
                var result = assertionExpression.TryEvaluate(context);
                return result.Status == XPathEvaluationStatus.Ok ? Value(result.Value) : Failure(result.Diagnostic);
            };
        }
        else if (compiled.Success)
        {
            var program = compiled.Program!;
            evaluate = context =>
            {
                var result = program.TryEvaluate(context);
                return result.Status == XPathEvaluationStatus.Ok ? Value(result.Value) : Failure(result.Diagnostic);
            };
        }
        else if (
            isAssertion
            && _level == XQueryVersion.V40
            && compiled.Diagnostic.QName.LocalName == "XPST0003"
            && XPathExpression.TryCompile(
                query.AsSpan(),
                statics.ToBuilder().WithVersion(XPathVersion.V40).Build(),
                XPathEngine.AllSlots
            )
                is { Success: true, Expression: { } expression }
        )
        {
            evaluate = context =>
            {
                var result = expression.TryEvaluate(context);
                return result.Status == XPathEvaluationStatus.Ok ? Value(result.Value) : Failure(result.Diagnostic);
            };
        }
        else
        {
            return Failure(compiled.Diagnostic);
        }

        // The catalog check cases load every test-set file of the suite with doc() (#2934, #3056, #3293): they are served the files below the
        // suite root, and their number of resolver requests is raised. Every other case is served the sources and resources of its
        // environment only, under the default limit.
        var walksSuite = testCase.TestSet == "app-CatalogCheck";

        // The test sets of fn:parse-xml and fn:parse-xml-fragment read an external subset, an entity, or an include from the files below their
        // directory (the static base URI is the test-set file, so a relative reference resolves there), as the XPath runner serves them; the 3.x tiers keep their baselines.
        var servesTestSet =
            _level == XQueryVersion.V40 && testCase.TestSet.StartsWith("fn-parse-xml", StringComparison.Ordinal);

        // The cases of fn:parse-xml and fn:parse-xml-fragment under the 3.x levels read data files of the sibling directory of the test set (../docs/...),
        // so they are served from below the suite root, read-only, like the catalog check and the XQuery 4.0 files.
        var servesSuiteForParse = isLevel3 && testCase.TestSet.StartsWith("fn-parse-xml", StringComparison.Ordinal);

        // Under XQuery 4.0 the files that the catalog places relative to the test-set file (unparsed-text, json-doc, csv-doc, html-doc, doc, and the
        // modules and data of other directories) are served from below the suite root, read-only; no file outside the suite is reachable, and the 3.x
        // tiers keep their baselines.
        var servesSuiteFiles = _level == XQueryVersion.V40 && !baseUriUndefined;
        var sandpit = FileSandpit.TryCreate(testCase, _level, _suiteRoot, _environments.TestSetFile(testCase));
        // The XQuery 3.x levels serve the files below the directory of the test-set file (the data files that a case names relative to the static base
        // URI: fn:unparsed-text, fn:json-doc, fn:doc), and nothing above it. The suite root and the 1.0 and 4.0 tiers are unchanged (#3453).
        var servesTestSetFiles = _level is XQueryVersion.V30 or XQueryVersion.V31;
        using var context = new XPathEvaluationContext
        {
            // The cases of fn:generate that a consumer reads without an end would otherwise keep millions of growing states in memory.
            WorkBudget = testCase.TestSet == "fn-generate" ? new XPathWorkBudget(200_000) : null,
            // The runner serves only the sources and resources of the environment, so an external entity is read only from those.
            AllowExternalEntities = true,
            // A case that names a default language gets it as the default language of the dynamic context.
            DefaultLanguage = hostServices ? DefaultLanguageOf(testCase) : null,
            // The cases of the file test sets read and write a private copy of their sandpit; every other case keeps file access denied.
            FileAccess = sandpit?.Policy,
            ResourceResolver = new Qt3SourceResolver(
                environment.Sources.Concat(environment.Collections.SelectMany(c => c.Sources)),
                environment.Resources,
                environment.StaticBaseUri,
                walksSuite || servesSuiteFiles || servesSuiteForParse ? _suiteRoot
                    : servesTestSet || servesTestSetFiles ? Path.GetDirectoryName(_environments.TestSetFile(testCase))
                    : null,
                serveFiles: walksSuite || servesTestSet || servesSuiteFiles || servesTestSetFiles
            ),
        };
        if (walksSuite)
        {
            context.MaxExternalResources = CatalogCheckResourceLimit;
        }
        context.Host.DecimalFormats = new Qt3DecimalFormats(environment, VariableName);
        // The XQuery 3.x and 4.0 runs bind the transform provider; it reads the stylesheets of the case and nothing else (#3453).
        context.Host.Transform = hostServices ? TransformProvider : null;

        // The validator of the environment is the imported schema of fn:xsd-validator (XQuery 4.0). A case that describes a processor without
        // schema validation (the dependency schemaValidation with satisfied="false") gets none, as in the XPath runner.
        if (
            _level == XQueryVersion.V40
            && !testCase.Dependencies.Any(d => d is { Satisfied: false, Type: "feature", Value: "schemaValidation" })
        )
        {
            context.Host.DocumentValidator = GetValidator(environment).ToXPathDocumentValidator();
        }

        // The validator of the environment serves the validate expression only, through the slot of its own: fn:doc, fn:xsd-validator and fn:json-to-xml
        // do not see it, so the opt-in lets a query load nothing (the XQuery 3.x runs bind no document validator).
        if (schemaAware)
        {
            context.Host.ExpressionValidator = GetValidator(environment).ToXPathDocumentValidator();
        }

        var variables = Bind(environment, context, collations, contextItemSelect);
        if (testCase.ResultVariable is { } items)
        {
            var sequence = new XdmItem[items.Count];
            for (var i = 0; i < sequence.Length; i++)
            {
                sequence[i] = ToItem(items[i]);
            }
            variables.Add((Result, XdmSequence.Create(sequence)));

            // An assertion over a single node reads it as the context item as well (the module import cases assert "/result/impl = ..."), unless the
            // environment of the case supplies a context item of its own.
            // Under XQuery 4.0 a single item of any kind is the context item (for example ?columns on a map), as in the XPath runner, and a single
            // node is the context item even when the environment has a source: the assertion starts at the result (self::result[child::e3]).
            var hasSource = environment.Sources.Any(source => source.Role == ".");
            if (
                sequence is [var single]
                && (
                    single.IsNode
                        ? _level == XQueryVersion.V40 || !hasSource
                        : _level == XQueryVersion.V40 && !hasSource
                )
            )
            {
                context.SetContextItem(single);
            }
        }
        foreach (var (name, value) in variables)
        {
            context.Variables.Set(name, value);
        }

        return evaluate(context);
    }

    // A case that expects the static error of a processor without schema import or validation (XQST0009, XQST0075), or that depends on the feature being
    // unsatisfied, describes such a processor, so it runs without the opt-in and keeps passing.
    private static bool WantsSchemaAwareness(Qt3Case testCase)
    {
        foreach (var dependency in testCase.Dependencies)
        {
            if (
                dependency is { Satisfied: false, Type: "feature" }
                && dependency.Value is "schemaImport" or "schemaValidation"
            )
            {
                return false;
            }
        }

        return !ExpectsMissingFeature(testCase.Assertion);
    }

    private static bool ExpectsMissingFeature(Qt3Assertion assertion)
    {
        if (assertion.ErrorCode is "XQST0009" or "XQST0075")
        {
            return true;
        }

        return assertion.Children is { } children && children.Any(ExpectsMissingFeature);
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

    private static XPathStaticContext Statics(
        Qt3Environment environment,
        bool isAssertion,
        IReadOnlyList<(string Uri, bool IsDefault)> collations
    )
    {
        var builder = XPathStaticContext
            .Default.ToBuilder()
            .WithNamespace("xs", "http://www.w3.org/2001/XMLSchema")
            .WithNamespace("xsi", "http://www.w3.org/2001/XMLSchema-instance")
            .WithNamespace("fn", "http://www.w3.org/2005/xpath-functions");
        if (isAssertion)
        {
            _ = builder
                .WithNamespace("math", "http://www.w3.org/2005/xpath-functions/math")
                .WithNamespace("map", "http://www.w3.org/2005/xpath-functions/map")
                .WithNamespace("array", "http://www.w3.org/2005/xpath-functions/array");
        }

        foreach (var (collation, isDefault) in collations)
        {
            // The host collation of the catalog is registered; the collations of the Unicode Collation Algorithm family resolve in the engine.
            if (string.Equals(collation, CaseBlindCollation.CatalogUri, StringComparison.Ordinal))
            {
                _ = builder.WithCollation(new CaseBlindCollation(collation));
            }

            if (isDefault)
            {
                _ = builder.WithDefaultCollation(collation);
            }
        }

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
        return (isAssertion ? builder.WithVariable(Result) : builder).Build();
    }

    // The sources bind the context item and the variables; the parameters are then evaluated with that context item, before any variable is set.
    private List<(XPathQName Name, XdmSequence Value)> Bind(
        Qt3Environment environment,
        XPathEvaluationContext context,
        IReadOnlyList<(string Uri, bool IsDefault)> collations,
        string? contextItemSelect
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

        var statics = Statics(environment, isAssertion: false, collations);
        foreach (var parameter in environment.Params)
        {
            if (parameter.Select is not null)
            {
                var select = XQueryCompiler.TryCompile(parameter.Select, statics, version: AssertionLevel);
                variables.Add((VariableName(parameter.Name, environment), Copy(select.Program!.Evaluate(context))));
            }
        }

        // The context item of the environment is the value of its expression, evaluated before the variables are set.
        if (contextItemSelect is not null)
        {
            var select = XQueryCompiler.TryCompile(contextItemSelect, statics, version: AssertionLevel);
            if (select.Program!.Evaluate(context) is { Count: 1 } item)
            {
                context.SetContextItem(item[0]);
            }
        }

        return variables;
    }

    private XmlDocumentTree LoadOrThrow(Qt3Source source, Qt3Environment environment, XPathEvaluationContext context)
    {
        try
        {
            var tree = _documents
                .GetOrAdd($"{source.File}\n{source.Uri}", _ => new Lazy<XmlDocumentTree>(
                    () => LoadBytes(File.ReadAllBytes(source.File), source),
                    LazyThreadSafetyMode.ExecutionAndPublication
                ))
                .Value;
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
    // Only the document of the context item supplies type annotations, because an evaluation holds one typed document.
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

    // xml:id typing is on; a source whose xml:id attribute is invalid or duplicated still loads, without the typing.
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
        var options = XmlReaderOptions.Default.WithDtdProcessing(true).WithExternalAccess(access);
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

    private static XPathQName VariableName(string name, Qt3Environment environment)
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
        return diagnostic.QName.LocalName == "XPDY0130"
                ? EngineResult.LimitBreach("the evaluation hit an engine limit", code)
            : diagnostic.Kind == XPathErrorKind.Engine
                ? EngineResult.NotBoundBecause("the evaluation hit an engine limit")
            : EngineResult.Error(code);
    }

    // Serves the schema documents that the environment of the case lists, by the namespace of the import. The location hint is never read: the resolver touches
    // no file other than the schema files of the pinned suite that the environment names.
    private sealed class EnvironmentSchemas(IReadOnlyList<Qt3Schema> schemas) : IXQuerySchemaResolver
    {
        public bool TryResolve(
            string targetNamespace,
            string? locationHint,
            CancellationToken cancellationToken,
            out string? schemaSource
        )
        {
            cancellationToken.ThrowIfCancellationRequested();
            foreach (var schema in schemas)
            {
                if (string.Equals(schema.Uri, targetNamespace, StringComparison.Ordinal))
                {
                    schemaSource = File.ReadAllText(schema.File);
                    return true;
                }
            }

            schemaSource = null;
            return false;
        }
    }
}
