namespace NetEvolve.Schemas.XPath.Tests.Unit.Compilation.StaticTyping;

using System;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation.StaticTyping;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>Static typing of the context value <c>.</c> under a fixed focus (focus functions and <c>-&gt;</c>), XPath 4.0.</summary>
public class StaticTypePipelineTests
{
    private static readonly XPathStaticContext Context = XPathStaticContext
        .Default.ToBuilder()
        .WithVersion(XPathVersion.V40)
        .WithVariable(new XPathQName(string.Empty, "s"), "xs:string*")
        .WithVariable(new XPathQName(string.Empty, "e"), "element(a)")
        .WithStaticTyping()
        .Build();

    private static Expression Parse(string text) =>
        XPathParser.TryParse(text, XPathVersion.V40, 100, out var syntax, out _)
            ? syntax!
            : throw new InvalidOperationException(text);

    private static string Infer(string text) =>
        new StaticTypeInferrer(StaticTypeEnvironment.Create(Context)).Infer(Parse(text)).ToString();

    private static string Code(string text)
    {
        try
        {
            _ = Infer(text);
            return "none";
        }
        catch (XPathException exception)
        {
            return exception.Diagnostic.Code;
        }
    }

    [Test]
    [Arguments("(1, 2) -> .", "xs:integer+")]
    [Arguments("$s -> .", "xs:string*")]
    [Arguments("() -> .", "empty-sequence()")]
    [Arguments("1 -> .", "xs:integer")]
    [Arguments("(1, 2) -> count(.)", "xs:integer")]
    [Arguments("(1, 2) -> (., .)", "xs:integer+")]
    [Arguments("$s -> (. , 'a')", "xs:string+")]
    [Arguments("(fn { . })", "function(item()*) as item()*")]
    [Arguments("(fn { count(.) })", "function(item()*) as xs:integer")]
    [Arguments("fn($x as xs:integer*) { $x -> . }", "function(xs:integer*) as xs:integer*")]
    public async Task Infer_FixedFocus_TypesTheContextValueAsTheWholeSequence(string expression, string expected) =>
        await Assert.That(Infer(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("(1, 2) -> (. + 1)")]
    [Arguments("(fn { . + 1 })")]
    [Arguments("(fn { string-length() })")]
    [Arguments("(fn { a })")]
    [Arguments("(fn { child::a })")]
    [Arguments("(fn { @id })")]
    [Arguments("(fn { /a })")]
    public async Task Infer_FixedFocus_ASequenceContextValue_IsNotAStaticError(string expression) =>
        await Assert.That(Code(expression)).IsEqualTo("none");

    [Test]
    [Arguments("1 -> a", "XPTY0020")]
    [Arguments("(1, 2) -> a", "XPTY0020")]
    [Arguments("'x' -> child::a", "XPTY0020")]
    [Arguments("$s -> a", "XPTY0020")]
    [Arguments("$s -> /", "XPTY0004")]
    [Arguments("(1, 2) -> ./a", "XPTY0004")]
    public async Task Infer_Pipeline_ANonNodeContextValue_RaisesTheStaticPathError(string expression, string code) =>
        await Assert.That(Code(expression)).IsEqualTo(code);

    [Test]
    [Arguments("a", "item()*")]
    [Arguments("self::node()", "item()")]
    [Arguments("..", "item()?")]
    [Arguments("/", "item()")]
    [Arguments("//a", "item()*")]
    [Arguments("text()", "text()*")]
    [Arguments("@x", "attribute(x)?")]
    [Arguments("$e/a", "element(a)*")]
    public async Task Infer_Version40_AStepThatMayStartAtAJNode_IsNotTypedAsXNodes(
        string expression,
        string expected
    ) => await Assert.That(Infer(expression)).IsEqualTo(expected);
}
