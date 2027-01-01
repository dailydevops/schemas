namespace NetEvolve.Schemas.XPath.Tests.Unit.Compilation.StaticTyping;

using System;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation.StaticTyping;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>Static type errors for the branches of a conditional argument and for axis steps that select nothing, XPath 4.0.</summary>
public class StaticTypeConditionalArgumentTests
{
    private const string Condition = "fn:current-dateTime() eq fn:dateTime(fn:current-date(), fn:current-time())";

    private static readonly XPathStaticContext V40Context = Build(XPathVersion.V40, staticTyping: true);

    private static XPathStaticContext Build(XPathVersion version, bool staticTyping) =>
        XPathStaticContext
            .Default.ToBuilder()
            .WithVersion(version)
            .WithNamespace("fn", "http://www.w3.org/2005/xpath-functions")
            .WithStaticTyping(staticTyping)
            .Build();

    private static Expression Parse(string text, XPathVersion version) =>
        XPathParser.TryParse(text, version, 100, out var syntax, out _)
            ? syntax!
            : throw new InvalidOperationException(text);

    private static string Code(string text, XPathStaticContext? context = null)
    {
        context ??= V40Context;
        try
        {
            _ = new StaticTypeInferrer(StaticTypeEnvironment.Create(context)).Infer(Parse(text, context.Version));
            return "none";
        }
        catch (XPathException exception)
        {
            return exception.Diagnostic.Code;
        }
    }

    [Test]
    [Arguments("fn:innermost(if (" + Condition + ") then . else 1)")]
    [Arguments("fn:innermost(if (" + Condition + ") then . else fn:dateTime#2)")]
    [Arguments("fn:outermost(if (" + Condition + ") then . else 1)")]
    [Arguments("fn:outermost(if (" + Condition + ") then . else fn:dateTime#2)")]
    [Arguments("fn:has-children(if (" + Condition + ") then . else 1)")]
    [Arguments("fn:function-arity(if (" + Condition + ") then fn:dateTime#2 else ())")]
    [Arguments("fn:function-annotations(if (" + Condition + ") then fn:dateTime#2 else 1)")]
    [Arguments(
        "fn:function-lookup((if ("
            + Condition
            + ") then fn:QName('http://www.w3.org/2005/xpath-functions', 'node-name') else ()), 1)"
    )]
    [Arguments("fn:for-each-pair('a', 'b', if (" + Condition + ") then fn:concat#2 else ())")]
    [Arguments("fn:unparsed-text('http://example.org/a.txt', if (" + Condition + ") then 'utf-8' else 1)")]
    [Arguments("fn:unparsed-text-available('http://example.org/a.txt', if (" + Condition + ") then 'utf-8' else 1)")]
    [Arguments("fn:unparsed-text-lines('http://example.org/a.txt', if (" + Condition + ") then 'utf-8' else 1)")]
    [Arguments("fn:innermost((if (" + Condition + ") then . else 1))")]
    [Arguments("fn:innermost(if (" + Condition + ") then . else (if (" + Condition + ") then . else 1))")]
    public async Task Infer_ABranchOfAConditionalArgumentThatCannotConvert_IsATypeError(string expression) =>
        await Assert.That(Code(expression)).IsEqualTo("XPTY0004");

    [Test]
    [Arguments("fn:innermost(if (" + Condition + ") then . else ())")]
    [Arguments("fn:innermost(if (" + Condition + ") then . else .)")]
    [Arguments("fn:string-length(if (" + Condition + ") then 'a' else ())")]
    [Arguments("fn:abs(if (" + Condition + ") then 1 else 2.5)")]
    [Arguments("fn:has-children(if (" + Condition + ") then . else ())")]
    [Arguments("fn:unparsed-text('http://example.org/a.txt', if (" + Condition + ") then 'utf-8' else ())")]
    [Arguments("fn:unparsed-text('http://example.org/a.txt', if (" + Condition + ") then 'utf-8' else map { })")]
    [Arguments("fn:function-arity(if (" + Condition + ") then fn:dateTime#2 else fn:concat#2)")]
    public async Task Infer_EveryBranchOfAConditionalArgumentConverts_IsNotAnError(string expression) =>
        await Assert.That(Code(expression)).IsEqualTo("none");

