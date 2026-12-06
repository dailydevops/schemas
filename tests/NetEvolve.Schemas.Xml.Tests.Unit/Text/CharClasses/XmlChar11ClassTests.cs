namespace NetEvolve.Schemas.Xml.Tests.Unit.Text.CharClasses;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Xml.Text.CharClasses;

public class XmlChar11ClassTests
{
    // XML 1.1 (Second Edition) production 2: Char.
    private static bool ExpectedChar11(int cp) =>
        (cp >= 0x1 && cp <= 0xD7FF) || (cp >= 0xE000 && cp <= 0xFFFD) || (cp >= 0x10000 && cp <= 0x10FFFF);

    // XML 1.1 RestrictedChar.
    private static bool ExpectedRestricted(int cp) =>
        (cp >= 0x1 && cp <= 0x8)
        || cp is 0xB or 0xC
        || (cp >= 0xE && cp <= 0x1F)
        || (cp >= 0x7F && cp <= 0x84)
        || (cp >= 0x86 && cp <= 0x9F);

    // XML 1.1 NameStartChar (same text as XML 1.0 Fifth Edition production 4).
    private static readonly (int Lo, int Hi)[] NameStartRanges =
    [
        (':', ':'),
        ('A', 'Z'),
        ('_', '_'),
        ('a', 'z'),
        (0xC0, 0xD6),
        (0xD8, 0xF6),
        (0xF8, 0x2FF),
        (0x370, 0x37D),
        (0x37F, 0x1FFF),
        (0x200C, 0x200D),
        (0x2070, 0x218F),
        (0x2C00, 0x2FEF),
        (0x3001, 0xD7FF),
        (0xF900, 0xFDCF),
        (0xFDF0, 0xFFFD),
        (0x10000, 0xEFFFF),
    ];

    // XML 1.1 NameChar extras.
    private static readonly (int Lo, int Hi)[] NameExtraRanges =
    [
        ('-', '-'),
        ('.', '.'),
        ('0', '9'),
        (0xB7, 0xB7),
        (0x300, 0x36F),
        (0x203F, 0x2040),
    ];

    private static bool In((int Lo, int Hi)[] ranges, int cp)
    {
        foreach (var (lo, hi) in ranges)
        {
            if (cp >= lo && cp <= hi)
            {
                return true;
            }
        }

        return false;
    }

