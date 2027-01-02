namespace NetEvolve.Schemas.XQuery.Tests.Unit.Modules;

using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XQuery.Api;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Modules.DynamicModuleFixture;

/// <summary>
/// The option rules of <c>fn:load-xquery-module</c> under XPath 4.0 (Functions and Operators 4.0, 16.3.1): the <c>content</c> option, the <c>trusted</c> option,
/// an unrecognized option name, and an empty sequence as <c>$options</c>. The levels below 4.0 keep the rules of 3.1.
/// </summary>
public class LoadXQueryModuleOptions40Tests
{
    private const string Inner = "urn:synthetic:opt:inner";
    private const string Outer = "urn:synthetic:opt:outer";
    private const string Plain = "urn:synthetic:opt:plain";

    private const string InnerModule =
        "module namespace i = 'urn:synthetic:opt:inner'; declare function i:f() { 'inner' };";

    private const string OuterModule =
        "module namespace o = 'urn:synthetic:opt:outer'; import module namespace i = 'urn:synthetic:opt:inner';"
        + " declare function o:g() { i:f() };";

    private const string PlainModule =
        "module namespace p = 'urn:synthetic:opt:plain'; declare variable $p:v := 'plain'; declare function p:f() { 'func' };";

    private static DynamicResolver Served() =>
        new DynamicResolver().Add(Inner, InnerModule).Add(Outer, OuterModule).Add(Plain, PlainModule);

    private static (string Value, string Code) Run40(string body, DynamicResolver? resolver = null) =>
        Run(body, resolver ?? Served(), version: XQueryVersion.V40);

    [Test]
    public async Task Content_LoadsTheModuleFromTheText(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var body =
            "let $m := load-xquery-module('urn:synthetic:opt:dyn', { 'content': 'module namespace d = \"urn:synthetic:opt:dyn\"; declare variable $d:value := 2 + 2;' })"
            + " return $m?variables(#Q{urn:synthetic:opt:dyn}value)";

        await Assert.That(Run40(body, new DynamicResolver())).IsEqualTo(("4", string.Empty));
    }

    [Test]
    public async Task Content_DoesNotAskTheResolver(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var resolver = Served();
        var body =
            "load-xquery-module('urn:synthetic:opt:plain', { 'content': 'module namespace p = \"urn:synthetic:opt:plain\"; declare variable $p:v := \"text\";' })"
            + "?variables(#Q{urn:synthetic:opt:plain}v)";

        await Assert.That(Run40(body, resolver)).IsEqualTo(("text", string.Empty));
        await Assert.That(resolver.Requests).IsEmpty();
    }

    [Test]
    public async Task Content_EmptyString_FallsBackToTheResolver(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(
                Run40(
                    "load-xquery-module('urn:synthetic:opt:plain', { 'content': '' })?variables(#Q{urn:synthetic:opt:plain}v)"
                )
            )
            .IsEqualTo(("plain", string.Empty));
    }

    [Test]
    public async Task Content_OfAnotherNamespace_IsNotFound(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var body =
            "load-xquery-module('urn:synthetic:opt:plain', { 'content': 'module namespace x = \"urn:synthetic:opt:other\"; declare variable $x:v := 1;' })";

        var (_, code) = Run40(body);
        await Assert.That(code).IsNotEqualTo(string.Empty);
    }

    [Test]
    public async Task Content_WithAnImport_IsRefusedWhenUntrusted(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var body =
            "load-xquery-module('urn:synthetic:opt:dyn', { 'content': 'module namespace d = \"urn:synthetic:opt:dyn\"; import module namespace i = \"urn:synthetic:opt:inner\"; declare function d:f() { 1 };' })";

        await Assert.That(Run40(body)).IsEqualTo((string.Empty, "FODC0016"));
    }

    [Test]
    public async Task Content_WithAnImport_LoadsWhenTrusted(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var body =
            "load-xquery-module('urn:synthetic:opt:dyn', { 'trusted': true(), 'content': 'module namespace d = \"urn:synthetic:opt:dyn\"; import module namespace i = \"urn:synthetic:opt:inner\"; declare function d:f() { i:f() };' })"
            + "?functions(#Q{urn:synthetic:opt:dyn}f)(0)()";

        await Assert.That(Run40(body)).IsEqualTo(("inner", string.Empty));
    }