    [Test]
    public async Task Infer_ABranchThatCannotConvert_UnderXPath31_IsUnchanged() =>
        await Assert
            .That(Code("fn:innermost(if (" + Condition + ") then . else 1)", Build(XPathVersion.V31, true)))
            .IsEqualTo("none");

    [Test]
    public async Task Infer_ABranchThatCannotConvert_WithoutStaticTyping_IsNotInferred()
    {
        var context = Build(XPathVersion.V40, staticTyping: false);

        var compiled = XPathExpression.TryCompile(
            "fn:innermost(if (true()) then . else 1)",
            context,
            XPathEngine.AllSlots
        );

        await Assert.That(compiled.Success).IsTrue().Because(compiled.Diagnostic.Code);
    }

    [Test]
    [Arguments("(if (" + Condition + ") then . else 1) ! fn:has-children()")]
    [Arguments("(if (" + Condition + ") then . else 1) ! fn:name()")]
    [Arguments("(if (" + Condition + ") then . else 1) ! fn:base-uri()")]
    [Arguments("1 ! fn:has-children()")]
    [Arguments("(if (" + Condition + ") then . else (if (" + Condition + ") then . else 1)) ! fn:has-children()")]
    public async Task Infer_AnImplicitContextArgumentThatCannotConvert_IsATypeError(string expression) =>
        await Assert.That(Code(expression)).IsEqualTo("XPTY0004");

    [Test]
    [Arguments("(if (" + Condition + ") then . else ()) ! fn:has-children()")]
    [Arguments("(if (" + Condition + ") then . else .) ! fn:has-children()")]
    [Arguments("fn:has-children()")]
    [Arguments("(1 ! (if (" + Condition + ") then . else 1)) ! fn:string()")]
    [Arguments("(if (" + Condition + ") then . else 1) ! (fn:has-children(.), 2)")]
    [Arguments("(if (" + Condition + ") then . else 1) ! (//a ! fn:has-children())")]
    [Arguments("(if (" + Condition + ") then . else 1) ! fn:string()")]
    public async Task Infer_AnImplicitContextArgumentThatConverts_IsNotAnError(string expression) =>
        await Assert.That(Code(expression)).IsEqualTo("none");

    [Test]
    public async Task Infer_AnImplicitContextArgumentThatCannotConvert_UnderXPath31_IsUnchanged() =>
        await Assert
            .That(Code("(if (" + Condition + ") then . else 1) ! fn:name()", Build(XPathVersion.V31, true)))
            .IsEqualTo("none");

    [Test]
    [Arguments("/attribute::*")]
    [Arguments("/@*")]
    [Arguments("/parent::*")]
    [Arguments("/..")]
    [Arguments("/self::*")]
    [Arguments("/self::element(a)")]
    [Arguments("//center/self::nowhere")]
    [Arguments("//center[1]/self::nowhere")]
    [Arguments("//center/child::leaf/self::nowhere")]
    public async Task Infer_AStepThatSelectsNothingFromTheRoot_IsAStaticError(string expression) =>
        await Assert.That(Code(expression)).IsEqualTo("XPST0005");

    [Test]
    [Arguments("/a")]
    [Arguments("/child::a")]
    [Arguments("/descendant::a")]
    [Arguments("/self::node()")]
    [Arguments("/self::document-node()")]
    [Arguments("/*")]
    [Arguments("//center/self::center")]
    [Arguments("//center/self::*")]
    [Arguments("//center/self::node()")]
    [Arguments("//*/self::nowhere")]
    [Arguments("//center/descendant-or-self::nowhere")]
    [Arguments("//center/(self::nowhere, self::center)")]
    public async Task Infer_AStepThatMaySelectSomething_IsNotAnError(string expression) =>
        await Assert.That(Code(expression)).IsEqualTo("none");

    [Test]
    [Arguments("/a", "item()*")]
    [Arguments("/child::a/child::b", "item()*")]
    [Arguments("/", "item()")]
    public async Task Infer_APathFromTheRoot_KeepsItsStaticTypeUnderXPath40(string expression, string expected) =>
        await Assert
            .That(
                new StaticTypeInferrer(StaticTypeEnvironment.Create(V40Context))
                    .Infer(Parse(expression, XPathVersion.V40))
                    .ToString()
            )
            .IsEqualTo(expected);
}
