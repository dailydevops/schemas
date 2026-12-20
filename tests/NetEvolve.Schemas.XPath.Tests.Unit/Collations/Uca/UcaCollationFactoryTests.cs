#pragma warning disable CA1054 // Collation URIs are strings of the specification, not System.Uri.
namespace NetEvolve.Schemas.XPath.Tests.Unit.Collations.Uca;

using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Collations;
using NetEvolve.Schemas.XPath.Collations.Uca;

/// <summary>
/// The collation URI of the Unicode Collation Algorithm (Functions and Operators 3.1, 5.3.3): which parameter sets this slice honors
/// exactly (they resolve), and which it refuses (FOCH0002, never a silent fallback to other behavior).
/// </summary>
public class UcaCollationFactoryTests
{
    private const string Base = "http://www.w3.org/2013/collation/UCA";

    [Test]
    [Arguments(Base + "?strength=primary")]
    [Arguments(Base + "?strength=1")]
    [Arguments(Base + "?strength=primary;caseFirst=upper")]
    [Arguments(Base + "?strength=primary;caseFirst=lower")]
    [Arguments(Base + "?strength=primary;caseFirst=off")]
    [Arguments(Base + "?strength=primary;alternate=non-ignorable")]
    [Arguments(Base + "?strength=primary;normalization=no")]
    [Arguments(Base + "?strength=primary;fallback=yes")]
    [Arguments(Base + "?strength=primary;fallback=no")]
    [Arguments(Base + "?strength=primary;caseLevel=no;numeric=no;backwards=no")]
    [Arguments(Base + "?strength=primary;maxVariable=punct")]
    [Arguments(Base + "?strength=primary;maxVariable=space")]
    [Arguments(Base + "?strength=primary;maxVariable=symbol")]
    [Arguments(Base + "?strength=primary;maxVariable=currency")]
    [Arguments(Base + "?strength=secondary")]
    [Arguments(Base + "?strength=2")]
    [Arguments(Base + "?strength=tertiary")]
    [Arguments(Base + "?strength=3")]
    [Arguments(Base)]
    [Arguments(Base + "?")]
    [Arguments(Base + "?fallback=yes")]
    [Arguments(Base + "?strength=secondary;caseFirst=upper")]
    [Arguments(Base + "?strength=tertiary;caseFirst=off;caseLevel=no")]
    [Arguments(Base + "?strength=primary;unknownparameter=x")]
    [Arguments(Base + "?strength=primary;fallback=yes;unknownparameter=x")]
    [Arguments(Base + "?strength=primary;;")]
    [Arguments(Base + "?strength=tertiary;caseFirst=upper")]
    [Arguments(Base + "?caseFirst=lower")]
    [Arguments(Base + "?strength=tertiary;caseLevel=yes")]
    [Arguments(Base + "?strength=primary;caseLevel=yes")]
    [Arguments(Base + "?strength=primary;caseLevel=yes;caseFirst=upper")]
    [Arguments(Base + "?strength=4")]
    [Arguments(Base + "?strength=quaternary")]
    [Arguments(Base + "?strength=quaternary;alternate=non-ignorable;caseLevel=no")]
    [Arguments(Base + "?strength=identical")]
    [Arguments(Base + "?strength=5")]
    [Arguments(Base + "?strength=identical;caseLevel=yes;caseFirst=upper")]
    public async Task TryCreate_SupportedParameters_ResolveToACollationNamedByTheUri(string uri)
    {
        var found = UcaCollationFactory.TryCreate(uri, out var collation);

        await Assert.That(found).IsTrue();
        await Assert.That(collation).IsNotNull();
        await Assert.That(collation!.Uri).IsEqualTo(uri);
        await Assert.That(collation.Compare("a", "a")).IsEqualTo(0);
    }

