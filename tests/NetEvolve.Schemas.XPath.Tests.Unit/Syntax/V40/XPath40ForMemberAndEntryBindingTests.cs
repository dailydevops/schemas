namespace NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V40;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation.StaticTyping;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.FunctionItems;
using static NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V30.XPath30Dump;

/// <summary>
/// The <c>for member</c>, <c>for key</c>, and <c>for value</c> bindings of XPath 4.0 (ForMemberBinding and ForEntryBinding).
/// </summary>
public class XPath40ForMemberAndEntryBindingTests
{
    [Test]
    [Arguments(
        "for member $m in $a return $m",
        "ForExpression(VariableBinding<Kind=Member>(m VariableReference(a)) VariableReference(m))"
    )]
    [Arguments(
        "for member $m at $p in $a return $p",
        "ForExpression(VariableBinding<Kind=Member>(m VariableReference(a) p) VariableReference(p))"
    )]
    [Arguments(
        "for key $k in $x return $k",
        "ForExpression(VariableBinding<Kind=Key>(k VariableReference(x)) VariableReference(k))"
    )]
    [Arguments(
        "for value $v in $x return $v",
        "ForExpression(VariableBinding<Kind=Value>(v VariableReference(x)) VariableReference(v))"
    )]
    [Arguments(
        "for key $k value $v in $x return $v",
        "ForExpression(VariableBinding<Kind=KeyValue>(k VariableReference(x) v) VariableReference(v))"
    )]
    [Arguments(
        "for $i in $s, member $m in $a, key $k in $x return $i",
        "ForExpression(VariableBinding(i VariableReference(s)) VariableBinding<Kind=Member>(m VariableReference(a)) VariableBinding<Kind=Key>(k VariableReference(x)) VariableReference(i))"
    )]
    public async Task Parse_MemberAndEntryBindings_InVersion40(string text, string expected) =>
        await Assert.That(Tree(text, XPathVersion.V40)).IsEqualTo(expected);

    [Test]
    [Arguments("for member $m in $a return $m")]
    [Arguments("for key $k in $x return $k")]
    [Arguments("for value $v in $x return $v")]
    [Arguments("for key $k value $v in $x return $v")]
    public async Task Parse_MemberAndEntryBindings_InVersion31_FailWithXPST0003(string text)
    {
        var diagnostic = Diagnose(text, XPathVersion.V31);

        await Assert.That(diagnostic.QName).IsEqualTo(XPathErrorCodes.XPST0003);
    }

    [Test]
    [Arguments("for member $m in [1, 2] member")]
    [Arguments("for key in $x return 1")]
    [Arguments("for value $v $w in $x return 1")]
    [Arguments("for value $v key $k in $x return 1")]
    [Arguments("for member $m, member $n in [1] return 1")]
    public async Task Parse_MalformedBindings_FailWithXPST0003(string text)
    {
        var diagnostic = Diagnose(text, XPathVersion.V40);

        await Assert.That(diagnostic.QName).IsEqualTo(XPathErrorCodes.XPST0003);
    }

    [Test]
    public async Task Parse_NamesMemberKeyAndValue_AreStillPlainNamesInVariables() =>
        await Assert
            .That(Tree("for $member in $key return $value", XPathVersion.V40))
            .IsEqualTo("ForExpression(VariableBinding(member VariableReference(key)) VariableReference(value))");

    [Test]
    [Arguments("for member $m in [1, 2, 3] return $m * 2", "integer:2, integer:4, integer:6")]
    [Arguments("for member $m in [] return $m", "()")]
    [Arguments("for member $m in [(1, 2), (), 3] return count($m)", "integer:2, integer:0, integer:1")]
    [Arguments("for member $m in [(1, 2), 3] return $m", "integer:1, integer:2, integer:3")]
    [Arguments("for member $m at $p in ['a', 'b', 'c'] return $p", "integer:1, integer:2, integer:3")]
    [Arguments("for member $m at $p in [10, 20] return $m + $p", "integer:11, integer:22")]
    [Arguments("for member $m as xs:integer in [1, 2] return $m", "integer:1, integer:2")]
    [Arguments("for member $m as xs:integer* in [(1, 2), ()] return count($m)", "integer:2, integer:0")]
    [Arguments(
        "for member $m in [1, 2], member $n in [10, 20] return $m + $n",
        "integer:11, integer:21, integer:12, integer:22"
    )]
    [Arguments("for $i in 1 to 2, member $m in [5, 6] return $i * $m", "integer:5, integer:6, integer:10, integer:12")]
    public async Task Evaluate_ForMember_IteratesTheMembersOfAnArray(string expression, string expected) =>
        await Assert.That(FunctionItemFixture.Run(expression, version: XPathVersion.V40)).IsEqualTo(expected);

