namespace NetEvolve.Schemas.XPath.Tests.Unit.Types.StaticTypes;

using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Tests.Unit.Schema;
using NetEvolve.Schemas.XPath.Types.StaticTypes;
using static StaticTypeCatalog;

/// <summary>The subtype relation for atomic types: the built-in hierarchy, numeric promotion, <c>xs:untypedAtomic</c>, and the types of a schema provider.</summary>
internal sealed class StaticAtomicSubtypeTests
{
    private const string Xs = "http://www.w3.org/2001/XMLSchema";

    [Test]
    [Arguments("integer", "integer", true)]
    [Arguments("integer", "decimal", true)]
    [Arguments("integer", "anyAtomicType", true)]
    [Arguments("decimal", "integer", false)]
    [Arguments("int", "integer", true)]
    [Arguments("long", "integer", true)]
    [Arguments("short", "int", true)]
    [Arguments("byte", "short", true)]
    [Arguments("byte", "decimal", true)]
    [Arguments("nonNegativeInteger", "integer", true)]
    [Arguments("positiveInteger", "nonNegativeInteger", true)]
    [Arguments("nonPositiveInteger", "integer", true)]
    [Arguments("negativeInteger", "nonPositiveInteger", true)]
    [Arguments("unsignedLong", "nonNegativeInteger", true)]
    [Arguments("unsignedByte", "unsignedShort", true)]
    [Arguments("unsignedByte", "integer", true)]
    [Arguments("integer", "int", false)]
    [Arguments("integer", "double", false)]
    [Arguments("integer", "float", false)]
    [Arguments("float", "double", false)]
    [Arguments("double", "float", false)]
    [Arguments("decimal", "double", false)]
    [Arguments("string", "string", true)]
    [Arguments("normalizedString", "string", true)]
    [Arguments("token", "normalizedString", true)]
    [Arguments("token", "string", true)]
    [Arguments("language", "token", true)]
    [Arguments("Name", "token", true)]
    [Arguments("NCName", "Name", true)]
    [Arguments("ID", "NCName", true)]
    [Arguments("IDREF", "NCName", true)]
    [Arguments("ENTITY", "NCName", true)]
    [Arguments("NMTOKEN", "token", true)]
    [Arguments("string", "normalizedString", false)]
    [Arguments("string", "anyURI", false)]
    [Arguments("anyURI", "string", false)]
    [Arguments("boolean", "anyAtomicType", true)]
    [Arguments("boolean", "integer", false)]
    [Arguments("duration", "duration", true)]
    [Arguments("yearMonthDuration", "duration", true)]
    [Arguments("dayTimeDuration", "duration", true)]
    [Arguments("duration", "dayTimeDuration", false)]
    [Arguments("yearMonthDuration", "dayTimeDuration", false)]
    [Arguments("dateTime", "date", false)]
    [Arguments("date", "dateTime", false)]
    [Arguments("dateTimeStamp", "dateTime", true)]
    [Arguments("dateTime", "dateTimeStamp", false)]
    [Arguments("time", "anyAtomicType", true)]
    [Arguments("QName", "anyAtomicType", true)]
    [Arguments("hexBinary", "base64Binary", false)]
    [Arguments("anyAtomicType", "anyAtomicType", true)]
    [Arguments("anyAtomicType", "integer", false)]
    public async Task BuiltInHierarchy_IsFollowedByDerivation(string sub, string super, bool expected) =>
        await Assert.That(Atomic(sub).IsSubtypeOf(Atomic(super))).IsEqualTo(expected);

    [Test]
    [Arguments("untypedAtomic", "untypedAtomic", true)]
    [Arguments("untypedAtomic", "anyAtomicType", true)]
    [Arguments("untypedAtomic", "string", false)]
    [Arguments("untypedAtomic", "double", false)]
    [Arguments("untypedAtomic", "decimal", false)]
    [Arguments("string", "untypedAtomic", false)]
    [Arguments("anyAtomicType", "untypedAtomic", false)]
    public async Task UntypedAtomic_IsASubtypeOfAnyAtomicTypeOnly(string sub, string super, bool expected) =>
        await Assert.That(Atomic(sub).IsSubtypeOf(Atomic(super))).IsEqualTo(expected);

    [Test]
    [Arguments("integer", "decimal", true)]
    [Arguments("integer", "float", true)]
    [Arguments("integer", "double", true)]
    [Arguments("decimal", "float", true)]
    [Arguments("decimal", "double", true)]
    [Arguments("float", "double", true)]
    [Arguments("byte", "double", true)]
    [Arguments("unsignedLong", "float", true)]
    [Arguments("float", "float", true)]
    [Arguments("double", "double", true)]
    [Arguments("double", "float", false)]
    [Arguments("double", "decimal", false)]
    [Arguments("float", "decimal", false)]
    [Arguments("float", "integer", false)]
    [Arguments("decimal", "integer", false)]
    [Arguments("anyURI", "string", true)]
    [Arguments("string", "anyURI", false)]
    [Arguments("anyURI", "token", false)]
    [Arguments("anyURI", "double", false)]
    [Arguments("string", "double", false)]
    [Arguments("boolean", "integer", false)]
    [Arguments("boolean", "double", false)]
    [Arguments("untypedAtomic", "string", false)]
    [Arguments("untypedAtomic", "double", false)]
    [Arguments("untypedAtomic", "anyAtomicType", true)]
    [Arguments("anyAtomicType", "double", false)]
    [Arguments("duration", "double", false)]
    public async Task NumericPromotion_AndUriPromotion_WidenAnAtomicType(string from, string to, bool expected) =>
        await Assert.That(Atomic(from).IsSubtypeOrPromotable(Atomic(to))).IsEqualTo(expected);

