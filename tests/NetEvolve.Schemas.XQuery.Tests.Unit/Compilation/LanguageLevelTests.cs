namespace NetEvolve.Schemas.XQuery.Tests.Unit.Compilation;

using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;
using NetEvolve.Schemas.XQuery.Registration;
using NetEvolve.Schemas.XQuery.Tests.Unit.Modules;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Compilation.QueryFixture;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Modules.ModuleFixture;

/// <summary>The language level of a query: XQuery 1.0 by default, XQuery 3.0 with the XPath 3.0 grammar and functions on request.</summary>
public class LanguageLevelTests
{
    // The expression of each 3.0 construct, its value under 3.0, and the error code under 1.0.
    private static readonly (string Expression, string Value, string Code10)[] Constructs =
    [
        ("'a' || 'b'", "ab", "XPST0003"),
        ("string-join((1, 2) ! string(.), ',')", "1,2", "XPST0003"),
        ("(function($x) { $x + 1 })(1)", "2", "XPST0003"),
        ("string-join#1(('a', 'b'))", "ab", "XPST0003"),
        ("head((3, 4))", "3", "XPST0017"),
        ("string-join(('a', 'b'))", "ab", "XPST0017"),
    ];

    public static IEnumerable<Func<(string, string, string)>> Cases()
    {
        foreach (var (expression, value, code) in Constructs)
        {
            yield return () => (expression, value, code);
            yield return () => ($"declare variable $v := {expression}; $v", value, code);
            yield return () => ($"declare function local:f() {{ {expression} }}; local:f()", value, code);
        }
    }

    [Test]
    [MethodDataSource(nameof(Cases))]
    public async Task Construct_UnderVersion30_Evaluates(string query, string value, string code10)
    {
        _ = code10;

        await Assert.That(Run30(query)).IsEqualTo((value, string.Empty));
    }

    [Test]
    [MethodDataSource(nameof(Cases))]
    public async Task Construct_UnderVersion10_FailsAsBefore(string query, string value, string code10)
    {
        _ = value;

        await Assert.That(Run(query).Code).IsEqualTo(code10);
    }

    // `let` is XQuery 1.0 as well; the XQuery FLWOR handler keeps it, ahead of the let expression of XPath 3.0.
    [Test]
    [Arguments("let $a := 1 return $a + 1")]
    [Arguments("declare variable $v := let $a := 1 return $a + 1; $v")]
    [Arguments("declare function local:f() { let $a := 1 return $a + 1 }; local:f()")]
    [Arguments("let $a := 1 where $a eq 1 return $a + 1")]
    public async Task Let_UnderBothVersions_Evaluates(string query)
    {
        await Assert.That(Run30(query)).IsEqualTo(("2", string.Empty));
        await Assert.That(Run(query)).IsEqualTo(("2", string.Empty));
    }

    [Test]
    [Arguments("for $x in (2, 1) order by $x return string(element e { $x })", "1 2")]
    [Arguments("string(<a b=\"{ 1 || 2 }\">{ (1, 2) ! (. * 2) }</a>/@b)", "12")]
    [Arguments("typeswitch (1) case xs:integer return 'i' || '!' default return 'o'", "i!")]
    [Arguments("ordered { unordered { string(element { 'e' } { 'x' || 'y' }) } }", "xy")]
    [Arguments(
        "declare variable $v as xs:integer := 1; declare function local:f($a as xs:integer) as xs:integer { $a }; local:f($v)",
        "1"
    )]
    [Arguments("for $x as xs:integer in (1, 2) let $y as xs:integer := $x where $y gt 1 order by $y return $y", "2")]
    [Arguments("typeswitch (1) case $v as xs:integer return $v default return 0", "1")]
    public async Task XQueryConstructs_UnderVersion30_StillEvaluate(string query, string value) =>
        await Assert.That(Run30(query)).IsEqualTo((value, string.Empty));

