namespace NetEvolve.Schemas.XPath.Tests.Unit.Schema;

using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>List and union types of a schema provider in cast, castable, and instance of (DEF-40, #52, phase 1b).</summary>
public class SchemaProviderListUnionCastTests
{
    private static readonly XPathStaticContext Statics = XPathStaticContext
        .Default.ToBuilder()
        .WithNamespace("ex", FakeSchemaProvider.Ns)
        .WithSchemaProvider(new FakeSchemaProvider())
        .Build();

    private static XdmSequence Run(string expression)
    {
        using var context = new XPathEvaluationContext();
        return XPathExpression.Compile(expression, Statics).Evaluate(context);
    }

    private static bool RunBoolean(string expression) => Run(expression)[0].TryGetBoolean(out var value) && value;

    private static string RunError(string expression)
    {
        using var context = new XPathEvaluationContext();
        var result = XPathExpression.Compile(expression, Statics).TryEvaluate(context);
        return result.Status == XPathEvaluationStatus.Error ? result.Diagnostic.Code : string.Empty;
    }

    private static string CompileError(string expression)
    {
        var result = XPathExpression.TryCompile(expression, Statics);
        return result.Success ? string.Empty : result.Diagnostic.Code;
    }

    [Test]
    public async Task ListCast_ValidTokens_GivesOneItemPerTokenTypedWithTheItemType()
    {
        var result = Run("'ABC  DEF' cast as ex:Codes");

        await Assert.That(result.Count).IsEqualTo(2);
        await Assert.That(result[0].TryGetString(out var first)).IsTrue();
        await Assert.That(first).IsEqualTo("ABC");
        await Assert.That(result[1].TryGetString(out var second)).IsTrue();
        await Assert.That(second).IsEqualTo("DEF");
        await Assert
            .That(RunBoolean("every $c in ('ABC DEF' cast as ex:Codes) satisfies $c instance of ex:Code"))
            .IsTrue();
    }

    [Test]
    public async Task ListCast_InvalidToken_IsFORG0001AndNotCastable()
    {
        await Assert.That(RunError("'ABC de' cast as ex:Codes")).IsEqualTo("FORG0001");
        await Assert.That(RunBoolean("'ABC de' castable as ex:Codes")).IsFalse();
        await Assert.That(RunBoolean("'ABC DEF' castable as ex:Codes")).IsTrue();
    }

    [Test]
    public async Task ListCast_TheWholeListIsValidatedByTheType()
    {
        await Assert.That(RunBoolean("'1 2 3' castable as ex:Percents")).IsTrue();
        await Assert.That(RunBoolean("'1 2 3 4' castable as ex:Percents")).IsFalse();
        await Assert.That(RunBoolean("'1 200' castable as ex:Percents")).IsFalse();
        await Assert.That(Run("'10   20' cast as ex:Percents").Count).IsEqualTo(2);
    }

    [Test]
    public async Task ListCast_ItemsOfAnAtomicItemTypeKeepTheItemTypeAnnotation()
    {
        await Assert.That(RunBoolean("('5 7' cast as ex:Percents)[2] instance of ex:Percent")).IsTrue();
        await Assert.That(RunBoolean("sum('5 7' cast as ex:Percents) = 12")).IsTrue();
    }

    [Test]
    public async Task ListCast_NonStringSource_IsXPTY0004()
    {
        await Assert.That(RunError("5 cast as ex:Codes")).IsEqualTo("XPTY0004");
        await Assert.That(RunBoolean("5 castable as ex:Codes")).IsFalse();
        await Assert.That(RunBoolean("xs:untypedAtomic('ABC DEF') castable as ex:Codes")).IsTrue();
    }

    [Test]
    public async Task ListCast_EmptyOperand_FollowsTheOptionalMarker()
    {
        await Assert.That(Run("() cast as ex:Codes?").Count).IsEqualTo(0);
        await Assert.That(RunError("() cast as ex:Codes")).IsEqualTo("XPTY0004");
        await Assert.That(RunBoolean("() castable as ex:Codes?")).IsTrue();
        await Assert.That(RunBoolean("() castable as ex:Codes")).IsFalse();
    }

    [Test]
    public async Task UnionCast_TriesTheMembersInOrder_FirstSuccessWins()
    {
        await Assert.That(RunBoolean("('5' cast as ex:IntFirst) instance of xs:integer")).IsTrue();
        await Assert.That(RunBoolean("('5' cast as ex:IntFirst) instance of xs:string")).IsFalse();
        await Assert.That(RunBoolean("('5' cast as ex:StrFirst) instance of xs:string")).IsTrue();
        await Assert.That(RunBoolean("('5' cast as ex:StrFirst) instance of xs:integer")).IsFalse();
        await Assert.That(RunBoolean("('x' cast as ex:IntFirst) instance of xs:string")).IsTrue();
    }

    [Test]
    public async Task UnionCast_UserDefinedMembers_GiveTheMemberAnnotation()
    {
        await Assert.That(RunBoolean("('50' cast as ex:Either) instance of ex:Percent")).IsTrue();
        await Assert.That(RunBoolean("('ABC' cast as ex:Either) instance of ex:Code")).IsTrue();
        await Assert.That(RunBoolean("('ABC' cast as ex:Either) instance of ex:Percent")).IsFalse();
        await Assert.That(RunBoolean("'abc' castable as ex:Either")).IsFalse();
        await Assert.That(RunBoolean("'500' castable as ex:Either")).IsFalse();
        await Assert.That(RunError("'abc' cast as ex:Either")).IsEqualTo("FORG0001");
    }

    [Test]
    public async Task UnionCast_NonStringSource_CastsThroughTheMembers()
    {
        await Assert.That(RunBoolean("7 castable as ex:Either")).IsTrue();
        await Assert.That(RunBoolean("(7 cast as ex:Either) instance of ex:Percent")).IsTrue();
        await Assert.That(RunBoolean("700 castable as ex:Either")).IsFalse();
    }

    [Test]
    public async Task UnionCast_NestedUnion_FlattensTheMemberOrder()
    {
        await Assert.That(RunBoolean("('ABC' cast as ex:Nested) instance of ex:Code")).IsTrue();
        await Assert.That(RunBoolean("('7' cast as ex:Nested) instance of ex:Percent")).IsTrue();
        await Assert.That(RunBoolean("('true' cast as ex:Nested) instance of xs:boolean")).IsTrue();
        await Assert.That(RunBoolean("'nope' castable as ex:Nested")).IsFalse();
    }

    [Test]
    public async Task InstanceOf_Union_MatchesTheItemsOfAnyMember()
    {
        await Assert.That(RunBoolean("('5' cast as ex:Percent) instance of ex:Either")).IsTrue();
        await Assert.That(RunBoolean("('ABC' cast as ex:Code) instance of ex:Either")).IsTrue();
        await Assert.That(RunBoolean("'ABC' instance of ex:Either")).IsFalse();
        await Assert.That(RunBoolean("5 instance of ex:IntFirst")).IsTrue();
        await Assert.That(RunBoolean("'a' instance of ex:IntFirst")).IsTrue();
        await Assert.That(RunBoolean("1.5 instance of ex:IntFirst")).IsFalse();
        await Assert.That(RunBoolean("true() instance of ex:Nested")).IsTrue();
        await Assert.That(RunBoolean("5 instance of ex:Nested")).IsFalse();
        await Assert.That(RunBoolean("(('5' cast as ex:Percent), true()) instance of ex:Nested+")).IsTrue();
    }

    [Test]
    public async Task InstanceOf_List_MatchesTheItemsOfTheItemType()
    {
        await Assert.That(RunBoolean("('ABC DEF' cast as ex:Codes) instance of ex:Codes+")).IsTrue();
        await Assert.That(RunBoolean("('5' cast as ex:Percent) instance of ex:Codes")).IsFalse();
        await Assert.That(RunBoolean("'ABC' instance of ex:Codes")).IsFalse();
    }

    [Test]
    [Arguments("'a' cast as ex:BadList")]
    [Arguments("'a' castable as ex:BadList")]
    [Arguments("1 instance of ex:BadList")]
    [Arguments("'a' cast as ex:BadUnion")]
    [Arguments("'a' castable as ex:BadUnion")]
    [Arguments("1 instance of ex:BadUnion")]
    [Arguments("'a' cast as ex:LoopUnion")]
    [Arguments("1 instance of ex:LoopUnion")]
    [Arguments("'a' cast as ex:Missing")]
    public async Task TypesTheProviderDoesNotFullyDefine_StayXPST0051(string expression) =>
        await Assert.That(CompileError(expression)).IsEqualTo("XPST0051");

    [Test]
    public async Task WithoutAProvider_ListAndUnionNamesAreStillXPST0051()
    {
        var without = XPathStaticContext.Default.ToBuilder().WithNamespace("ex", FakeSchemaProvider.Ns).Build();

        await Assert
            .That(XPathExpression.TryCompile("'a' cast as ex:Codes", without).Diagnostic.Code)
            .IsEqualTo("XPST0051");
        await Assert
            .That(XPathExpression.TryCompile("1 instance of ex:Either", without).Diagnostic.Code)
            .IsEqualTo("XPST0051");
    }
}
