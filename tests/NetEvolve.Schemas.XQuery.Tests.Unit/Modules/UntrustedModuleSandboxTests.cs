namespace NetEvolve.Schemas.XQuery.Tests.Unit.Modules;

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.XQuery.Api;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Modules.DynamicModuleFixture;

/// <summary>
/// The sandbox of an untrusted load (Functions and Operators 4.0, 16.3.1): the code of the module reaches no capability of the host, wherever its function items
/// are called, while a trusted load and the function items of the caller behave as before. All data is synthetic.
/// </summary>
public class UntrustedModuleSandboxTests
{
    private const string Module = "urn:synthetic:sbx:m";
    private const string Other = "urn:synthetic:sbx:other";

    private const string OtherModule =
        "module namespace o = 'urn:synthetic:sbx:other'; declare function o:f() { 'other' };";

    private const string Denied = "{http://expath.org/ns/file}access-denied";

    private static readonly string[] Shapes =
    [
        "?functions(#Q{urn:synthetic:sbx:m}direct)(0)()",
        "?functions(#Q{urn:synthetic:sbx:m}closure)(0)()()",
        "?variables(#Q{urn:synthetic:sbx:m}held)()",
    ];

    private static string ModuleOf(string expression) =>
        "module namespace m = 'urn:synthetic:sbx:m';"
        + $" declare function m:direct() {{ {expression} }};"
        + $" declare function m:closure() {{ function() {{ {expression} }} }};"
        + $" declare variable $m:held := function() {{ {expression} }};";

    // Runs the probe from a declared function, from a returned closure, and from a function that a module variable holds.
    private static List<(string Value, string Code)> Probe(
        string expression,
        bool trusted,
        Action<XQueryEvaluationContext> configure,
        DynamicResolver? resolver = null,
        string reader = ""
    )
    {
        var results = new List<(string Value, string Code)>();
        var options = trusted ? ", { 'trusted': true() }" : string.Empty;
        foreach (var shape in Shapes)
        {
            var modules = (resolver ?? new DynamicResolver()).Add(Module, ModuleOf(expression)).Add(Other, OtherModule);
            results.Add(
                Run(
                    $"{reader}(load-xquery-module('{Module}'{options}){shape})",
                    modules,
                    configure: configure,
                    version: XQueryVersion.V40
                )
            );
        }

        return results;
    }

    private static async Task AssertAll(List<(string Value, string Code)> results, string value, string code)
    {
        foreach (var (actualValue, actualCode) in results)
        {
            await Assert.That((actualValue, actualCode)).IsEqualTo((value, code));
        }
    }

    private sealed class CountingResolver : IXPathResourceResolver
    {
        public int Calls { get; private set; }

        public ResourceResult Resolve(in ResourceRequest request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Calls++;
            return ResourceResult.Found(Encoding.UTF8.GetBytes("<d/>"), request.ResolvedUri ?? request.Reference);
        }
    }

    private sealed class CountingTransform : IXPathTransformProvider
    {
        public int Calls { get; private set; }

        public XdmSequence Transform(in XdmSequence options, XPathEvaluationContext context)
        {
            Calls++;
            return XdmMap.Empty.ToSequence();
        }
    }

    [Test]
    public async Task Resource_IsNotRequested(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var documents = new CountingResolver();
        var results = Probe("name(doc('urn:synthetic:sbx:d')/*)", trusted: false, context =>
            context.ResourceResolver = documents
        );

        await AssertAll(results, string.Empty, "FODC0002");
        await Assert.That(documents.Calls).IsEqualTo(0);
    }

