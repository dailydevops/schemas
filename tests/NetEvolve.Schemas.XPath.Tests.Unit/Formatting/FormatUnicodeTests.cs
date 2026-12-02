namespace NetEvolve.Schemas.XPath.Tests.Unit.Formatting;

using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Text.Unicode;
using NetEvolve.Schemas.XPath.Formatting.Integers;

/// <summary>The digit families of the format pictures follow the Unicode table of the repository, not the Unicode data of the runtime.</summary>
public class FormatUnicodeTests
{
    [Test]
    [Arguments(0x0030, 0x0030)]
    [Arguments(0x0039, 0x0030)]
    [Arguments(0x0665, 0x0660)]
    [Arguments(0x1E950, 0x1E950)]
    [Arguments(0x1E959, 0x1E950)]
    [Arguments(0x10D40, 0x10D40)]
    [Arguments(0x11F50, 0x11F50)]
    [Arguments(0x1D7CE, 0x1D7CE)]
    [Arguments(0x1D7D7, 0x1D7CE)]
    [Arguments(0x1D7D8, 0x1D7D8)]
    [Arguments(0x1D7FF, 0x1D7F6)]
    public async Task TryGetDecimalDigitZero_FindsTheStartOfTheRunOfTen(
        int codePoint,
        int expectedZero,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(FormatUnicode.TryGetDecimalDigitZero(codePoint, out var zero)).IsTrue();
        await Assert.That(zero).IsEqualTo(expectedZero);
        await Assert.That(UnicodeTables.GetCategory(zero)).IsEqualTo(UnicodeGeneralCategory.Nd);
    }

    [Test]
    [Arguments(0x0041)]
    [Arguments(0x00B2)]
    [Arguments(0x2160)]
    [Arguments(0x10FFFF)]
    [Arguments(-1)]
    public async Task TryGetDecimalDigitZero_OfAnotherCharacter_IsFalse(
        int codePoint,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(FormatUnicode.TryGetDecimalDigitZero(codePoint, out _)).IsFalse();
    }

    [Test]
    public async Task CategoryAt_ReadsASurrogatePairAsOneCodePoint(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(FormatUnicode.CategoryAt("𞥑", 0)).IsEqualTo(UnicodeGeneralCategory.Nd);
        await Assert.That(FormatUnicode.CategoryAt("a\ud83a", 1)).IsEqualTo(UnicodeGeneralCategory.Cs);
        await Assert.That(FormatUnicode.CodePointAt("𞥑", 0)).IsEqualTo(0x1E951);
    }

    [Test]
    [Arguments("A", true)]
    [Arguments("5", true)]
    [Arguments("\u00b2", true)]
    [Arguments("\u2160", true)]
    [Arguments(" ", false)]
    [Arguments("-", false)]
    public async Task IsAlphanumericAt_IsTheLetterAndNumberCategories(
        string text,
        bool expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(FormatUnicode.IsAlphanumericAt(text, 0)).IsEqualTo(expected);
        await Assert.That(FormatUnicode.IsDecimalDigitAt(text, 0)).IsEqualTo(text == "5");
    }
}