    [Test]
    [Arguments(Base + "?strength=secondary;backwards=yes")]
    [Arguments(Base + "?strength=quaternary;alternate=shifted")]
    [Arguments(Base + "?strength=identical;alternate=shifted")]
    [Arguments(Base + "?strength=identical;normalization=yes")]
    [Arguments(Base + "?strength=PRIMARY")]
    [Arguments(Base + "?strength=")]
    [Arguments(Base + "?strength")]
    [Arguments(Base + "?=primary")]
    [Arguments(Base + "?strength=primary;strength=primary")]
    [Arguments(Base + "?lang=en;strength=primary")]
    [Arguments(Base + "?lang=;strength=primary")]
    [Arguments(Base + "?strength=primary;alternate=shifted")]
    [Arguments(Base + "?strength=primary;alternate=blanked")]
    [Arguments(Base + "?strength=primary;normalization=yes")]
    [Arguments(Base + "?strength=primary;caseFirst=sideways")]
    [Arguments(Base + "?strength=primary;numeric=yes")]
    [Arguments(Base + "?strength=primary;backwards=yes")]
    [Arguments(Base + "?strength=primary;reorder=grek")]
    [Arguments(Base + "?strength=primary;version=6.2")]
    [Arguments(Base + "?strength=primary;maxVariable=other")]
    [Arguments(Base + "?strength=primary;fallback=maybe")]
    [Arguments(Base + "?strength=primary;fallback=no;unknownparameter=x")]
    [Arguments(Base + "?strength=primary&caseFirst=upper")]
    [Arguments(Base + "?strength=primary#fragment")]
    [Arguments(Base + "/extra?strength=primary")]
    [Arguments(Base + "x?strength=primary")]
    [Arguments("http://www.w3.org/2013/collation/uca?strength=primary")]
    [Arguments("https://www.w3.org/2013/collation/UCA?strength=primary")]
    [Arguments("http://www.w3.org/2005/xpath-functions/collation/codepoint")]
    [Arguments("http://www.example.com/COLLATION/NOT/SUPPORTED")]
    public async Task TryCreate_UnsupportedOrForeignUri_IsFalse(string uri)
    {
        await Assert.That(UcaCollationFactory.TryCreate(uri, out var collation)).IsFalse();
        await Assert.That(collation).IsNull();
    }

    [Test]
    [Arguments(Base + "?strength=primary", 1)]
    [Arguments(Base + "?strength=1", 1)]
    [Arguments(Base + "?strength=secondary", 2)]
    [Arguments(Base + "?strength=2", 2)]
    [Arguments(Base + "?strength=tertiary", 3)]
    [Arguments(Base + "?strength=3", 3)]
    [Arguments(Base, 3)]
    [Arguments(Base + "?", 3)]
    public async Task TryCreate_Strength_DecidesWhatCounts(string uri, int strength)
    {
        _ = UcaCollationFactory.TryCreate(uri, out var collation);

        // "a" and "A" differ at the tertiary level only, "a" and "á" from the secondary level.
        await Assert.That(collation!.AreEqual("a", "A")).IsEqualTo(strength < 3);
        await Assert.That(collation.AreEqual("a", "á")).IsEqualTo(strength < 2);
    }

    [Test]
    [NotInParallel(nameof(UcaCollationFactory))]
    public async Task TryCreate_SameUriTwice_IsTheSameInstance()
    {
        UcaCollationFactory.ClearCache();
        _ = UcaCollationFactory.TryCreate(Base + "?strength=primary;caseFirst=upper", out var first);
        _ = UcaCollationFactory.TryCreate(Base + "?strength=primary;caseFirst=upper", out var second);

        await Assert.That(second).IsSameReferenceAs(first);
    }

    [Test]
    [NotInParallel(nameof(UcaCollationFactory))]
    public async Task TryCreate_MoreUrisThanTheCacheHolds_StillResolves()
    {
        UcaCollationFactory.ClearCache();
        for (var i = 0; i < UcaCollationFactory.CacheLimit + 8; i++)
        {
            var uri = $"{Base}?strength=primary;unknownparameter={i}";

            await Assert.That(UcaCollationFactory.TryCreate(uri, out var collation)).IsTrue();
            await Assert.That(collation!.Uri).IsEqualTo(uri);
        }
    }

    [Test]
    public async Task TryCreate_NullUri_IsArgumentNullException() =>
        await Assert.That(() => UcaCollationFactory.TryCreate(null!, out _)).Throws<System.ArgumentNullException>();

    [Test]
    public async Task Default_ResolvesTheUcaUriThroughTheRegistry()
    {
        var uri = Base + "?strength=primary";

        await Assert.That(CollationRegistry.Default.TryResolve(uri, null, out var collation)).IsTrue();
        await Assert.That(collation).IsTypeOf<UcaCollation>();
    }

    [Test]
    public async Task Default_ARegisteredCollationUnderTheUcaUri_WinsOverTheBuiltIn()
    {
        var uri = Base + "?strength=primary";
        var host = new HostCollations.CaseBlind(uri);
        var registry = CollationRegistry.Default.With(host);

        await Assert.That(registry.TryResolve(uri, null, out var collation)).IsTrue();
        await Assert.That(collation).IsSameReferenceAs(host);
    }

    [Test]
    public async Task Default_UnsupportedUcaUri_IsStillFOCH0002()
    {
        await Assert
            .That(
                CollationRegistry.Default.TryResolve(
                    Base + "?strength=primary;alternate=shifted",
                    null,
                    out var collation
                )
            )
            .IsFalse();
        await Assert.That(collation).IsNull();
    }
}
