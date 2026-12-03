namespace NetEvolve.Schemas.XPath.Tests.Unit.Types;

using System;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Datatypes.Decimals;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Casting.Core;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Tests.Unit.Casting.Core;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Binding;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;
using static TypeFixture;

/// <summary>
/// <c>xs:numeric</c>, the predefined union of <c>xs:decimal</c>, <c>xs:float</c>, and <c>xs:double</c> (XPath 3.1, 2.5.1): in scope from
/// XPath 3.1 only, and never a cast target. The public entry compiles XPath 2.0 only, so the tests bind with a versioned static context.
/// </summary>
public class NumericUnionTypeTests
{
    private static readonly XPathStaticContext V31 = Statics.ToBuilder().WithVersion(XPathVersion.V31).Build();

    private static XPathStaticContext For(XPathVersion version) => Statics.ToBuilder().WithVersion(version).Build();

    // The shared fixture parses with XPath 2.0 syntax, which has no array, map, or function tests.
    private static SequenceType Parse(string type)
    {
        var text = $"() instance of {type}";
        return XPathParser.TryParse(text.AsSpan(), XPathVersion.V31, out var expression, out _)
            ? ((InstanceOfExpression)expression!).Type
            : throw new InvalidOperationException($"The test type does not parse: {type}");
    }

    private static SequenceTypeMatcher Matcher(string type, XPathStaticContext statics) =>
        SequenceTypeMatcher.Create(Parse(type), statics);

    private static bool Matches(string type, XdmItem item) => Matcher(type, V31).Matches(Seq(item));

    private static string BindCode(string type, XPathVersion version)
    {
        try
        {
            _ = Matcher(type, For(version));
            return string.Empty;
        }
        catch (XPathException exception)
        {
            return exception.Diagnostic.Code;
        }
    }

    private static string CastCode(string expression, XPathVersion version)
    {
        _ = XPathParser.TryParse(expression.AsSpan(), out var syntax, out _);
        _ = ExpressionCompiler.TryCompile(
            syntax!,
            expression,
            For(version),
            CastFixture.Registry(),
            out _,
            out var diagnostic
        );
        return diagnostic.Code;
    }

    private static XdmItem Byte => XdmItem.FromInteger(1).WithTypeId(XdmTypes.Get("byte"));

    [Test]
    public async Task Matches_DecimalFloatDoubleAndTheIntegers()
    {
        await Assert.That(Matches("xs:numeric", XdmItem.FromInteger(1))).IsTrue();
        await Assert.That(Matches("xs:numeric", XdmItem.FromDecimal(new XsdDecimal(15, 1)))).IsTrue();
        await Assert.That(Matches("xs:numeric", XdmItem.FromFloat(1f))).IsTrue();
        await Assert.That(Matches("xs:numeric", XdmItem.FromDouble(1d))).IsTrue();
        await Assert.That(Matches("xs:numeric", Byte)).IsTrue();
        await Assert.That(Matches("(xs:numeric)", XdmItem.FromInteger(1))).IsTrue();
    }

    [Test]
    public async Task Rejects_EveryOtherItem()
    {
        await Assert.That(Matches("xs:numeric", XdmItem.FromString("1"))).IsFalse();
        await Assert.That(Matches("xs:numeric", XdmItem.FromUntypedAtomic("1"))).IsFalse();
        await Assert.That(Matches("xs:numeric", XdmItem.FromBoolean(true))).IsFalse();
        await Assert.That(Matches("xs:numeric", Node("e"))).IsFalse();
        await Assert.That(Matches("xs:numeric", XdmItem.FromFunction(XdmMap.Empty))).IsFalse();
    }

    [Test]
    public async Task Occurrence_AppliesToTheUnion()
    {
        var many = Seq(XdmItem.FromInteger(1), XdmItem.FromDouble(2d));
        var mixed = Seq(XdmItem.FromInteger(1), XdmItem.FromString("a"));

        await Assert.That(Matcher("xs:numeric", V31).Matches(XdmSequence.Empty)).IsFalse();
        await Assert.That(Matcher("xs:numeric?", V31).Matches(XdmSequence.Empty)).IsTrue();
        await Assert.That(Matcher("xs:numeric+", V31).Matches(many)).IsTrue();
        await Assert.That(Matcher("xs:numeric", V31).Matches(many)).IsFalse();
        await Assert.That(Matcher("xs:numeric*", V31).Matches(mixed)).IsFalse();
    }

    [Test]
    [Arguments("xs:numeric", XPathVersion.V31, "")]
    [Arguments("xs:numeric", XPathVersion.V30, "XPST0051")]
    [Arguments("xs:numeric", XPathVersion.V20, "XPST0051")]
    [Arguments("xs:Numeric", XPathVersion.V31, "XPST0051")]
    [Arguments("numeric", XPathVersion.V31, "XPST0051")]
    [Arguments("p:numeric", XPathVersion.V31, "XPST0051")]
    [Arguments("zz:numeric", XPathVersion.V31, "XPST0081")]
    [Arguments("zz:numeric", XPathVersion.V30, "XPST0081")]
    public async Task Binding_DependsOnTheVersionAndTheExpandedName(string type, XPathVersion version, string code) =>
        await Assert.That(BindCode(type, version)).IsEqualTo(code);