    [Test]
    public async Task IsChar11_Int_MatchesProductionForEveryCodePoint()
    {
        var failures = new List<string>();
        for (var cp = -1; cp <= 0x110000; cp++)
        {
            // Surrogate code points are covered by their own test.
            if (cp is >= 0xD800 and <= 0xDFFF)
            {
                continue;
            }

            if (XmlCharClass.IsChar11(cp) != ExpectedChar11(cp))
            {
                failures.Add($"U+{cp:X}");
            }
        }

        await Assert.That(string.Join(", ", failures)).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task IsChar11_Char_MatchesProductionForEveryCodeUnit_SurrogatesRejected()
    {
        var failures = new List<string>();
        for (var c = 0; c <= 0xFFFF; c++)
        {
            if (XmlCharClass.IsChar11((char)c) != ExpectedChar11(c))
            {
                failures.Add($"U+{c:X4}");
            }
        }

        await Assert.That(string.Join(", ", failures)).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task IsChar11_Int_SurrogateCodePointsAreRejected()
    {
        var accepted = 0;
        for (var cp = 0xD800; cp <= 0xDFFF; cp++)
        {
            if (XmlCharClass.IsChar11(cp))
            {
                accepted++;
            }
        }

        await Assert.That(accepted).IsEqualTo(0);
    }

    [Test]
    public async Task IsChar11_SupplementaryBoundaries()
    {
        await Assert.That(XmlCharClass.IsChar11(0xFFFD)).IsTrue();
        await Assert.That(XmlCharClass.IsChar11(0xFFFE)).IsFalse();
        await Assert.That(XmlCharClass.IsChar11(0xFFFF)).IsFalse();
        await Assert.That(XmlCharClass.IsChar11(0x10000)).IsTrue();
        await Assert.That(XmlCharClass.IsChar11(0x10FFFF)).IsTrue();
        await Assert.That(XmlCharClass.IsChar11(0x110000)).IsFalse();
        await Assert.That(XmlCharClass.IsChar11(0)).IsFalse();
        await Assert.That(XmlCharClass.IsChar11(1)).IsTrue();
    }

    [Test]
    public async Task IsRestrictedChar_MatchesProductionForEveryCodePoint()
    {
        var failures = new List<string>();
        for (var cp = -1; cp <= 0x110000; cp++)
        {
            if (XmlCharClass.IsRestrictedChar(cp) != ExpectedRestricted(cp))
            {
                failures.Add($"U+{cp:X}");
            }
        }

        await Assert.That(string.Join(", ", failures)).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task IsXml11LineEnd_AcceptsOnlyNelAndLineSeparator()
    {
        var accepted = new List<int>();
        for (var c = 0; c <= 0xFFFF; c++)
        {
            if (XmlCharClass.IsXml11LineEnd((char)c))
            {
                accepted.Add(c);
            }
        }

        await Assert.That(string.Join(",", accepted)).IsEqualTo("133,8232");
    }

    [Test]
    [Arguments("", -1)]
    [Arguments("abc", -1)]
    [Arguments("a\u0001b", -1)]
    [Arguments("a\u0000b", 1)]
    [Arguments("a￾b", 1)]
    [Arguments("a￿", 1)]
    [Arguments("😀", -1)]
    [Arguments("a\uD83D", 1)]
    [Arguments("a\uDE00b", 1)]
    [Arguments("\uD83Da", 0)]
    [Arguments("\uDE00\uD83D", 0)]
    [Arguments("\u0085\x2028\u007F\u0009", -1)]
    public async Task IndexOfNonChar11_FindsFirstNonChar(string text, int expected) =>
        await Assert.That(XmlCharClass.IndexOfNonChar11(text.AsSpan())).IsEqualTo(expected);

    [Test]
    [Arguments("", -1)]
    [Arguments("abc\t\n\r", -1)]
    [Arguments("a\u0001b", 1)]
    [Arguments("ab\u000B", 2)]
    [Arguments("a\u007F", 1)]
    [Arguments("a\u0084", 1)]
    [Arguments("a\u0085b", -1)]
    [Arguments("a\u0086", 1)]
    [Arguments("a\u009F", 1)]
    [Arguments("a ", -1)]
    [Arguments("a\x2028", -1)]
    [Arguments("a\u0000b", 1)]
    [Arguments("a￾", 1)]
    [Arguments("😀", -1)]
    [Arguments("a\uD83D", 1)]
    [Arguments("\uDE00", 0)]
    public async Task IndexOfRestrictedOrNonChar_FindsFirstOffender(string text, int expected) =>
        await Assert.That(XmlCharClass.IndexOfRestrictedOrNonChar(text.AsSpan())).IsEqualTo(expected);

    [Test]
    public async Task IndexOfSpanHelpers_AgreeWithClassesForEveryBmpCodeUnit()
    {
        var failures = new List<string>();
        for (var c = 0; c <= 0xFFFF; c++)
        {
            var s = "a" + (char)c + "b";
            var bad = !ExpectedChar11(c);
            var expected11 = bad ? 1 : -1;
            var expectedRestricted = bad || ExpectedRestricted(c) ? 1 : -1;
            if (
                XmlCharClass.IndexOfNonChar11(s.AsSpan()) != expected11
                || XmlCharClass.IndexOfRestrictedOrNonChar(s.AsSpan()) != expectedRestricted
            )
            {
                failures.Add($"U+{c:X4}");
            }
        }

        await Assert.That(string.Join(", ", failures)).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task NameStartChar_And_NameChar_AreTheSameInXml10FifthEditionAndXml11()
    {
        var failures = new List<string>();
        for (var cp = -1; cp <= 0x110000; cp++)
        {
            var start = cp >= 0 && In(NameStartRanges, cp);
            var name = start || (cp >= 0 && In(NameExtraRanges, cp));
            if (
                XmlCharClass.IsNameStartChar(cp) != start
                || XmlCharClass.IsNameChar(cp) != name
                || XmlNameClass.IsNameStartChar(NameEdition.Xml10FifthEdition, cp) != start
                || XmlNameClass.IsNameChar(NameEdition.Xml10FifthEdition, cp) != name
            )
            {
                failures.Add($"U+{cp:X}");
            }
        }

        await Assert.That(string.Join(", ", failures)).IsEqualTo(string.Empty);
    }
}