    [Test]
    [Arguments("doc#1")]
    [Arguments("doc(?)")]
    [Arguments("function-lookup(#Q{http://www.w3.org/2005/xpath-functions}doc, 1)")]
    public async Task Resource_FunctionItemOfTheModule_IsNotRequested(string item, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var documents = new CountingResolver();
        var resolver = new DynamicResolver().Add(
            Module,
            $"module namespace m = 'urn:synthetic:sbx:m'; declare function m:ref() {{ {item} }};"
        );
        var result = Run(
            $"load-xquery-module('{Module}')?functions(#Q{{urn:synthetic:sbx:m}}ref)(0)()('urn:synthetic:sbx:d')",
            resolver,
            configure: context => context.ResourceResolver = documents,
            version: XQueryVersion.V40
        );

        await Assert.That(result).IsEqualTo((string.Empty, "FODC0002"));
        await Assert.That(documents.Calls).IsEqualTo(0);
    }

    [Test]
    public async Task ExternalEntities_AreNotRead(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var documents = new CountingResolver();
        var results = Probe(
            "parse-xml('<!DOCTYPE a [<!ENTITY e SYSTEM \"urn:synthetic:sbx:e\">]><a>&amp;e;</a>', { 'trust-external': true() })",
            trusted: false,
            context =>
            {
                context.ResourceResolver = documents;
                context.AllowExternalEntities = true;
            }
        );

        foreach (var (_, code) in results)
        {
            await Assert.That(code).IsNotEqualTo(string.Empty);
        }

        await Assert.That(documents.Calls).IsEqualTo(0);
    }