    [Test]
    public async Task Numeric_InTheDefaultElementNamespace_Binds()
    {
        var statics = V31.ToBuilder().WithDefaultElementNamespace(Xs).Build();

        await Assert.That(Matcher("numeric", statics).Matches(Seq(XdmItem.FromInteger(1)))).IsTrue();
    }

    [Test]
    public async Task MapKeyType_Numeric_StaysUnknown() =>
        await Assert.That(BindCode("map(xs:numeric, item())", XPathVersion.V31)).IsEqualTo("XPST0051");

    [Test]
    [Arguments("'1' cast as xs:numeric")]
    [Arguments("'1' castable as xs:numeric")]
    [Arguments("'1' cast as xs:numeric?")]
    public async Task CastTarget_Numeric_IsXpst0080(string expression) =>
        await Assert.That(CastCode(expression, XPathVersion.V31)).IsEqualTo("XPST0080");

    [Test]
    [Arguments(XPathVersion.V20)]
    [Arguments(XPathVersion.V30)]
    public async Task CastTarget_Numeric_BeforeXPath31_IsXpst0051(XPathVersion version) =>
        await Assert.That(CastCode("'1' cast as xs:numeric", version)).IsEqualTo("XPST0051");

    private static XPathParameterType Parameter(string type) => XPathParameterType.FromSequenceType(Parse(type), V31);

    [Test]
    public async Task Parameter_Numeric_IsTheNumericItemType()
    {
        var parameter = Parameter("xs:numeric?");

        await Assert.That(parameter.ItemType).IsEqualTo(XPathItemType.Numeric);
        await Assert.That(parameter.Occurrence).IsEqualTo(Occurrence.ZeroOrOne);
        await Assert.That(parameter.AtomicTypeId).IsEqualTo(default(XdmTypeId));
    }

    [Test]
    public async Task Parameter_Numeric_KeepsTypeAndCastsUntypedAtomicToDouble()
    {
        var parameter = Parameter("xs:numeric");

        await BindingHarness.AssertConverts(
            parameter,
            XdmSequence.Create(XdmItem.FromInteger(1)),
            XdmSequence.Create(XdmItem.FromInteger(1))
        );
        await BindingHarness.AssertConverts(
            parameter,
            XdmSequence.Create(XdmItem.FromFloat(2f)),
            XdmSequence.Create(XdmItem.FromFloat(2f))
        );
        await BindingHarness.AssertConverts(
            parameter,
            XdmSequence.Create(XdmItem.FromUntypedAtomic("3")),
            XdmSequence.Create(XdmItem.FromDouble(3d))
        );
        await BindingHarness.AssertFails(parameter, XdmSequence.Create(XdmItem.FromString("a")), "XPTY0004");
        await BindingHarness.AssertFails(parameter, XdmSequence.Empty, "XPTY0004");
    }

    private static SequenceTypeInfo Info(string type) => SequenceTypeInfo.Bind(Parse(type), V31);

    [Test]
    [Arguments("xs:integer", "xs:numeric", true)]
    [Arguments("xs:decimal", "xs:numeric", true)]
    [Arguments("xs:float", "xs:numeric", true)]
    [Arguments("xs:double", "xs:numeric", true)]
    [Arguments("xs:byte", "xs:numeric", true)]
    [Arguments("xs:string", "xs:numeric", false)]
    [Arguments("xs:numeric", "xs:numeric", true)]
    [Arguments("xs:numeric", "xs:anyAtomicType", true)]
    [Arguments("xs:numeric", "xs:integer", false)]
    [Arguments("xs:numeric", "xs:double", false)]
    [Arguments("xs:numeric", "item()", true)]
    [Arguments("xs:numeric", "node()", false)]
    [Arguments("xs:numeric", "xs:numeric?", true)]
    [Arguments("xs:numeric?", "xs:numeric", false)]
    [Arguments("xs:numeric*", "xs:numeric+", false)]
    [Arguments("function(xs:numeric) as xs:integer", "function(xs:integer) as xs:numeric", true)]
    [Arguments("function(xs:integer) as xs:integer", "function(xs:numeric) as xs:integer", false)]
    public async Task Subtype_TreatsNumericAsTheUnion(string sub, string super, bool expected) =>
        await Assert.That(Info(sub).IsSubtypeOf(Info(super))).IsEqualTo(expected);

    [Test]
    public async Task Subtype_OfAMapValueOrArrayMemberType_UsesTheUnion()
    {
        await Assert.That(Info("array(xs:integer)").IsSubtypeOf(Info("array(xs:numeric)"))).IsTrue();
        await Assert.That(Info("array(xs:numeric)").IsSubtypeOf(Info("array(xs:integer)"))).IsFalse();
        await Assert.That(Info("map(xs:string, xs:double)").IsSubtypeOf(Info("map(xs:string, xs:numeric)"))).IsTrue();
    }

    [Test]
    public async Task ArrayMembersAndMapValues_AreMatchedAgainstTheUnion()
    {
        // A typed array or map type binds its member type through the shared matcher.
        await Assert.That(BindCode("array(xs:numeric)", XPathVersion.V31)).IsEqualTo(string.Empty);
        await Assert.That(BindCode("map(xs:string, xs:numeric)", XPathVersion.V31)).IsEqualTo(string.Empty);
        await Assert.That(BindCode("array(xs:numeric)", XPathVersion.V30)).IsEqualTo("XPST0051");
    }
}
