namespace NetEvolve.Schemas.XPath.Tests.Unit.Schema;

using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>User-defined atomic types of a schema provider in cast, castable, instance of, and constructor functions (DEF-40, #52).</summary>
public class SchemaProviderCastTests
{
    private static readonly FakeSchemaProvider Provider = new();

    private static readonly XPathStaticContext Statics = XPathStaticContext
        .Default.ToBuilder()
        .WithNamespace("ex", FakeSchemaProvider.Ns)
        .WithSchemaProvider(Provider)
        .Build();

    private static XdmSequence Run(string expression, XPathStaticContext? statics = null)
    {
        using var context = new XPathEvaluationContext();
        return XPathExpression.Compile(expression, statics ?? Statics).Evaluate(context);
    }

    private static string CompileError(string expression, XPathStaticContext? statics = null)
    {
        var result = XPathExpression.TryCompile(expression, statics ?? Statics);
        return result.Success ? string.Empty : result.Diagnostic.Code;
    }

    private static bool RunBoolean(string expression) => Run(expression)[0].TryGetBoolean(out var value) && value;

    [Test]
    public async Task Builder_SchemaProvider_RoundTripsAndDefaultsToNone()
    {
        await Assert.That(XPathStaticContext.Default.SchemaProvider).IsNull();
        await Assert.That(Statics.SchemaProvider).IsSameReferenceAs(Provider);
        await Assert.That(Statics.ToBuilder().Build().SchemaProvider).IsSameReferenceAs(Provider);
        await Assert.That(Statics.ToBuilder().WithSchemaProvider(null).Build().SchemaProvider).IsNull();
    }

    [Test]
    public async Task Cast_ValidLexical_GivesAnItemOfTheType()
    {
        var item = Run("'42' cast as ex:Percent")[0];

        await Assert.That(item.TryGetInteger(out var value)).IsTrue();
        await Assert.That(value).IsEqualTo(42);
        await Assert.That(RunBoolean("('42' cast as ex:Percent) instance of ex:Percent")).IsTrue();
    }

    [Test]
    public async Task InstanceOf_UserType_FollowsTheDerivationToBuiltInAndUserBases()
    {
        await Assert.That(RunBoolean("('5' cast as ex:SmallPercent) instance of ex:SmallPercent")).IsTrue();
        await Assert.That(RunBoolean("('5' cast as ex:SmallPercent) instance of ex:Percent")).IsTrue();
        await Assert.That(RunBoolean("('5' cast as ex:SmallPercent) instance of xs:integer")).IsTrue();
        await Assert.That(RunBoolean("('5' cast as ex:SmallPercent) instance of xs:decimal")).IsTrue();
        await Assert.That(RunBoolean("('50' cast as ex:Percent) instance of ex:SmallPercent")).IsFalse();
        await Assert.That(RunBoolean("5 instance of ex:Percent")).IsFalse();
        await Assert.That(RunBoolean("'ABC' instance of ex:Code")).IsFalse();
    }

    [Test]
    public async Task Cast_LexicalOutsideTheType_IsFORG0001()
    {
        using var context = new XPathEvaluationContext();
        var result = XPathExpression.Compile("'101' cast as ex:Percent", Statics).TryEvaluate(context);

        await Assert.That(result.Status).IsEqualTo(XPathEvaluationStatus.Error);
        await Assert.That(result.Diagnostic.Code).IsEqualTo("FORG0001");
    }

    [Test]
    public async Task Cast_NumericSource_IsCheckedAsItsCanonicalForm()
    {
        await Assert.That(RunBoolean("(7 cast as ex:Percent) instance of ex:Percent")).IsTrue();
        await Assert.That(RunBoolean("101 castable as ex:Percent")).IsFalse();
        await Assert.That(RunBoolean("7.0 castable as ex:Percent")).IsTrue();
        await Assert.That(RunBoolean("7.5 castable as ex:Percent")).IsTrue();
    }

    [Test]
    public async Task Castable_ReportsTheOutcomeWithoutRaising()
    {
        await Assert.That(RunBoolean("'42' castable as ex:Percent")).IsTrue();
        await Assert.That(RunBoolean("'101' castable as ex:Percent")).IsFalse();
        await Assert.That(RunBoolean("'x' castable as ex:Percent")).IsFalse();
        await Assert.That(RunBoolean("() castable as ex:Percent?")).IsTrue();
        await Assert.That(RunBoolean("() castable as ex:Percent")).IsFalse();
    }

    [Test]
    public async Task Cast_StringType_AppliesTheWhitespaceOfTheType()
    {
        var item = Run("'  ABC ' cast as ex:Code")[0];

        await Assert.That(item.TryGetString(out var text)).IsTrue();
        await Assert.That(text).IsEqualTo("ABC");
        await Assert.That(RunBoolean("'abc' castable as ex:Code")).IsFalse();
    }

    [Test]
    public async Task Cast_UntypedSource_IsCheckedLikeAString()
    {
        await Assert.That(RunBoolean("xs:untypedAtomic('9') castable as ex:SmallPercent")).IsTrue();
        await Assert.That(RunBoolean("xs:untypedAtomic('11') castable as ex:SmallPercent")).IsFalse();
    }

    [Test]
    public async Task Constructor_UserType_IsAFunctionOfTheTypeName()
    {
        var sum = Run("ex:Percent('7') + 1")[0];

        await Assert.That(sum.TryGetInteger(out var value)).IsTrue();
        await Assert.That(value).IsEqualTo(8);
        await Assert.That(Run("ex:Percent(())").Count).IsEqualTo(0);
        await Assert.That(RunBoolean("ex:Percent('7') instance of ex:Percent")).IsTrue();
        await Assert.That(CompileError("ex:Percent('7', '8')")).IsEqualTo("XPST0017");
    }

    [Test]
    public async Task Constructor_ValueOutsideTheType_IsFORG0001()
    {
        using var context = new XPathEvaluationContext();
        var result = XPathExpression.Compile("ex:Percent('200')", Statics).TryEvaluate(context);

        await Assert.That(result.Diagnostic.Code).IsEqualTo("FORG0001");
    }

    [Test]
    public async Task UserTypedValue_CastsOnAsItsBuiltInAncestor()
    {
        await Assert.That(Run("string(ex:Percent('7'))")[0].TryGetString(out var text)).IsTrue();
        await Assert.That(text).IsEqualTo("7");
        await Assert.That(RunBoolean("(ex:Percent('7') cast as xs:string) = '7'")).IsTrue();
        await Assert.That(RunBoolean("xs:integer(ex:Percent('7')) = 7")).IsTrue();
        await Assert.That(RunBoolean("(ex:SmallPercent('7') cast as ex:Percent) instance of ex:Percent")).IsTrue();
        await Assert.That(RunBoolean("ex:Percent('7') castable as ex:SmallPercent")).IsTrue();
        await Assert.That(RunBoolean("ex:Percent('70') castable as ex:SmallPercent")).IsFalse();
    }

    [Test]
    public async Task WithoutAProvider_UserTypeIsStillXPST0051()
    {
        var without = XPathStaticContext.Default.ToBuilder().WithNamespace("ex", FakeSchemaProvider.Ns).Build();

        await Assert.That(CompileError("'1' cast as ex:Percent", without)).IsEqualTo("XPST0051");
        await Assert.That(CompileError("'1' castable as ex:Percent", without)).IsEqualTo("XPST0051");
        await Assert.That(CompileError("1 instance of ex:Percent", without)).IsEqualTo("XPST0051");
        await Assert.That(CompileError("ex:Percent('1')", without)).IsEqualTo("XPST0017");
    }

    [Test]
    public async Task UnknownListAndCyclicTypes_AreNotInScope()
    {
        await Assert.That(CompileError("'a' cast as ex:Missing")).IsEqualTo("XPST0051");
        await Assert.That(CompileError("'a' cast as ex:Codes")).IsEqualTo("XPST0051");
        await Assert.That(CompileError("1 instance of ex:Codes")).IsEqualTo("XPST0051");
        await Assert.That(CompileError("'a' cast as ex:Loop")).IsEqualTo("XPST0051");
        await Assert.That(CompileError("'a' cast as nope:Percent")).IsEqualTo("XPST0081");
    }

    [Test]
    public async Task SchemaElementAndAttribute_StayXPST0008UntilPhaseThree() =>
        await Assert.That(CompileError("1 instance of schema-element(ex:a)")).IsEqualTo("XPST0008");

    [Test]
    public async Task Handles_AreStablePerProviderAndName()
    {
        var provider = new FakeSchemaProvider();
        var name = new XPathQName(FakeSchemaProvider.Ns, "SmallPercent");

        await Assert.That(XdmUserTypes.TryResolve(provider, name, out var first, out _)).IsTrue();
        await Assert.That(XdmUserTypes.TryResolve(provider, name, out var second, out _)).IsTrue();
        await Assert.That(XdmUserTypes.TryResolve(new FakeSchemaProvider(), name, out var other, out _)).IsTrue();

        await Assert.That(second).IsEqualTo(first);
        await Assert.That(other).IsNotEqualTo(first);
        await Assert.That(first.Value).IsGreaterThanOrEqualTo(XdmUserTypes.FirstHandle);
        await Assert.That(XdmTypes.IsDerivedFrom(first, XdmTypeId.XsInteger)).IsTrue();
        await Assert.That(XdmTypes.IsAtomic(first)).IsTrue();
        await Assert.That(XdmTypes.IsAtomic(new XdmTypeId(XdmUserTypes.FirstHandle + 100_000))).IsFalse();
    }

    [Test]
    public async Task ProviderContract_IsThreeLookups()
    {
        await Assert.That(typeof(IXPathSchemaProvider).GetMethods()).Count().IsEqualTo(3);
        await Assert.That(typeof(IXPathSchemaType).GetProperties()).Count().IsEqualTo(3);
    }
}
