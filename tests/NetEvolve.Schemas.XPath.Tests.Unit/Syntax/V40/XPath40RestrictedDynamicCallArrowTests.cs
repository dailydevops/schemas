namespace NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V40;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Arithmetic;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Arrow;
using static NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V30.XPath30Dump;

/// <summary>XPath 4.0 accepts every form of RestrictedDynamicCall as the target of <c>=&gt;</c> and <c>=!&gt;</c>.</summary>
public class XPath40RestrictedDynamicCallArrowTests
{
    [Test]
    [Arguments("1 => fn($a) { $a }()")]
    [Arguments("1 => function($a) { $a }()")]
    [Arguments("1 => abs#1()")]
    [Arguments("1 => map { 1: 2 }()")]
    [Arguments("1 => {1: 2}()")]
    [Arguments("1 => [1]()")]
    [Arguments("1 => array { 1 }()")]
    [Arguments("1 => fn:abs#1()")]
    [Arguments("1 => Q{http://www.w3.org/2005/xpath-functions}abs#1()")]
    [Arguments("1 =!> fn($a) { $a }()")]
    [Arguments("1 =!> function($a) { $a }()")]
    [Arguments("1 =!> abs#1()")]
    [Arguments("1 =!> map { 1: 2 }()")]
    [Arguments("1 =!> {1: 2}()")]
    [Arguments("1 =!> [1]()")]
    [Arguments("1 =!> array { 1 }()")]
    public async Task Parse_RestrictedDynamicCallTarget_IsAcceptedInVersion40(string text) =>
        await Assert.That(Tree(text, XPathVersion.V40)).IsNotNull();

    [Test]
    [Arguments("1 => fn($a) { $a }()")]
    [Arguments("1 => abs#1()")]
    [Arguments("1 => map { 1: 2 }()")]
    [Arguments("1 => [1]()")]
    [Arguments("1 =!> abs#1()")]
    [Arguments("1 =!> array { 1 }()")]
    [Arguments("1 => function($a) { $a }()")]
    [Arguments("1 => {1: 2}()")]
    [Arguments("1 => fn:abs#1()")]
    [Arguments("1 => Q{http://www.w3.org/2005/xpath-functions}abs#1()")]
    public async Task Parse_RestrictedDynamicCallTarget_InVersion31_FailsWithXPST0003(string text)
    {
        var diagnostic = Diagnose(text, XPathVersion.V31);

        await Assert.That(diagnostic.QName).IsEqualTo(XPathErrorCodes.XPST0003);
    }

    [Test]
    [Arguments("1 => fn($a) { $a + 1 }()", "integer:2")]
    [Arguments("1 => function($a) { $a + 1 }()", "integer:2")]
    [Arguments("-3 => abs#1()", "integer:3")]
    [Arguments("1 => map { 1: 'x' }()", "string:x")]
    [Arguments("1 => {1: 'x'}()", "string:x")]
    [Arguments("2 => [10, 20]()", "integer:20")]
    [Arguments("2 => array { 10, 20 }()", "integer:20")]
    [Arguments("(1, 2) =!> fn($a) { $a * 2 }()", "integer:2, integer:4")]
    [Arguments("(-1, -2) =!> abs#1()", "integer:1, integer:2")]
    [Arguments("(1, 2) =!> {1: 'x', 2: 'y'}()", "string:x, string:y")]
    [Arguments("(1, 2) =!> [10, 20]()", "integer:10, integer:20")]
    public async Task Evaluate_RestrictedDynamicCallTarget_AppliesTheFunctionItem(string expression, string expected)
    {
        var compiled = ArrowFixture.TryCompile(expression, XPathVersion.V40, out _);
        using var context = new XPathEvaluationContext();

        await Assert.That(compiled).IsNotNull();
        await Assert.That(ArithmeticFixture.Describe(compiled!.Evaluate(context))).IsEqualTo(expected);
    }
}
