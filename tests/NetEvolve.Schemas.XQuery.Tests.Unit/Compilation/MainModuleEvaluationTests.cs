namespace NetEvolve.Schemas.XQuery.Tests.Unit.Compilation;

using NetEvolve.Schemas.XQuery.Compilation;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Compilation.QueryFixture;

public class MainModuleEvaluationTests
{
    [Test]
    [Arguments("1 + 2 * 3")]
    [Arguments("(1, 2, 3)")]
    [Arguments("for $x in (1, 2, 3) return $x * 2")]
    [Arguments("for $x in (1, 2), $y in (10, 20) return $x + $y")]
    [Arguments("some $x in (1, 2, 3) satisfies $x gt 2")]
    [Arguments("every $x in (1, 2) satisfies $x gt 1")]
    [Arguments("5 instance of xs:integer")]
    [Arguments("\"a\" instance of xs:integer")]
    [Arguments("\"12\" cast as xs:integer")]
    [Arguments("\"x\" castable as xs:integer")]
    [Arguments("if (1 lt 2) then \"yes\" else \"no\"")]
    [Arguments("(1 to 6)[. mod 2 = 0]")]
    [Arguments("fn:string-join((\"a\", \"b\", \"c\"), \"-\")")]
    [Arguments("fn:count((1, 2, 3))")]
    [Arguments("1 div 0")]
    [Arguments("$undefined")]
    [Arguments("1 +")]
    public async Task BodyOnlyQuery_ReturnsWhatTheXPathEngineReturns(string expression)
    {
        var xquery = Run(expression);
        var xpath = RunXPath(expression);

        await Assert.That(xquery).IsEqualTo(xpath);
    }

    [Test]
    public async Task TryCompile_BodyOnlyQuery_KeepsModuleWithEmptyPrologAndNoVersionDeclaration()
    {
        var result = XQueryCompiler.TryCompile("1 + 1");

        await Assert.That(result.Success).IsTrue();
        await Assert.That(result.Program!.Module.VersionDeclaration).IsNull();
        await Assert.That(result.Program.Module.Prolog.Count).IsEqualTo(0);
        await Assert.That(result.Program.Source).IsEqualTo("1 + 1");
    }

    [Test]
    public async Task Compile_InvalidQuery_ThrowsWithTheDiagnosticCode()
    {
        var failure = Assert.Throws<NetEvolve.Schemas.XPath.Errors.XPathException>(() => XQueryCompiler.Compile("1 +"));

        await Assert.That(failure!.Diagnostic.Code).IsEqualTo("XPST0003");
    }

    [Test]
    public async Task TryCompile_NullQuery_Throws() =>
        _ = Assert.Throws<ArgumentNullException>(() => XQueryCompiler.TryCompile(null!));

    [Test]
    public async Task Evaluate_SameProgramTwice_ReturnsTheSameValue()
    {
        var program = XQueryCompiler.Compile("for $x in (1, 2) return $x + 1");

        using var first = new NetEvolve.Schemas.XPath.Context.XPathEvaluationContext();
        using var second = new NetEvolve.Schemas.XPath.Context.XPathEvaluationContext();

        await Assert.That(Render(program.Evaluate(first))).IsEqualTo("2 3");
        await Assert.That(Render(program.Evaluate(second))).IsEqualTo("2 3");
    }

    [Test]
    public async Task TryEvaluate_DynamicError_ReturnsTheDiagnosticAndDoesNotThrow()
    {
        var program = XQueryCompiler.Compile("1 div 0");

        using var context = new NetEvolve.Schemas.XPath.Context.XPathEvaluationContext();
        var result = program.TryEvaluate(context);

        await Assert.That(result.Status).IsEqualTo(NetEvolve.Schemas.XPath.Api.XPathEvaluationStatus.Error);
        await Assert.That(result.Diagnostic.Code).IsEqualTo("FOAR0001");
    }
}