    [Test]
    public async Task Content_UnderXQuery31_IsIgnored(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var body =
            "load-xquery-module('urn:synthetic:opt:plain', map{'content': 'module namespace p = \"urn:synthetic:opt:plain\"; declare variable $p:v := \"text\";'})('variables')(QName('urn:synthetic:opt:plain', 'v'))";

        await Assert.That(Run(body, Served())).IsEqualTo(("plain", string.Empty));
    }

    [Test]
    public async Task Untrusted_ModuleThatImportsAnother_RaisesFODC0016(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var body =
            "load-xquery-module('urn:synthetic:opt:outer')('functions')(QName('urn:synthetic:opt:outer', 'g'))(0)()";

        await Assert.That(Run40(body)).IsEqualTo((string.Empty, "FODC0016"));
    }

    [Test]
    public async Task Untrusted_WithTrustedFalse_ModuleThatImportsAnother_RaisesFODC0016(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var body = "load-xquery-module('urn:synthetic:opt:outer', { 'trusted': false() })";

        await Assert.That(Run40(body)).IsEqualTo((string.Empty, "FODC0016"));
    }

    [Test]
    public async Task Trusted_ModuleThatImportsAnother_Loads(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var body =
            "load-xquery-module('urn:synthetic:opt:outer', { 'trusted': true() })?functions(#Q{urn:synthetic:opt:outer}g)(0)()";

        await Assert.That(Run40(body)).IsEqualTo(("inner", string.Empty));
    }

    [Test]
    public async Task Untrusted_ModuleWithoutImports_Loads(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var body = "load-xquery-module('urn:synthetic:opt:plain')?functions(#Q{urn:synthetic:opt:plain}f)(0)()";

        await Assert.That(Run40(body)).IsEqualTo(("func", string.Empty));
    }

    [Test]
    public async Task Untrusted_Module_CannotLoadFurtherModules(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var resolver = Served()
            .Add(
                "urn:synthetic:opt:nested",
                "module namespace n = 'urn:synthetic:opt:nested'; declare function n:f() { load-xquery-module('urn:synthetic:opt:plain', { 'trusted': true() }) };"
            );
        var body = "load-xquery-module('urn:synthetic:opt:nested')?functions(#Q{urn:synthetic:opt:nested}f)(0)()";

        await Assert.That(Run40(body, resolver)).IsEqualTo((string.Empty, "FODC0016"));
    }

    [Test]
    [Arguments("load-xquery-module('urn:synthetic:opt:plain')", "", "FODC0016")]
    [Arguments(
        "load-xquery-module('urn:synthetic:opt:plain', { 'content': 'module namespace p = \"urn:synthetic:opt:plain\"; declare variable $p:v := \"text\";' })",
        "text",
        ""
    )]
    public async Task Untrusted_Module_MayLoadFurtherModulesFromContentOnly(
        string load,
        string value,
        string code,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var resolver = Served()
            .Add(
                "urn:synthetic:opt:nested",
                $"module namespace n = 'urn:synthetic:opt:nested'; declare variable $n:m := {load};"
            );
        var body =
            "load-xquery-module('urn:synthetic:opt:nested')?variables(#Q{urn:synthetic:opt:nested}m)?variables(#Q{urn:synthetic:opt:plain}v)";

        await Assert.That(Run40(body, resolver)).IsEqualTo((value, code));
    }

    [Test]
    public async Task Trusted_UnderXQuery31_KeepsTheModulesOfTheCaller(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var body =
            "load-xquery-module('urn:synthetic:opt:outer')('functions')(QName('urn:synthetic:opt:outer', 'g'))(0)()";

        await Assert.That(Run(body, Served())).IsEqualTo(("inner", string.Empty));
    }

    [Test]
    [Arguments("{ 'trusted': 'yes' }")]
    [Arguments("{ 'trusted': (true(), false()) }")]
    [Arguments("{ 'content': 1 }")]
    public async Task Option_OfTheWrongType_RaisesXPTY0004(string options, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(Run40($"load-xquery-module('urn:synthetic:opt:plain', {options})"))
            .IsEqualTo((string.Empty, "XPTY0004"));
    }

