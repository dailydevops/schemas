namespace NetEvolve.Schemas.XQuery.Tests.Unit.Compilation;

using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Compilation.QueryFixture;

/// <summary>The XQuery 4.0 language level (draft specification): the XPath 4.0 grammar and function library in the body and the prolog.</summary>
public class LanguageLevel40Tests
{
    // The expression of each 4.0-only construct, its value under 4.0, and the error code under 1.0, 3.0, and 3.1.
    private static readonly (string Expression, string Value, string Code)[] Constructs =
    [
        ("string(() otherwise 'd')", "d", "XPST0003"),
        ("string('a' otherwise 'd')", "a", "XPST0003"),
        ("string((fn { . + 1 })(1))", "2", "XPST0003"),
        ("string('abc' -> string-length(.))", "3", "XPST0003"),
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
    public async Task Construct_UnderVersion40_Evaluates(string query, string value, string code)
    {
        _ = code;

        await Assert.That(RunAt(query, XQueryVersion.V40)).IsEqualTo((value, string.Empty));
    }

    [Test]
    [MethodDataSource(nameof(Cases))]
    public async Task Construct_UnderVersion10_FailsAsBefore(string query, string value, string code)
    {
        _ = value;

        await Assert.That(Run(query).Code).IsEqualTo(code);
    }

    [Test]
    [MethodDataSource(nameof(Cases))]
    public async Task Construct_UnderVersion30_FailsAsBefore(string query, string value, string code)
    {
        _ = value;

        await Assert.That(RunAt(query, XQueryVersion.V30).Code).IsEqualTo(code);
    }

    [Test]
    [MethodDataSource(nameof(Cases))]
    public async Task Construct_UnderVersion31_FailsAsBefore(string query, string value, string code)
    {
        _ = value;

        await Assert.That(RunAt(query, XQueryVersion.V31).Code).IsEqualTo(code);
    }

    [Test]
    [Arguments("string(map{'k':1}?k)", "1")]
    [Arguments("string(array:size([1, 2]))", "2")]
    [Arguments("string(math:pi() gt 3)", "true")]
    [Arguments("string(parse-json('{\"a\":1}')?a)", "1")]
    [Arguments("string-join(('a', 'b') => reverse(), '')", "ba")]
    [Arguments("declare variable $m as map(*) := map{'k':1}; string($m?k)", "1")]
    [Arguments("string(<a>{map{'k':1}?k}</a>)", "1")]
    public async Task Version31Constructs_UnderVersion40_StillEvaluate(string query, string value) =>
        await Assert.That(RunAt(query, XQueryVersion.V40)).IsEqualTo((value, string.Empty));

    [Test]
    [Arguments("xquery version \"4.0\"; 1")]
    [Arguments("xquery version \"3.1\"; 1")]
    [Arguments("xquery version \"3.0\"; 1")]
    [Arguments("xquery version \"1.0\"; 1")]
    [Arguments("xquery version \"4.0\" encoding \"utf-8\"; 1")]
    [Arguments("xquery encoding \"utf-8\"; 1")]
    public async Task VersionDeclaration_UnderVersion40_IsAccepted(string query) =>
        await Assert.That(RunAt(query, XQueryVersion.V40)).IsEqualTo(("1", string.Empty));

    [Test]
    [Arguments("xquery version \"2.0\"; 1", "XQST0031")]
    [Arguments("xquery version \"4.1\"; 1", "XQST0031")]
    [Arguments("xquery version \"5.0\"; 1", "XQST0031")]
    [Arguments("xquery version \"\"; 1", "XQST0031")]
    [Arguments("xquery encoding \"-utf\"; 1", "XQST0087")]
    [Arguments("xquery encoding \"utf-8\" version \"4.0\"; 1", "XPST0003")]
    public async Task VersionDeclaration_UnderVersion40_Fails(string query, string code) =>
        await Assert.That(RunAt(query, XQueryVersion.V40).Code).IsEqualTo(code);

    [Test]
    [Arguments("xquery version \"4.0\"; 1", XQueryVersion.V10)]
    [Arguments("xquery version \"4.0\"; 1", XQueryVersion.V30)]
    [Arguments("xquery version \"4.0\"; 1", XQueryVersion.V31)]
    [Arguments("xquery version \"3.1\"; 1", XQueryVersion.V30)]
    public async Task VersionDeclaration_BelowTheLevel_StillFails(string query, XQueryVersion level) =>
        await Assert.That(RunAt(query, level).Code).IsEqualTo("XQST0031");

    [Test]
    [Arguments("string(map:size(map{}))", "0")]
    [Arguments("string(array:size([]))", "0")]
    [Arguments("string(math:pi() gt 3)", "true")]
    public async Task PredeclaredNamespaces_UnderVersion40_Resolve(string query, string value) =>
        await Assert.That(RunAt(query, XQueryVersion.V40)).IsEqualTo((value, string.Empty));

    [Test]
    [Arguments("try { 1 } catch err:FOAR0001 { 2 }", "1")]
    [Arguments("try { 1 div 0 } catch err:FOAR0001 { 2 }", "2")]
    [Arguments("declare namespace err = 'http://www.w3.org/2005/xqt-errors'; try { 1 } catch err:FOAR0001 { 2 }", "1")]
    public async Task ErrPrefix_UnderVersion40_IsPredeclared(string query, string value) =>
        await Assert.That(RunAt(query, XQueryVersion.V40)).IsEqualTo((value, string.Empty));

    [Test]
    public async Task ErrPrefix_UnderVersion40_CanBeRedeclaredByTheUser()
    {
        const string query = "declare namespace err = 'urn:x:err'; declare function err:f() { 'mine' }; err:f()";

        await Assert.That(RunAt(query, XQueryVersion.V40)).IsEqualTo(("mine", string.Empty));
    }

    [Test]
    [Arguments(XQueryVersion.V30)]
    [Arguments(XQueryVersion.V31)]
    public async Task ErrPrefix_BelowVersion40_StaysUndeclared(XQueryVersion level) =>
        await Assert.That(RunAt("try { 1 } catch err:FOAR0001 { 2 }", level).Code).IsEqualTo("XPST0081");

    [Test]
    public async Task PredeclaredNamespace_RedeclaredByTheUser_Wins()
    {
        const string query =
            "declare namespace map = 'urn:x:map'; declare function map:size($x) { 'mine' }; map:size(map{})";

        await Assert.That(RunAt(query, XQueryVersion.V40)).IsEqualTo(("mine", string.Empty));
    }

    [Test]
    public async Task LibraryModule_UnderVersion40_IsCompiledWithTheLevelOfTheImporter()
    {
        var resolver = new Modules.InMemoryModuleResolver().Add(
            Modules.ModuleFixture.Lib,
            "lib.xq",
            Modules.ModuleFixture.Library(
                "l",
                Modules.ModuleFixture.Lib,
                "declare function l:f($x) { $x otherwise 'd' };"
            )
        );
        var query = $"import module namespace l = \"{Modules.ModuleFixture.Lib}\" at \"lib.xq\"; string(l:f(()))";

        var compiled = XQueryCompiler.TryCompile(query, resolver: resolver, version: XQueryVersion.V40);

        await Assert.That(compiled.Diagnostic.Code ?? string.Empty).IsEqualTo(string.Empty);
        using var context = new XPathEvaluationContext();
        await Assert.That(Render(compiled.Program!.Evaluate(context))).IsEqualTo("d");
        await Assert.That(Modules.ModuleFixture.Run(query, resolver).Code).IsEqualTo("XPST0003");
    }

    [Test]
    public async Task PublicApi_WithVersion40_CompilesAndReportsTheVersion(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var statics = XQueryStaticContext.Default.ToBuilder().WithVersion(XQueryVersion.V40).Build();
        var expression = XQueryExpression.Compile("string(() otherwise 'd')", statics, cancellationToken);
        using var context = new XQueryEvaluationContext();

        await Assert.That(statics.Version).IsEqualTo(XQueryVersion.V40);
        await Assert.That(expression.Version).IsEqualTo(XQueryVersion.V40);
        await Assert.That(Render(expression.Evaluate(context))).IsEqualTo("d");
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

        await Assert.That(unset).IsEqualTo(XQueryVersion.V10);
        await Assert.That(XQueryStaticContext.Default.Version).IsEqualTo(XQueryVersion.V10);
    }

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
