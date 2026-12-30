namespace NetEvolve.Schemas.XQuery.Tests.Unit.Construction.StringConstructor;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Compilation.QueryFixture;

/// <summary>The XQuery 3.1 string constructor: <c>``[ fixed `{ expr }` fixed ]``</c>.</summary>
public class StringConstructorTests
{
    [Test]
    [Arguments("``[]``", "")]
    [Arguments("``[hello]``", "hello")]
    [Arguments("``[ a  b ]``", " a  b ")]
    [Arguments("``[line\nbreak]``", "line\nbreak")]
    public async Task FixedTextOnly_IsTheText(string query, string expected) =>
        await Assert.That(Run31(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("``[a`{1 + 1}`b]``", "a2b")]
    [Arguments("``[`{'x'}`]``", "x")]
    [Arguments("``[`{1}` and `{2}`]``", "1 and 2")]
    [Arguments("``[`{1}``{2}`]``", "12")]
    [Arguments("``[`{ 1 }``{ 2 }``{ 3 }`!]``", "123!")]
    [Arguments("``[`{'a'}`-`{'b'}`-`{'c'}`]``", "a-b-c")]
    public async Task Interpolation_IsReplacedByItsValue(string query, string expected) =>
        await Assert.That(Run31(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("``[`{}`]``", "")]
    [Arguments("``[a`{}`b]``", "ab")]
    [Arguments("``[a`{ (: only a comment :) }`b]``", "ab")]
    [Arguments("``[a`{()}`b]``", "ab")]
    public async Task EmptyInterpolation_IsTheZeroLengthString(string query, string expected) =>
        await Assert.That(Run31(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("``[`{1 to 3}`]``", "1 2 3")]
    [Arguments("``[<`{('a', 'b')}`>]``", "<a b>")]
    [Arguments("``[`{[1, 2, 3]}`]``", "1 2 3")]
    [Arguments("``[`{[1, [2, 3]]}`]``", "1 2 3")]
    [Arguments("``[`{([1, 2], 3)}`]``", "1 2 3")]
    [Arguments("``[`{(1, ())}`]``", "1")]
    [Arguments("``[`{<a>x</a>, <b>y</b>}`]``", "x y")]
    public async Task Interpolation_AtomizesAndJoinsWithASingleSpace(string query, string expected) =>
        await Assert.That(Run31(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("``[a `{ ``[b `{1}` c]`` }` d]``", "a b 1 c d")]
    [Arguments("``[`{ ``[`{ ``[x]`` }`]`` }`]``", "x")]
    [Arguments("``[`{ string-join((``[a]``, ``[b`{1}`]``), '-') }`]``", "a-b1")]
    [Arguments("``[`{ for $i in 1 to 3 return ``[<`{$i}`>]`` }`]``", "<1> <2> <3>")]
    [Arguments("``[`{ map{'k':'v'}?k }`]``", "v")]
    [Arguments("``[`{ let $m := map{'a':1,'b':2} return $m?b }`]``", "2")]
    [Arguments("``[`{ '}`' }`]``", "}`")]
    [Arguments("``[`{ '`{' }`]``", "`{")]
    [Arguments("``[`{ (: }` :) 1 }`]``", "1")]
    [Arguments("``[`{ <a>{1}</a> }`]``", "1")]
    public async Task Interpolation_ReadsAnyExpression_AndNests(string query, string expected) =>
        await Assert.That(Run31(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("``[{}]``", "{}")]
    [Arguments("``[{{}}]``", "{{}}")]
    [Arguments("``[[]]``", "[]")]
    [Arguments("``[a]b]``", "a]b")]
    [Arguments("``[a`b]``", "a`b")]
    [Arguments("``[a``b]``", "a``b")]
    [Arguments("``[`{1}`{]``", "1{")]
    [Arguments("``[ `x ]``", " `x ")]
    [Arguments("``[`{1}`}]``", "1}")]
    [Arguments("``[[x]]``", "[x]")]
    [Arguments("``[{`{1}`}]``", "{1}")]
    [Arguments("``[<a b=\"c\">&amp;</a>]``", "<a b=\"c\">&amp;</a>")]
    public async Task FixedPart_KeepsBracesBracketsAndBackticks(string query, string expected) =>
        await Assert.That(Run31(query)).IsEqualTo((expected, string.Empty));

    [Test]
    public async Task Constructor_IsAPrimaryExpression_AndBindsLikeOne()
    {
        await Assert.That(Run31("string-length(``[abc]``)")).IsEqualTo(("3", string.Empty));
        await Assert.That(Run31("``[a]`` || ``[b]``")).IsEqualTo(("ab", string.Empty));
        await Assert.That(Run31("(``[a]``, ``[b]``)[2]")).IsEqualTo(("b", string.Empty));
        await Assert.That(Run31("``[abc]`` => string-length()")).IsEqualTo(("3", string.Empty));
        await Assert.That(Run31("``[a]`` = 'a'")).IsEqualTo(("true", string.Empty));
        await Assert.That(Run31("declare variable $v := 5; ``[v=`{$v}`]``")).IsEqualTo(("v=5", string.Empty));
        await Assert
            .That(Run31("declare function local:f($x) { ``[<`{$x}`>]`` }; local:f(7)"))
            .IsEqualTo(("<7>", string.Empty));
    }

    [Test]
    public async Task Constructor_ResultIsAString()
    {
        await Assert.That(Run31("``[1]`` instance of xs:string")).IsEqualTo(("true", string.Empty));
        await Assert.That(Run31("``[`{1}`]`` instance of xs:string")).IsEqualTo(("true", string.Empty));
        await Assert.That(Run31("count(``[]``)")).IsEqualTo(("1", string.Empty));
    }

    [Test]
    [Arguments("``[abc")]
    [Arguments("``[abc]")]
    [Arguments("``[abc]`")]
    [Arguments("``[")]
    [Arguments("``[`{1}`")]
    [Arguments("``[`{1}` text")]
    [Arguments("``[`{")]
    [Arguments("``[`{1")]
    [Arguments("``[`{1}")]
    [Arguments("``[`{1]``")]
    [Arguments("``[`{ 1 + }`]``")]
    [Arguments("``[`{ 1 2 }`]``")]
    [Arguments("``[`{ (1 }`]``")]
    [Arguments("``[`{ ``[a }`]``")]
    [Arguments("``[a `{ ``[b]`` ]``")]
    [Arguments("``[abc]`` ]``")]
    [Arguments("``[`{ `{ 1 }` }`]``")]
    [Arguments("``[`{ 'a }`]``")]
    public async Task SyntaxError_IsXPST0003(string query) =>
        await Assert.That(Run31(query)).IsEqualTo((string.Empty, "XPST0003"));

    [Test]
    [Arguments("`a`")]
    [Arguments("`a{1}b`")]
    [Arguments("``")]
    [Arguments("`{1}`")]
    public async Task XPath40Template_IsNotAStringConstructor_UnderVersion31(string query) =>
        await Assert.That(Run31(query)).IsEqualTo((string.Empty, "XPST0003"));

    [Test]
    [Arguments(XQueryVersion.V10)]
    [Arguments(XQueryVersion.V30)]
    public async Task Constructor_FailsWithXPST0003_BeforeVersion31(XQueryVersion level)
    {
        await Assert.That(RunAt("``[abc]``", level)).IsEqualTo((string.Empty, "XPST0003"));
        await Assert.That(RunAt("``[a`{1}`b]``", level)).IsEqualTo((string.Empty, "XPST0003"));
        await Assert.That(RunAt("``[]``", level)).IsEqualTo((string.Empty, "XPST0003"));
        await Assert.That(RunAt("declare variable $v := ``[a]``; $v", level)).IsEqualTo((string.Empty, "XPST0003"));
    }

    [Test]
    public async Task Constructor_Atomization_OfAFunctionItem_IsAnError() =>
        await Assert.That(Run31("``[`{ concat#2 }`]``")).IsEqualTo((string.Empty, "FOTY0013"));

    [Test]
    [Arguments("`a`", XPathVersion.V31)]
    [Arguments("`a{1}b`", XPathVersion.V31)]
    [Arguments("``[a]``", XPathVersion.V31)]
    [Arguments("``[a`{1}`]``", XPathVersion.V31)]
    [Arguments("`a`", XPathVersion.V30)]
    [Arguments("``[a]``", XPathVersion.V30)]
    public async Task XPath_RejectsTheSyntax_AsBefore(string expression, XPathVersion version)
    {
        var parsed = XPathParser.TryParse(expression, version, 100, out _, out var diagnostic);

        await Assert.That(parsed).IsFalse();
        await Assert.That(diagnostic.Code).IsEqualTo("XPST0003");
    }

    [Test]
    [Arguments("`a{1}b`")]
    [Arguments("`{1 to 3}`")]
    [Arguments("`x`")]
    [Arguments("`{}`")]
    public async Task XPath40Template_StillParses(string expression)
    {
        var parsed = XPathParser.TryParse(expression, XPathVersion.V40, 100, out var syntax, out _);

        await Assert.That(parsed).IsTrue();
        await Assert.That(syntax).IsTypeOf<StringTemplateExpression>();
    }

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
