namespace NetEvolve.Schemas.XQuery.Tests.Unit.Compilation;

using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Compilation.QueryFixture;

/// <summary>The XQuery 3.1 language level: the XPath 3.1 grammar and function library in the body and the prolog.</summary>
public class LanguageLevel31Tests
{
    // The expression of each 3.1 construct, its value under 3.1, and the error code under 1.0 and 3.0.
    private static readonly (string Expression, string Value, string Code10, string Code30)[] Constructs =
    [
        ("map{'k':1}?k", "1", "XPST0003", "XPST0003"),
        ("map{'k':1, 'j':2}?*", "1 2", "XPST0003", "XPST0003"),
        ("string(array{1, 2}?1)", "1", "XPST0003", "XPST0003"),
        ("string([1, 2]?2)", "2", "XPST0003", "XPST0003"),
        ("string-join(([1, 2, 3]?*) ! string(.), ',')", "1,2,3", "XPST0003", "XPST0003"),
        ("string(map{'a':map{'b':5}}?a?b)", "5", "XPST0003", "XPST0003"),
        ("string(map{'k':7} ! ?k)", "7", "XPST0003", "XPST0003"),
        ("string(map{1:'x'}?(1))", "x", "XPST0003", "XPST0003"),
        ("string-join(('a', 'b') => reverse(), '')", "ba", "XPST0003", "XPST0003"),
        ("string(map{'k':1} => map:size())", "1", "XPST0003", "XPST0003"),
        ("string(array:size([1, 2]))", "2", "XPST0003", "XPST0003"),
        ("string(math:pi() gt 3)", "true", "XPST0081", "XPST0081"),
        ("string(parse-json('{\"a\":1}')?a)", "1", "XPST0003", "XPST0003"),
        ("string(array:size(array { 1 to 3 }))", "3", "XPST0003", "XPST0003"),
    ];

    public static IEnumerable<Func<(string, string, string, string)>> Cases()
    {
        foreach (var (expression, value, code10, code30) in Constructs)
        {
            yield return () => (expression, value, code10, code30);
            yield return () => ($"declare variable $v := {expression}; $v", value, code10, code30);
            yield return () => ($"declare function local:f() {{ {expression} }}; local:f()", value, code10, code30);
        }
    }

    [Test]
    [MethodDataSource(nameof(Cases))]
    public async Task Construct_UnderVersion31_Evaluates(string query, string value, string code10, string code30)
    {
        _ = (code10, code30);

        await Assert.That(Run31(query)).IsEqualTo((value, string.Empty));
    }

    [Test]
    [MethodDataSource(nameof(Cases))]
    public async Task Construct_UnderVersion10_FailsAsBefore(string query, string value, string code10, string code30)
    {
        _ = (value, code30);

        await Assert.That(Run(query).Code).IsEqualTo(code10);
    }

    [Test]
    [MethodDataSource(nameof(Cases))]
    public async Task Construct_UnderVersion30_FailsAsBefore(string query, string value, string code10, string code30)
    {
        _ = (value, code10);

        await Assert.That(RunAt(query, XQueryVersion.V30).Code).IsEqualTo(code30);
    }

    [Test]
    [Arguments("declare function local:inc($x as xs:integer) { $x + 1 }; string(1 => local:inc())", "2")]
    [Arguments("declare function local:inc($x as xs:integer) { $x + 1 }; string(1 => local:inc() => local:inc())", "3")]
    [Arguments("declare function local:m($m as map(*)) as xs:integer { $m?k }; string(local:m(map{'k':4}))", "4")]
    [Arguments(
        "declare function local:a($a as array(*)) as xs:integer { array:size($a) }; string(local:a([1, 2]))",
        "2"
    )]
    [Arguments("declare variable $m as map(*) := map{'k':1}; string($m?k)", "1")]
    [Arguments("declare variable $a as array(*) := [5, 6]; string($a?2)", "6")]
    [Arguments("declare variable $f as function(*) := function($x) { $x }; string($f(3))", "3")]
    [Arguments("declare function local:t($m as map(xs:string, xs:integer)) { $m?k }; string(local:t(map{'k':8}))", "8")]
    [Arguments("string(<a>{map{'k':1}?k}</a>)", "1")]
    [Arguments("string(<a b=\"{map{'k':2}?k}\"/>/@b)", "2")]
    [Arguments("string(<a>{[1, 2]?2}</a>)", "2")]
    [Arguments("string(<a b=\"{[3, 4]?1}\"/>/@b)", "3")]
    public async Task PrologAndConstructors_UnderVersion31_Evaluate(string query, string value) =>
        await Assert.That(Run31(query)).IsEqualTo((value, string.Empty));

