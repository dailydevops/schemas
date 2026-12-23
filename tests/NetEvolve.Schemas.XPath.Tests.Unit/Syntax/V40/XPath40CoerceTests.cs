namespace NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V40;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.FunctionItems;
using static NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V30.XPath30Dump;

/// <summary>The <c>coerce as</c> expression of XPath 4.0: the coercion rules applied explicitly.</summary>
public class XPath40CoerceTests
{
    private const string Ex = "SequenceType<Occurrence=ExactlyOne>";

    [Test]
    [Arguments("$a coerce as xs:string", "CoerceExpression(VariableReference(a) " + Ex + "(AtomicType(xs:string)))")]
    [Arguments(
        "$a castable as xs:string coerce as xs:string",
        "CoerceExpression(CastableExpression(VariableReference(a) SingleType<AllowsEmpty=False>(xs:string)) "
            + Ex
            + "(AtomicType(xs:string)))"
    )]
    [Arguments(
        "$a coerce as xs:string treat as xs:string",
        "TreatExpression(CoerceExpression(VariableReference(a) "
            + Ex
            + "(AtomicType(xs:string))) "
            + Ex
            + "(AtomicType(xs:string)))"
    )]
    [Arguments(
        "$a coerce as xs:string instance of xs:string",
        "InstanceOfExpression(CoerceExpression(VariableReference(a) "
            + Ex
            + "(AtomicType(xs:string))) "
            + Ex
            + "(AtomicType(xs:string)))"
    )]
    public async Task Parse_Coerce_FollowsTheGrammarPrecedence(string text, string expected) =>
        await Assert.That(Tree(text, XPathVersion.V40)).IsEqualTo(expected);

    [Test]
    [Arguments("$a coerce as xs:string")]
    [Arguments("1 coerce as xs:double")]
    public async Task Parse_Coerce_InVersion31_FailsWithXPST0003(string text)
    {
        var diagnostic = Diagnose(text, XPathVersion.V31);

        await Assert.That(diagnostic.QName).IsEqualTo(XPathErrorCodes.XPST0003);
    }

    [Test]
    public async Task Parse_CoerceAsAName_IsStillANameTestInVersion40() =>
        await Assert.That(Tree("coerce", XPathVersion.V40)).IsEqualTo(Tree("coerce", XPathVersion.V31));

    [Test]
    [Arguments("1 coerce as xs:double", "double:1")]
    [Arguments("(1, 2) coerce as xs:double+", "double:1, double:2")]
    [Arguments("1 coerce as xs:integer", "integer:1")]
    [Arguments("() coerce as xs:integer?", "()")]
    [Arguments("xs:untypedAtomic('3') coerce as xs:integer", "integer:3")]
    [Arguments("xs:anyURI('a') coerce as xs:string", "string:a")]
    [Arguments("((1, 2) coerce as xs:double+) instance of xs:double+", "boolean:True")]
    public async Task Evaluate_Coerce_AppliesTheCoercionRules(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("(map{'a': 1} coerce as record(a as xs:double))?a", "double:1")]
    [Arguments("((map{'a': 1} coerce as record(a as xs:double))?a) instance of xs:double", "boolean:True")]
    public async Task Evaluate_CoerceToARecordType_ConvertsTheFieldValues(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("([1, 2] coerce as array(xs:double))(2) instance of xs:double", "boolean:True")]
    [Arguments("count(([1, 2] coerce as array(xs:double))?*)", "integer:2")]
    [Arguments("(map{'x': 1, 'y': 2} coerce as map(xs:string, xs:double))?y instance of xs:double", "boolean:True")]
    [Arguments("count((map{'x': 1, 'y': 2} coerce as map(xs:string, xs:double))?*)", "integer:2")]
    [Arguments("(map{'a': 1} coerce as record(a as xs:double, b as xs:string?))?a", "double:1")]
    [Arguments(
        "Q{http://www.w3.org/2005/xpath-functions/map}size(map{'a': 1} coerce as record(a as xs:double, b as xs:string?))",
        "integer:2"
    )]
    [Arguments("(map{'a': 1} coerce as record(a as xs:double)) instance of record(a as xs:double)", "boolean:True")]
    public async Task Evaluate_CoerceToACompositeType_AppliesTheRulesRecursively(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("1 coerce as xs:string")]
    [Arguments("map{'a': 1, 'c': 2} coerce as record(a as xs:double)")]
    [Arguments("map{} coerce as record(a as xs:double)")]
    [Arguments("map{1: 1} coerce as record(a)")]
    [Arguments("map{1.2: 0, 1.2000001: 0} coerce as map(xs:float, xs:integer)")]
    [Arguments("[1, 'x'] coerce as array(xs:double)")]
    [Arguments("1 coerce as array(*)")]
    [Arguments("(1, 2) coerce as xs:integer")]
    [Arguments("() coerce as xs:integer")]
    [Arguments("map{'b': 1} coerce as record(a)")]
    public async Task Evaluate_CoerceThatCannotConvert_FailsWithXPTY0004(string expression) =>
        await Assert.That(FunctionItemFixture.Code(expression, version: XPathVersion.V40)).IsEqualTo("XPTY0004");

    private static string Run(string expression) => FunctionItemFixture.Run(expression, version: XPathVersion.V40);
}