    [Test]
    public async Task NumericPromotion_AppliesToTheItemAndKeepsTheOccurrence()
    {
        await Assert
            .That(
                Atomic("integer", StaticOccurrence.ZeroOrMore)
                    .IsSubtypeOrPromotable(Atomic("double", StaticOccurrence.ZeroOrMore))
            )
            .IsTrue();
        await Assert
            .That(Atomic("integer", StaticOccurrence.ZeroOrMore).IsSubtypeOrPromotable(Atomic("double")))
            .IsFalse();
        await Assert
            .That(Atomic("integer").IsSubtypeOrPromotable(Atomic("double", StaticOccurrence.ZeroOrOne)))
            .IsTrue();
        await Assert
            .That(StaticType.Empty.IsSubtypeOrPromotable(Atomic("double", StaticOccurrence.ZeroOrOne)))
            .IsTrue();
        await Assert.That(Atomic("integer").IsSubtypeOrPromotable(Atomic("string"))).IsFalse();
    }

    [Test]
    public async Task SubtypeRelation_DoesNotPromote() =>
        await Assert.That(Atomic("integer").IsSubtypeOf(Atomic("double"))).IsFalse();

    [Test]
    [Arguments("Percent", "integer", true)]
    [Arguments("Percent", "decimal", true)]
    [Arguments("Percent", "anyAtomicType", true)]
    [Arguments("Percent", "string", false)]
    [Arguments("Percent", "Percent", true)]
    [Arguments("SmallPercent", "Percent", true)]
    [Arguments("SmallPercent", "integer", true)]
    [Arguments("Percent", "SmallPercent", false)]
    [Arguments("integer", "Percent", false)]
    [Arguments("Code", "string", true)]
    [Arguments("Code", "integer", false)]
    [Arguments("Code", "Percent", false)]
    public async Task UserDefinedAtomicType_ResolvesThroughTheSchemaProvider(string sub, string super, bool expected)
    {
        var provider = new FakeSchemaProvider();
        var left = StaticType.Of(Resolve(sub, provider), StaticOccurrence.ExactlyOne);
        var right = StaticType.Of(Resolve(super, provider), StaticOccurrence.ExactlyOne);

        await Assert.That(left.IsSubtypeOf(right)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("Percent", "double", true)]
    [Arguments("Percent", "float", true)]
    [Arguments("Code", "double", false)]
    [Arguments("Code", "anyURI", false)]
    public async Task UserDefinedAtomicType_PromotesThroughItsBuiltInAncestor(string from, string to, bool expected)
    {
        var provider = new FakeSchemaProvider();
        var left = StaticType.Of(Resolve(from, provider), StaticOccurrence.ExactlyOne);

        await Assert.That(left.IsSubtypeOrPromotable(Atomic(to))).IsEqualTo(expected);
    }

    [Test]
    [Arguments("Missing")]
    [Arguments("Codes")]
    [Arguments("Loop")]
    public async Task UserDefinedAtomicType_NotDefinedAsAnAtomicType_IsAnError(string local)
    {
        var provider = new FakeSchemaProvider();

        var exception = await Assert
            .That(() => StaticItemType.Atomic(new XPathQName(FakeSchemaProvider.Ns, local), provider))
            .Throws<XPathException>();

        await Assert.That(exception!.Diagnostic.Code).IsEqualTo("XPST0051");
    }

    [Test]
    public async Task UserDefinedAtomicType_WithoutAProvider_IsAnError()
    {
        var exception = await Assert
            .That(() => StaticItemType.Atomic(new XPathQName(FakeSchemaProvider.Ns, "Percent"), null))
            .Throws<XPathException>();

        await Assert.That(exception!.Diagnostic.Code).IsEqualTo("XPST0051");
    }

    [Test]
    public async Task UnknownBuiltInName_IsAnErrorEvenWithAProvider()
    {
        var exception = await Assert
            .That(() => StaticItemType.Atomic(new XPathQName(Xs, "nope"), new FakeSchemaProvider()))
            .Throws<XPathException>();

        await Assert.That(exception!.Diagnostic.Code).IsEqualTo("XPST0051");
    }

    [Test]
    public async Task BuiltInName_ResolvesWithoutAProvider() =>
        await Assert
            .That(
                StaticType.Of(StaticItemType.Atomic(new XPathQName(Xs, "integer"), null), StaticOccurrence.ExactlyOne)
            )
            .IsEqualTo(Atomic("integer"));

    private static StaticItemType Resolve(string local, FakeSchemaProvider provider)
    {
        var known = local is "Percent" or "SmallPercent" or "Code";
        return StaticItemType.Atomic(new XPathQName(known ? FakeSchemaProvider.Ns : Xs, local), provider);
    }
}