    [Test]
    [Arguments("declare variable $m as map(*) := map{'k':1}; string($m?k)")]
    [Arguments("string(<a>{map{'k':1}?k}</a>)")]
    public async Task PrologAndConstructors_UnderVersion10And30_StillFail(string query)
    {
        await Assert.That(Run(query).Code).IsEqualTo("XPST0003");
        await Assert.That(RunAt(query, XQueryVersion.V30).Code).IsEqualTo("XPST0003");
    }

    [Test]
    [Arguments("xquery version \"3.1\"; 1")]
    [Arguments("xquery version \"3.0\"; 1")]
    [Arguments("xquery version \"1.0\"; 1")]
    [Arguments("xquery version \"3.1\" encoding \"utf-8\"; 1")]
    [Arguments("xquery encoding \"utf-8\"; 1")]
    public async Task VersionDeclaration_UnderVersion31_IsAccepted(string query) =>
        await Assert.That(Run31(query)).IsEqualTo(("1", string.Empty));

    [Test]
    [Arguments("xquery version \"2.0\"; 1", "XQST0031")]
    [Arguments("xquery version \"4.0\"; 1", "XQST0031")]
    [Arguments("xquery version \"\"; 1", "XQST0031")]
    [Arguments("xquery encoding \"-utf\"; 1", "XQST0087")]
    [Arguments("xquery encoding \"utf-8\" version \"3.1\"; 1", "XPST0003")]
    public async Task VersionDeclaration_UnderVersion31_Fails(string query, string code) =>
        await Assert.That(Run31(query).Code).IsEqualTo(code);

    [Test]
    [Arguments("xquery version \"3.1\"; 1", XQueryVersion.V10)]
    [Arguments("xquery version \"3.1\"; 1", XQueryVersion.V30)]
    [Arguments("xquery version \"3.0\"; 1", XQueryVersion.V10)]
    public async Task VersionDeclaration_BelowTheLevel_StillFails(string query, XQueryVersion level) =>
        await Assert.That(RunAt(query, level).Code).IsEqualTo("XQST0031");

    [Test]
    [Arguments("xquery version \"3.0\"; 1", XQueryVersion.V30)]
    [Arguments("xquery version \"1.0\"; 1", XQueryVersion.V10)]
    [Arguments("xquery version \"1.0\"; 1", XQueryVersion.V30)]
    public async Task VersionDeclaration_AtOrAboveTheLevel_IsAccepted(string query, XQueryVersion level) =>
        await Assert.That(RunAt(query, level)).IsEqualTo(("1", string.Empty));

    [Test]
    [Arguments("string(map:size(map{}))", "0")]
    [Arguments("string(array:size([]))", "0")]
    [Arguments("string(math:pi() gt 3)", "true")]
    [Arguments(
        "declare namespace map = 'urn:x:map'; string(namespace-uri-from-QName(QName('urn:x:map', 'map:a')))",
        "urn:x:map"
    )]
    public async Task PredeclaredNamespaces_UnderVersion31_Resolve(string query, string value) =>
        await Assert.That(Run31(query)).IsEqualTo((value, string.Empty));

    [Test]
    public async Task PredeclaredNamespace_RedeclaredByTheUser_Wins()
    {
        const string query =
            "declare namespace map = 'urn:x:map'; declare function map:size($x) { 'mine' }; map:size(map{})";

        await Assert.That(Run31(query)).IsEqualTo(("mine", string.Empty));
    }

    [Test]
    public async Task PredeclaredNamespaces_UnderVersion30_AreNotAdded()
    {
        await Assert.That(RunAt("string(map:size(map{}))", XQueryVersion.V30).Code).IsEqualTo("XPST0003");
        await Assert.That(RunAt("string(array:size(()))", XQueryVersion.V30).Code).IsEqualTo("XPST0081");
    }

    [Test]
    public async Task LibraryModule_UnderVersion31_IsCompiledWithTheLevelOfTheImporter()
    {
        var resolver = new Modules.InMemoryModuleResolver().Add(
            Modules.ModuleFixture.Lib,
            "lib.xq",
            Modules.ModuleFixture.Library(
                "l",
                Modules.ModuleFixture.Lib,
                "declare function l:f($m as map(*)) { $m?k };"
            )
        );
        var query =
            $"import module namespace l = \"{Modules.ModuleFixture.Lib}\" at \"lib.xq\"; string(l:f(map{{'k':'v'}}))";

        var compiled = XQueryCompiler.TryCompile(query, resolver: resolver, version: XQueryVersion.V31);

        await Assert.That(compiled.Diagnostic.Code ?? string.Empty).IsEqualTo(string.Empty);
        using var context = new XPathEvaluationContext();
        await Assert.That(Render(compiled.Program!.Evaluate(context))).IsEqualTo("v");
        await Assert.That(Modules.ModuleFixture.Run(query, resolver).Code).IsEqualTo("XPST0003");
    }