    [Test]
    public async Task Files_AreNeitherReadNorWritten(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var folder = Directory.CreateTempSubdirectory("sbx-").FullName;
        try
        {
            var source = Path.Combine(folder, "in.txt");
            var target = Path.Combine(folder, "out.txt");
            await File.WriteAllTextAsync(source, "synthetic", cancellationToken);
            void Grant(XQueryEvaluationContext context) =>
                context.Inner.FileAccess = new XPathFileAccess([folder], [folder]);
            var read = $"Q{{http://expath.org/ns/file}}read-text('{source.Replace('\\', '/')}')";
            var write = $"Q{{http://expath.org/ns/file}}write-text('{target.Replace('\\', '/')}', 'x')";

            await AssertAll(Probe(read, trusted: false, Grant), string.Empty, Denied);
            await AssertAll(Probe(write, trusted: false, Grant), string.Empty, Denied);
            await Assert.That(File.Exists(target)).IsFalse();
            await AssertAll(Probe(read, trusted: true, Grant), "synthetic", string.Empty);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private static void Collections(XQueryEvaluationContext context)
    {
        context.AvailableCollections["urn:synthetic:sbx:c"] = ["urn:synthetic:sbx:member"];
        context.DefaultCollection = "urn:synthetic:sbx:c";
    }

    [Test]
    [Arguments("string-join(uri-collection('urn:synthetic:sbx:c'))")]
    [Arguments("string-join(uri-collection())")]
    public async Task Collections_AreUnknown(string expression, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await AssertAll(Probe(expression, trusted: false, Collections), string.Empty, "FODC0002");
        await AssertAll(Probe(expression, trusted: true, Collections), "urn:synthetic:sbx:member", string.Empty);
    }

    [Test]
    [Arguments("load-xquery-module('urn:synthetic:sbx:other')")]
    [Arguments("load-xquery-module('urn:synthetic:sbx:other', { 'trusted': true() })")]
    public async Task NestedLoad_DoesNotAskTheModuleResolver(string load, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var resolver = new DynamicResolver();
        var results = Probe($"count({load})", trusted: false, _ => { }, resolver);

        await AssertAll(results, string.Empty, "FODC0016");
        await Assert.That(resolver.Requests).DoesNotContain(x => x.StartsWith(Other, StringComparison.Ordinal));
    }

    [Test]
    public async Task NestedLoad_FromContent_Works(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var results = Probe(
            "load-xquery-module('urn:synthetic:sbx:c', { 'content': 'module namespace c = \"urn:synthetic:sbx:c\"; declare variable $c:v := 1;' })?variables(#Q{urn:synthetic:sbx:c}v)",
            trusted: false,
            _ => { }
        );

        await AssertAll(results, "1", string.Empty);
    }

    [Test]
    [Arguments("{ 'trusted': true() }")]
    [Arguments("{ }")]
    public async Task NestedLoad_ThroughAReturnedReference_IsRefused(
        string options,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var resolver = new DynamicResolver()
            .Add(
                Module,
                "module namespace m = 'urn:synthetic:sbx:m'; declare function m:ref() { load-xquery-module#2 };"
            )
            .Add(Other, OtherModule);
        var result = Run(
            $"load-xquery-module('{Module}')?functions(#Q{{urn:synthetic:sbx:m}}ref)(0)()('{Other}', {options})",
            resolver,
            version: XQueryVersion.V40
        );

        await Assert.That(result).IsEqualTo((string.Empty, "FODC0016"));
        await Assert.That(resolver.Requests).DoesNotContain(x => x.StartsWith(Other, StringComparison.Ordinal));
    }

    [Test]
    public async Task Transform_IsNotAvailable(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var provider = new CountingTransform();
        var results = Probe("count(transform({ 'stylesheet-text': 'synthetic' }))", trusted: false, context =>
            context.Inner.Host.Transform = provider
        );

        await AssertAll(results, string.Empty, "FOXT0001");
        await Assert.That(provider.Calls).IsEqualTo(0);
    }

    [Test]
    [Arguments("generate(1, function($x) { () }) ! name(doc('urn:synthetic:sbx:d')/*)")]
    [Arguments("index-where(generate(1, function($x) { () }), function($x) { exists(doc('urn:synthetic:sbx:d')) })")]
    public async Task Resource_LazyResult_IsNotRequested(string expression, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var documents = new CountingResolver();
        // The query reads the result after the function returned.
        var results = Probe(
            expression,
            trusted: false,
            context => context.ResourceResolver = documents,
            reader: "count"
        );

        await AssertAll(results, string.Empty, "FODC0002");
        await Assert.That(documents.Calls).IsEqualTo(0);
    }

    private sealed class CountingValidator : IXPathDocumentValidator
    {
        public int Calls { get; private set; }

        public XPathValidatedDocument? Validate(
            XmlDocumentTree document,
            XPathDocumentLoadOptions options,
            IResourceResolver? hintResolver,
            CancellationToken cancellationToken
        )
        {
            cancellationToken.ThrowIfCancellationRequested();
            Calls++;
            return null;
        }
    }

    [Test]
    public async Task DocumentValidator_IsNotAvailable(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var validator = new CountingValidator();
        var results = Probe("count(parse-xml('<a/>', { 'xsd-validation': 'strict' }))", trusted: false, context =>
            context.Inner.Host.DocumentValidator = validator
        );

        await AssertAll(results, string.Empty, "FODC0009");
        await Assert.That(validator.Calls).IsEqualTo(0);
    }

    // A function item of the caller that a function item of the module calls later reads what it read before; the code of the module beside it does not.
    [Test]
    public async Task CallerFunction_CalledByAReturnedFunction_ReadsItsResource(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var documents = new CountingResolver();
        const string module =
            "module namespace m = 'urn:synthetic:sbx:m';"
            + " declare function m:pass() { function($f) { $f() } };"
            + " declare function m:own() { function($f) { doc('urn:synthetic:sbx:own') } };";
        (string, string) Call(string name) =>
            Run(
                $"load-xquery-module('{Module}')?functions(#Q{{urn:synthetic:sbx:m}}{name})(0)()(function() {{ name(doc('urn:synthetic:sbx:d')/*) }})",
                new DynamicResolver().Add(Module, module),
                configure: context => context.ResourceResolver = documents,
                version: XQueryVersion.V40
            );

        await Assert.That(Call("pass")).IsEqualTo(("d", string.Empty));
        await Assert.That(Call("own")).IsEqualTo((string.Empty, "FODC0002"));
        await Assert.That(documents.Calls).IsEqualTo(1);
    }

    private sealed class HostFunction : XPathHostFunction
    {
        public HostFunction()
            : base(new XPathQName("urn:synthetic:sbx:host", "secret"), 0, 0) { }

        public int Calls { get; private set; }

        public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
        {
            Calls++;
            invocation.Result = XdmSequence.Create(XdmItem.FromString("host"));
            return XPathEvaluationStatus.Ok;
        }
    }

    [Test]
    [Arguments("Q{urn:synthetic:sbx:host}secret()", "FOQM0003")]
    [Arguments("if (exists(function-lookup(#Q{urn:synthetic:sbx:host}secret, 0))) then () else error()", "FOER0000")]
    public async Task HostFunction_IsNotVisible(string expression, string code, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var function = new HostFunction();
        var builder = XQueryStaticContext
            .Default.ToBuilder()
            .WithVersion(XQueryVersion.V40)
            .WithFunction(function)
            .WithModuleResolver(new DynamicResolver().Add(Module, ModuleOf(expression)));
        var query = XQueryExpression.Compile(
            $"load-xquery-module('{Module}')?functions(#Q{{urn:synthetic:sbx:m}}direct)(0)()",
            builder.Build(),
            cancellationToken
        );
        using var context = new XQueryEvaluationContext();

        var result = query.TryEvaluate(context);

        var actual = result.Status == XPathEvaluationStatus.Ok ? string.Empty : result.Diagnostic.Code.ToString();
        await Assert.That(actual).IsEqualTo(code);
        await Assert.That(function.Calls).IsEqualTo(0);
    }

    // Guard only: the engine never exposes the environment, trusted or not.
    [Test]
    public async Task EnvironmentVariables_AreEmpty(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await AssertAll(Probe("count(available-environment-variables())", trusted: false, _ => { }), "0", string.Empty);
    }

    private const string CallbackModule =
        "module namespace m = 'urn:synthetic:sbx:m'; declare function m:call($f) { $f() };"
        + " declare function m:own() { doc('urn:synthetic:sbx:d') };";

    private static string Callback(string callback) =>
        $"load-xquery-module('{Module}')?functions(#Q{{urn:synthetic:sbx:m}}call)(1)({callback})";

    // The function items of the caller keep what they reached before: the collections of the host, and no external resource.
    [Test]
    public async Task CallerFunction_KeepsItsCollections_AndReadsNoResource(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var documents = new CountingResolver();
        void Configure(XQueryEvaluationContext context)
        {
            context.ResourceResolver = documents;
            Collections(context);
        }

        var collections = Run(
            Callback("function() { string-join(uri-collection('urn:synthetic:sbx:c')) }"),
            new DynamicResolver().Add(Module, CallbackModule),
            configure: Configure,
            version: XQueryVersion.V40
        );
        var document = Run(
            Callback("function() { doc('urn:synthetic:sbx:d') }"),
            new DynamicResolver().Add(Module, CallbackModule),
            configure: Configure,
            version: XQueryVersion.V40
        );

        await Assert.That(collections).IsEqualTo(("urn:synthetic:sbx:member", string.Empty));
        await Assert.That(document).IsEqualTo((string.Empty, "FODC0002"));
        await Assert.That(documents.Calls).IsEqualTo(0);
    }

    [Test]
    public async Task Caller_KeepsItsCapabilities_AfterTheCall(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var documents = new CountingResolver();
        var (_, code) = Run(
            Callback("function() { 1 }") + ", name(doc('urn:synthetic:sbx:d')/*), uri-collection()",
            new DynamicResolver().Add(Module, CallbackModule),
            configure: context =>
            {
                context.ResourceResolver = documents;
                Collections(context);
            },
            version: XQueryVersion.V40
        );

        await Assert.That(code).IsEqualTo(string.Empty);
        await Assert.That(documents.Calls).IsEqualTo(1);
    }
}