    [Test]
    [Arguments("for key $k in map { 'a': 1 } return $k", "string:a")]
    [Arguments("for value $v in map { 'a': 1 } return $v", "integer:1")]
    [Arguments("for key $k value $v in map { 'a': 1 } return ($k, $v)", "string:a, integer:1")]
    [Arguments("for key $k in map {} return $k", "()")]
    [Arguments("for value $v in map {} return $v", "()")]
    [Arguments("for value $v in map { 'a': (1, 2) } return count($v)", "integer:2")]
    [Arguments("for key $k at $p in map { 'a': 1 } return $p", "integer:1")]
    [Arguments("for value $v at $p in map { 'a': 1 } return $p", "integer:1")]
    [Arguments("for key $k at $p value $v at $q in map { 'a': 1 } return ($p, $q)", "integer:1, integer:1")]
    [Arguments("for key $k as xs:string in map { 'a': 1 } return $k", "string:a")]
    [Arguments("for value $v as xs:integer* in map { 'a': (1, 2) } return $v", "integer:1, integer:2")]
    [Arguments("sum(for key $k in map { 1: 'a', 2: 'b', 3: 'c' } return $k)", "integer:6")]
    [Arguments("count(for key $k value $v at $p in map { 1: 'a', 2: 'b' } return $p)", "integer:2")]
    [Arguments("sort(for key $k value $v in map { 1: 10, 2: 20 } return $k + $v)", "integer:11, integer:22")]
    [Arguments("for member $m in [1], key $k in map { 'a': 1 } return ($m, $k)", "integer:1, string:a")]
    public async Task Evaluate_ForKeyAndValue_IterateTheEntriesOfAMap(string expression, string expected) =>
        await Assert.That(FunctionItemFixture.Run(expression, version: XPathVersion.V40)).IsEqualTo(expected);

    [Test]
    [Arguments("for member $m in ([1, 2], [3, 4]) return $m", "integer:1, integer:2, integer:3, integer:4")]
    [Arguments("for member $m at $p in ([1], [2, 3]) return $p", "integer:1, integer:2, integer:3")]
    [Arguments("for member $m in ([1, 2], []) return $m", "integer:1, integer:2")]
    [Arguments("for member $m in () return $m", "()")]
    [Arguments("for member $m as xs:integer in ([1, 2], [3]) return $m", "integer:1, integer:2, integer:3")]
    [Arguments("for key $k in (map {}, map {}) return $k", "()")]
    [Arguments("for key $k in () return $k", "()")]
    [Arguments("for key $k in ({ 1: 'a' }, { 2: 'b' }) return $k", "integer:1, integer:2")]
    [Arguments("for value $v in (map {}, map {}) return $v", "()")]
    [Arguments("for value $v in ({ 1: 'a' }, { 2: 'b' }) return $v", "string:a, string:b")]
    [Arguments("for key $k value $v in ({ 2: 3 }, { 4: 5 }) return $k * $v", "integer:6, integer:20")]
    [Arguments(
        "for key $k at $p value $v at $q in ({ 1: 1 }, { 2: 2 }) return ($p, $q)",
        "integer:1, integer:1, integer:2, integer:2"
    )]
    [Arguments("for key $k value $v in () return $k", "()")]
    public async Task Evaluate_SequencesOfArraysAndMaps_AreIteratedInFull(string expression, string expected) =>
        await Assert.That(FunctionItemFixture.Run(expression, version: XPathVersion.V40)).IsEqualTo(expected);

    [Test]
    [Arguments("for member $m as xs:double in [1, 2, 3, 4] return $m", "double:1, double:2, double:3, double:4")]
    [Arguments("for member $m as xs:double in [1, 2] return $m instance of xs:double", "boolean:True, boolean:True")]
    [Arguments("for member $m as xs:integer in [xs:untypedAtomic('7')] return $m + 1", "integer:8")]
    [Arguments("for member $m as xs:double? in [1, ()] return count($m)", "integer:1, integer:0")]
    [Arguments("for key $k as xs:double in map { 1: 'a' } return $k instance of xs:double", "boolean:True")]
    [Arguments("for value $v as xs:double in map { 'a': 1 } return $v instance of xs:double", "boolean:True")]
    [Arguments("for key $k value $v as xs:double in map { 'a': 1 } return $v instance of xs:double", "boolean:True")]
    public async Task Evaluate_DeclaredTypeOfAStructuredBinding_AppliesTheCoercionRules(
        string expression,
        string expected
    ) => await Assert.That(FunctionItemFixture.Run(expression, version: XPathVersion.V40)).IsEqualTo(expected);

    [Test]
    [Arguments("for member $m as xs:integer in [1.5] return $m")]
    [Arguments("for value $v as xs:integer in map { 'a': 'b' } return $v")]
    [Arguments("for member $m as xs:double in [(1, 2)] return $m")]
    public async Task Evaluate_CoercionOfAStructuredBindingThatFails_RaisesXPTY0004(string expression) =>
        await Assert.That(FunctionItemFixture.Code(expression, version: XPathVersion.V40)).IsEqualTo("XPTY0004");