    [Test]
    public async Task PublicApi_WithVersion31_CompilesAndReportsTheVersion(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var statics = XQueryStaticContext.Default.ToBuilder().WithVersion(XQueryVersion.V31).Build();
        var expression = XQueryExpression.Compile("string(map{'k':1}?k)", statics, cancellationToken);
        using var context = new XQueryEvaluationContext();

        await Assert.That(statics.Version).IsEqualTo(XQueryVersion.V31);
        await Assert.That(expression.Version).IsEqualTo(XQueryVersion.V31);
        await Assert.That(Render(expression.Evaluate(context))).IsEqualTo("1");
        await Assert.That(XQueryStaticContext.Default.Version).IsEqualTo(XQueryVersion.V10);
    }

    [Test]
    public async Task PublicApi_WithAnUndefinedVersion_IsRejected()
    {
        var builder = XQueryStaticContext.Default.ToBuilder();

        _ = await Assert.That(() => builder.WithVersion((XQueryVersion)4)).Throws<ArgumentOutOfRangeException>();
    }

    [Test]
    public async Task V10_StaysTheDefault()
    {
        var unset = default(XQueryVersion);

        _ = await Assert.That(unset).IsEqualTo(XQueryVersion.V10);
    }

    [Test]
    public async Task Tokenize_OneArgument_UnderVersion30_RaisesXpst0017() =>
        await Assert.That(RunAt("tokenize('a b')", XQueryVersion.V30)).IsEqualTo((string.Empty, "XPST0017"));

    [Test]
    public async Task Tokenize_OneArgument_UnderVersion31_SplitsAtWhitespace() =>
        await Assert.That(Run31("string-join(tokenize(' a  b '), ',')")).IsEqualTo(("a,b", string.Empty));

    [Test]
    public async Task Tokenize_TwoArguments_UnderVersion30_Evaluates() =>
        await Assert
            .That(RunAt("string-join(tokenize('a b', ' '), ',')", XQueryVersion.V30))
            .IsEqualTo(("a,b", string.Empty));

    private const string ZNamespace = "declare namespace z = \"http://example.com/z\"; ";

    [Test]
    [Arguments(XQueryVersion.V30)]
    [Arguments(XQueryVersion.V31)]
    public async Task GeneralComparison_UntypedAtomicWithQNames_CastsToQNameInTheStaticNamespaces(
        XQueryVersion level
    ) =>
        await Assert
            .That(
                RunAt(
                    ZNamespace
                        + "declare variable $p external := xs:untypedAtomic('z:local'); "
                        + "$p = (<xs:element/>, <z:local/>, <fn:function/>)!node-name(.)",
                    level
                )
            )
            .IsEqualTo(("true", string.Empty));

    [Test]
    [Arguments(XQueryVersion.V30, "xs:untypedAtomic('z:other') = node-name(<z:local/>)", "false", "")]
    [Arguments(XQueryVersion.V31, "node-name(<z:local/>) != xs:untypedAtomic('z:other')", "true", "")]
    [Arguments(XQueryVersion.V31, "node-name(<z:local/>) = xs:untypedAtomic('z:local')", "true", "")]
    [Arguments(XQueryVersion.V31, "node-name(<z:local/>) = xs:untypedAtomic('q:local')", "", "FONS0004")]
    [Arguments(XQueryVersion.V31, "node-name(<z:local/>) = xs:untypedAtomic('1:local')", "", "FORG0001")]
    [Arguments(XQueryVersion.V30, "node-name(<z:local/>) = xs:untypedAtomic('z:local')", "true", "")]
    public async Task GeneralComparison_UntypedAtomicWithQName_ComparesOrRaisesTheCastError(
        XQueryVersion level,
        string query,
        string value,
        string code
    ) => await Assert.That(RunAt(ZNamespace + query, level)).IsEqualTo((value, code));

    [Test]
    public async Task GeneralComparison_UntypedAtomicWithQName_UnderVersion10_StaysXpty0004() =>
        await Assert
            .That(Run(ZNamespace + "xs:untypedAtomic('z:local') = node-name(<z:local/>)").Code)
            .IsEqualTo("XPTY0004");

    private static (string Value, string Code) Run31(string query) => RunAt(query, XQueryVersion.V31);

    private static (string Value, string Code) RunAt(string query, XQueryVersion level)
    {
        var compiled = XQueryCompiler.TryCompile(query, version: level);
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
