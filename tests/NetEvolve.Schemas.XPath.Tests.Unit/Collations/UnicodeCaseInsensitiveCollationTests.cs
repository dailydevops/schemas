namespace NetEvolve.Schemas.XPath.Tests.Unit.Collations;

using System;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Collations;

/// <summary>
/// The Unicode case-insensitive collation (Functions and Operators 4.0, 5.3.4): strings compare as their lower-cased forms in the
/// codepoint collation, a match can start or end inside the code points of one lower-cased character, and the key is the lower-cased form.
/// </summary>
public class UnicodeCaseInsensitiveCollationTests
{
    private static readonly UnicodeCaseInsensitiveCollation Collation = UnicodeCaseInsensitiveCollation.Instance;

    [Test]
    public async Task Uri_IsTheOneOfTheSpecification() =>
        await Assert
            .That(Collation.Uri)
            .IsEqualTo("http://www.w3.org/2005/xpath-functions/collation/unicode-case-insensitive");

    [Test]
    public async Task Default_DoesNotKnowTheCollation_WhileXPath40Does()
    {
        await Assert.That(CollationRegistry.Default.TryResolve(Collation.Uri, null, out _)).IsFalse();
        await Assert
            .That(CollationRegistry.Default.ForVersion(XPathVersion.V31).TryResolve(Collation.Uri, null, out _))
            .IsFalse();

        var found = CollationRegistry
            .Default.ForVersion(XPathVersion.V40)
            .TryResolve(Collation.Uri, null, out var collation);

        await Assert.That(found).IsTrue();
        await Assert.That(collation).IsSameReferenceAs(Collation);
    }

    [Test]
    [Arguments("a", "A", 0)]
    [Arguments("ä", "Ä", 0)]
    [Arguments("ΣΑΣ", "σας", 0)]
    [Arguments("ΣΑΣΑ", "σασα", 0)]
    [Arguments("ΣΑΣΑ", "σας", 1)]
    [Arguments("\u0130", "i\u0307", 0)]
    [Arguments("a", "B", -1)]
    [Arguments("b", "A", 1)]
    [Arguments("bää", "BÄÄB", -1)]
    [Arguments("", "", 0)]
    [Arguments("", "a", -1)]
    [Arguments("\U00010400", "\U00010428", 0)]
    [Arguments("\uFFFD", "\U00010000", -1)]
    public async Task Compare_ComparesTheLowerCasedForms(string first, string second, int sign)
    {
        await Assert.That(Math.Sign(Collation.Compare(first, second))).IsEqualTo(sign);
        await Assert.That(Math.Sign(Collation.Compare(second, first))).IsEqualTo(-sign);
        await Assert.That(Collation.AreEqual(first, second)).IsEqualTo(sign == 0);
        if (sign == 0)
        {
            await Assert.That(Collation.GetHashCode(first)).IsEqualTo(Collation.GetHashCode(second));
        }
    }

    [Test]
    [Arguments("KÜCHE", "küche")]
    [Arguments("ΣΑΣ", "σας")]
    [Arguments("\u0130", "i\u0307")]
    public async Task TryGetCollationKey_IsTheCodepointKeyOfTheLowerCasedForm(string value, string lowerCased)
    {
        _ = Collation.TryGetCollationKey(value, out var key);
        _ = CodepointCollation.Instance.TryGetCollationKey(lowerCased, out var expected);

        await Assert.That(key.AsSpan().SequenceEqual(expected)).IsTrue();
    }

    [Test]
    [Arguments("ALPHA", "ph", 2, 2)]
    [Arguments("KÜCHE", "ü", 1, 1)]
    [Arguments("ΣΑΣ", "ΣΑς", 0, 3)]
    [Arguments("x\u0130y", "i", 1, 1)]
    [Arguments("x\u0130y", "\u0307y", 1, 2)]
    [Arguments("x\u0130y", "i\u0307", 1, 1)]
    [Arguments("abc", "", 0, 0)]
    [Arguments("\U00010400a", "a", 2, 1)]
    public async Task TryFind_TakesTheWholeCharacterOfAPartialMatch(string text, string value, int index, int length)
    {
        var found = Collation.TryFind(text, value, out var at, out var span);

        await Assert.That(found).IsTrue();
        await Assert.That(at).IsEqualTo(index);
        await Assert.That(span).IsEqualTo(length);
    }

    [Test]
    [Arguments("KÜCHE", "ue")]
    [Arguments("ΣΑΣΑ", "ΣΑΣ")]
    [Arguments("a", "ab")]
    [Arguments("\U00010400", "\uD801")]
    [Arguments("\U00010400", "\uDC28")]
    public async Task TryFind_WithoutAMatch_IsFalse(string text, string value)
    {
        await Assert.That(Collation.TryFind(text, value, out var at, out var span)).IsFalse();
        await Assert.That(at).IsEqualTo(-1);
        await Assert.That(span).IsEqualTo(0);
    }

    [Test]
    [Arguments("ΣΑΣ", "σας", true, true)]
    [Arguments("ΣΑΣ", "ΣΑ", true, false)]
    [Arguments("\u0130x", "i", true, false)]
    [Arguments("x\u0130", "\u0307", false, true)]
    [Arguments("abc", "", true, true)]
    [Arguments("ABC", "abc", true, true)]
    [Arguments("abc", "abcd", false, false)]
    public async Task StartsWithAndEndsWith_MatchTheLowerCasedForms(string text, string value, bool starts, bool ends)
    {
        await Assert.That(Collation.StartsWith(text, value)).IsEqualTo(starts);
        await Assert.That(Collation.EndsWith(text, value)).IsEqualTo(ends);
    }
}