    [Test]
    public async Task Evaluate_CastOfAnUntypedMemberThatFails_RaisesFORG0001() =>
        await Assert
            .That(
                FunctionItemFixture.Code(
                    "for member $m as xs:integer in [xs:untypedAtomic('x')] return $m",
                    version: XPathVersion.V40
                )
            )
            .IsEqualTo("FORG0001");

    [Test]
    [Arguments("for member $m in (1, 2) return $m")]
    [Arguments("for member $m in ([1], 2) return $m")]
    [Arguments("for key $k in (map { 1: 1 }, [1]) return $k")]
    [Arguments("for member $m as xs:string in ([1], [2]) return $m")]
    [Arguments("for member $m in map { 'a': 1 } return $m")]
    [Arguments("for member $m in 'abc' return $m")]
    [Arguments("for key $k in [1, 2] return $k")]
    [Arguments("for value $v in (1, 2) return $v")]
    [Arguments("for member $m as xs:string in [1] return $m")]
    [Arguments("for key $k as xs:integer in map { 'a': 1 } return $k")]
    [Arguments("for value $v as xs:string in map { 'a': 1 } return $v")]
    [Arguments("for key $k value $v as xs:string in map { 'a': 1 } return $v")]
    public async Task Evaluate_WrongInputOrDeclaredType_RaisesXPTY0004(string expression) =>
        await Assert.That(FunctionItemFixture.Code(expression, version: XPathVersion.V40)).IsEqualTo("XPTY0004");

    [Test]
    public async Task Evaluate_Bindings_AreRestoredAfterTheLoop() =>
        await Assert
            .That(
                FunctionItemFixture.Run(
                    "let $m := 'outer' return (for member $m in [1, 2] return $m, $m)",
                    version: XPathVersion.V40
                )
            )
            .IsEqualTo("integer:1, integer:2, string:outer");

    [Test]
    public async Task Evaluate_ThePositionVariable_IsNotVisibleInTheSource() =>
        await Assert
            .That(FunctionItemFixture.Code("for member $m at $p in [$p] return $m", version: XPathVersion.V40))
            .IsEqualTo("XPST0008");

    [Test]
    [Arguments(
        "for key $k as xs:string at $p value $v as xs:integer at $q in $x return 1",
        "ForExpression(VariableBinding<Kind=KeyValue>(k VariableReference(x) SequenceType<Occurrence=ExactlyOne>(AtomicType(xs:string)) p v SequenceType<Occurrence=ExactlyOne>(AtomicType(xs:integer)) q) IntegerLiteral<Lexeme=1>)"
    )]
    [Arguments(
        "for\n(: c :) member (: c :) $m in $a return 1",
        "ForExpression(VariableBinding<Kind=Member>(m VariableReference(a)) IntegerLiteral<Lexeme=1>)"
    )]
    public async Task Parse_TypedPositionalAndSpacedBindings_InVersion40(string text, string expected)
    {
        var statics = XPathStaticContext
            .Default.ToBuilder()
            .WithNamespace("xs", "http://www.w3.org/2001/XMLSchema")
            .Build();
        _ = statics;

        await Assert.That(Tree(text, XPathVersion.V40)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("for member")]
    [Arguments("for member (: open")]
    [Arguments("for keys $k in $x return 1")]
    [Arguments("for membership $k in $x return 1")]
    [Arguments("for 1member $m in $x return 1")]
    public async Task Parse_NotABindingKeyword_FailsWithXPST0003(string text)
    {
        var diagnostic = Diagnose(text, XPathVersion.V40);

        await Assert.That(diagnostic.QName).IsEqualTo(XPathErrorCodes.XPST0003);
    }

    [Test]
    [Arguments("for member $m in $a return $m", "item()*")]
    [Arguments("for key $k value $v in $x return $v", "item()*")]
    [Arguments("for member $m in [1] return 1", "xs:integer*")]
    [Arguments("for key $k value $v in map {} return 1", "xs:integer*")]
    public async Task Infer_MemberAndEntryBindings_AreZeroOrMoreOfTheBody(string text, string expected)
    {
        var statics = XPathStaticContext
            .Default.ToBuilder()
            .WithVersion(XPathVersion.V40)
            .WithNamespace("xs", "http://www.w3.org/2001/XMLSchema")
            .Build();
        _ = XPathParser.TryParse(text, XPathVersion.V40, 100, out var syntax, out _);
        var inferrer = new StaticTypeInferrer(StaticTypeEnvironment.Create(statics));
        var type = inferrer.Infer(syntax!).ToString();

        await Assert.That(type).IsEqualTo(expected);
    }
}