    [Test]
    public async Task LibraryModule_IsCompiledWithTheLevelOfTheImporter()
    {
        var resolver = new InMemoryModuleResolver().Add(
            Lib,
            "lib.xq",
            Library("l", Lib, "declare variable $l:v := 'a' || 'b'; declare function l:f() { head(($l:v, 'c')) };")
        );
        const string query = $"import module namespace l = \"{Lib}\" at \"lib.xq\"; l:f()";

        var compiled = XQueryCompiler.TryCompile(query, resolver: resolver, version: XQueryVersion.V30);

        await Assert.That(compiled.Diagnostic.Code ?? string.Empty).IsEqualTo(string.Empty);
        using var context = new XPathEvaluationContext();
        await Assert.That(Render(compiled.Program!.Evaluate(context))).IsEqualTo("ab");
        await Assert.That(ModuleFixture.Run(query, resolver).Code).IsEqualTo("XPST0003");
    }

    [Test]
    [Arguments("xquery version \"3.0\"; 1")]
    [Arguments("xquery version \"1.0\"; 1")]
    [Arguments("xquery version \"3.0\" encoding \"utf-8\"; 1")]
    [Arguments("xquery encoding \"utf-8\"; 1")]
    [Arguments("xquery (: c :) encoding 'US-ASCII' ; 1")]
    public async Task VersionDeclaration_UnderVersion30_IsAccepted(string query) =>
        await Assert.That(Run30(query)).IsEqualTo(("1", string.Empty));

    [Test]
    [Arguments("xquery version \"3.1\"; 1", "XQST0031")]
    [Arguments("xquery version \"2.0\"; 1", "XQST0031")]
    [Arguments("xquery version \"\"; 1", "XQST0031")]
    [Arguments("xquery encoding \"-utf\"; 1", "XQST0087")]
    [Arguments("xquery encoding \"utf-8\" version \"3.0\"; 1", "XPST0003")]
    [Arguments("xquery encoding; 1", "XPST0003")]
    public async Task VersionDeclaration_UnderVersion30_Fails(string query, string code) =>
        await Assert.That(Run30(query).Code).IsEqualTo(code);

    [Test]
    [Arguments("xquery version \"3.0\"; 1", "XQST0031")]
    [Arguments("xquery encoding \"utf-8\"; 1", "XPST0003")]
    public async Task VersionDeclaration_UnderVersion10_IsUnchanged(string query, string code) =>
        await Assert.That(Run(query).Code).IsEqualTo(code);

    [Test]
    public async Task Registry_ItemWithALowestLevel_IsInvisibleBelowIt()
    {
        var registry = new StagedRegistry<string>();
        registry.Stage(static builder =>
        {
            builder.Add("always");
            builder.Add("later", since: XQueryVersion.V30);
        });

        await Assert.That(string.Join(",", registry.For(XQueryVersion.V10))).IsEqualTo("always");
        await Assert.That(registry.For(XQueryVersion.V30).Count).IsEqualTo(2);
    }

    [Test]
    public async Task PublicApi_WithVersion30_CompilesAndReportsTheVersion(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var statics = XQueryStaticContext.Default.ToBuilder().WithVersion(XQueryVersion.V30).Build();
        var expression = XQueryExpression.Compile("'a' || 'b'", statics, cancellationToken);
        using var context = new XQueryEvaluationContext();

        await Assert.That(statics.Version).IsEqualTo(XQueryVersion.V30);
        await Assert.That(expression.Version).IsEqualTo(XQueryVersion.V30);
        await Assert.That(Render(expression.Evaluate(context))).IsEqualTo("ab");
        await Assert.That(XQueryStaticContext.Default.Version).IsEqualTo(XQueryVersion.V10);
    }

    private static (string Value, string Code) Run30(string query)
    {
        var compiled = XQueryCompiler.TryCompile(query, version: XQueryVersion.V30);
        if (!compiled.Success)
        {
            return (string.Empty, compiled.Diagnostic.Code);
        }

        try
        {
            using var context = new XPathEvaluationContext();
            return (Render(compiled.Program!.Evaluate(context)), string.Empty);
        }
        catch (XPathException failure)
        {
            return (string.Empty, failure.Diagnostic.Code);
        }
    }
}