    [Test]
    public async Task UnrecognizedOption_RaisesXPTY0004(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(Run40("load-xquery-module('urn:synthetic:opt:plain', map{'nonexistant-option': 'ignored'})"))
            .IsEqualTo((string.Empty, "XPTY0004"));
    }

    [Test]
    public async Task UnrecognizedOption_InAnotherNamespace_IsIgnored(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(
                Run40(
                    "load-xquery-module('urn:synthetic:opt:plain', map{#Q{urn:vendor}x: 1})?variables(#Q{urn:synthetic:opt:plain}v)"
                )
            )
            .IsEqualTo(("plain", string.Empty));
    }

    [Test]
    public async Task UnrecognizedOption_UnderXQuery31_IsIgnored(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(
                Run(
                    "load-xquery-module('urn:synthetic:opt:plain', map{'nonexistant-option': 'ignored'})('variables')(QName('urn:synthetic:opt:plain', 'v'))",
                    Served()
                )
            )
            .IsEqualTo(("plain", string.Empty));
    }

    [Test]
    public async Task EmptySequenceAsOptions_LoadsTheModule(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(Run40("load-xquery-module('urn:synthetic:opt:plain', ())?variables(#Q{urn:synthetic:opt:plain}v)"))
            .IsEqualTo(("plain", string.Empty));
    }

    [Test]
    public async Task EmptySequenceAsOptions_UnderXQuery31_RaisesXPTY0004(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(Run("load-xquery-module('urn:synthetic:opt:plain', ())", Served()))
            .IsEqualTo((string.Empty, "XPTY0004"));
    }

    [Test]
    public async Task ContextValue_IsTheContextOfTheGlobals(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var resolver = Served()
            .Add(
                "urn:synthetic:opt:focus",
                "module namespace f = 'urn:synthetic:opt:focus'; declare context value as xs:integer external; declare variable $f:twice := . * 2;"
            );

        await Assert
            .That(
                Run40(
                    "load-xquery-module('urn:synthetic:opt:focus', { 'context-value': 4 })?variables(#Q{urn:synthetic:opt:focus}twice)",
                    resolver
                )
            )
            .IsEqualTo(("8", string.Empty));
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

    private const string DocModule =
        "module namespace d = 'urn:synthetic:opt:doc'; declare variable $d:g := doc('urn:synthetic:doc:g');"
        + " declare function d:f() { doc('urn:synthetic:doc:f') };";

    [Test]
    [Arguments("load-xquery-module('urn:synthetic:opt:doc')", "FODC0002", 0)]
    [Arguments("load-xquery-module('urn:synthetic:opt:doc', { 'trusted': true() })", "", 1)]
    public async Task Trusted_DecidesWhetherTheGlobalsReadExternalResources(
        string body,
        string code,
        int calls,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var documents = new CountingResolver();
        var resolver = new DynamicResolver().Add("urn:synthetic:opt:doc", DocModule);
        var (_, resultCode) = Run(
            body + "?variables(#Q{urn:synthetic:opt:doc}g) ! name(*)",
            resolver,
            configure: context => context.ResourceResolver = documents,
            version: XQueryVersion.V40
        );

        await Assert.That(resultCode).IsEqualTo(code);
        await Assert.That(documents.Calls).IsEqualTo(calls);
    }

    [Test]
    [Arguments("load-xquery-module('urn:synthetic:opt:doc')", "FODC0002", 0)]
    [Arguments("load-xquery-module('urn:synthetic:opt:doc', { 'trusted': true() })", "", 1)]
    public async Task Trusted_DecidesWhetherAFunctionReadsExternalResources(
        string body,
        string code,
        int calls,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var documents = new CountingResolver();
        var resolver = new DynamicResolver().Add(
            "urn:synthetic:opt:doc",
            "module namespace d = 'urn:synthetic:opt:doc'; declare function d:f() { doc('urn:synthetic:doc:f') };"
        );
        var (_, resultCode) = Run(
            body + "?functions(#Q{urn:synthetic:opt:doc}f)(0)() ! name(*)",
            resolver,
            configure: context => context.ResourceResolver = documents,
            version: XQueryVersion.V40
        );

        await Assert.That(resultCode).IsEqualTo(code);
        await Assert.That(documents.Calls).IsEqualTo(calls);
    }
}
