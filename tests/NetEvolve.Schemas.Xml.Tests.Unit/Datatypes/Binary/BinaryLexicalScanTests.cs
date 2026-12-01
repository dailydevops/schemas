namespace NetEvolve.Schemas.Xml.Tests.Unit.Datatypes.Binary;

using System.Text;
using NetEvolve.Schemas.Xml.Datatypes.Binary;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;

/// <summary>Differential tests: the scan must report the same error, offset, and octet count as a plain per-character reference.</summary>
public class BinaryLexicalScanTests
{
    private const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+/";

    [Test]
    public async Task Base64_MatchesTheReference_ForValidForms()
    {
        foreach (var form in ValidBase64Forms())
        {
            await AssertSame(form, BinaryKind.Base64Binary);
        }
    }

    [Test]
    public async Task Base64_MatchesTheReference_ForEveryErrorClass()
    {
        foreach (var length in new[] { 4, 31, 32, 33, 64, 150 })
        {
            foreach (var form in new[] { Plain(length), Wrapped(length) })
            {
                await AssertSame(form + " ", BinaryKind.Base64Binary);
                await AssertSame(" " + form, BinaryKind.Base64Binary);
                await AssertSame(form + "=", BinaryKind.Base64Binary);
                await AssertSame(form + "A", BinaryKind.Base64Binary);
                for (var i = 0; i < form.Length; i++)
                {
                    foreach (var bad in new[] { '!', '=', ' ', 'ä', 'Ā', '\ud800', '-', '_' })
                    {
                        await AssertSame(form.Remove(i, 1).Insert(i, bad.ToString()), BinaryKind.Base64Binary);
                    }

                    await AssertSame(form.Insert(i, " "), BinaryKind.Base64Binary);
                    await AssertSame(form.Insert(i, "="), BinaryKind.Base64Binary);
                }
            }
        }
    }

    [Test]
    public async Task Base64_MatchesTheReference_ForPaddingShapes()
    {
        foreach (var length in new[] { 31, 32, 33, 34, 35, 36, 64, 65, 66, 67 })
        {
            var data = Plain(length);
            foreach (var last in Alphabet)
            {
                foreach (var tail in new[] { "=", "==", " =", "= =", "=  =", "A=", "A==", "AA=", "AA==" })
                {
                    await AssertSame(data + last + tail, BinaryKind.Base64Binary);
                }
            }
        }
    }

    [Test]
    public async Task Hex_MatchesTheReference()
    {
        const string digits = "0123456789ABCDEFabcdef";
        for (var length = 0; length <= 130; length++)
        {
            var form = new string([.. Enumerable.Range(0, length).Select(i => digits[i * 7 % digits.Length])]);
            await AssertSame(form, BinaryKind.HexBinary);
            for (var i = 0; i < length; i++)
            {
                foreach (var bad in new[] { 'g', 'G', ' ', '/', ':', '@', '`', '٠', 'Ａ', '\ud800' })
                {
                    await AssertSame(form.Remove(i, 1).Insert(i, bad.ToString()), BinaryKind.HexBinary);
                }
            }
        }
    }

    [Test]
    public async Task Hex_DecodesAndFormatsRoundTrip()
    {
        for (var length = 0; length <= 100; length++)
        {
            var octets = Enumerable.Range(0, length).Select(i => (byte)(i * 37)).ToArray();
            var upper = Convert.ToHexString(octets);
            foreach (var form in new[] { upper, new string([.. upper.Select(c => c >= 'A' ? (char)(c | 0x20) : c)]) })
            {
                var result = XsdBinary.Parse(form, BinaryKind.HexBinary);
                await Assert.That(result.Success).IsTrue();
                await Assert.That(result.Value.ToArray().SequenceEqual(octets)).IsTrue();
                await Assert.That(result.Value.ToString(BinaryKind.HexBinary)).IsEqualTo(upper);
            }
        }
    }

    private static string Plain(int length)
    {
        var builder = new StringBuilder();
        for (var i = 0; i < length; i++)
        {
            _ = builder.Append(Alphabet[i * 11 % Alphabet.Length]);
        }

        return builder.ToString();
    }

    // Groups of 7 characters separated by a single space, so that spaces fall inside and between runs.
    private static string Wrapped(int length)
    {
        var plain = Plain(length);
        var builder = new StringBuilder();
        for (var i = 0; i < plain.Length; i += 7)
        {
            _ = builder.Append(i > 0 ? " " : "").Append(plain, i, Math.Min(7, plain.Length - i));
        }

        return builder.ToString();
    }

    private static IEnumerable<string> ValidBase64Forms()
    {
        for (var length = 0; length <= 200; length++)
        {
            var plain = Plain(length);
            yield return plain;
            yield return Wrapped(length);

            var data = plain[..(plain.Length / 4 * 4)];
            yield return data + "AQ==";
            yield return data + "AAA=";
            yield return data + "AQ =";
            yield return data + "A Q= =";
        }
    }

    private static async Task AssertSame(string form, BinaryKind kind)
    {
        var (expectedError, expectedOffset, expectedOctets) =
            kind == BinaryKind.HexBinary ? ReferenceHex(form) : ReferenceBase64(form);
        var error = BinaryLexical.Scan(form, kind, out var octets, out var offset);

        await Assert.That(error).IsEqualTo(expectedError);
        await Assert.That(offset).IsEqualTo(expectedOffset);
        await Assert.That(octets).IsEqualTo(expectedOctets);
    }

    private static (DatatypeError Error, int Offset, int Octets) ReferenceHex(string lexical)
    {
        for (var i = 0; i < lexical.Length; i++)
        {
            if (!System.Uri.IsHexDigit(lexical[i]))
            {
                return (DatatypeError.InvalidCharacter, i, 0);
            }
        }

        return (lexical.Length & 1) != 0
            ? (DatatypeError.InvalidLexicalForm, lexical.Length, 0)
            : (DatatypeError.None, 0, lexical.Length / 2);
    }

    // The scan before the SearchValues change: one character at a time.
    private static (DatatypeError Error, int Offset, int Octets) ReferenceBase64(string lexical)
    {
        var data = 0;
        var padding = 0;
        var lastDataOffset = 0;
        var lastWasSpace = false;
        for (var i = 0; i < lexical.Length; i++)
        {
            var c = lexical[i];
            if (c == ' ')
            {
                if (i == 0 || lastWasSpace)
                {
                    return (DatatypeError.InvalidLexicalForm, i, 0);
                }

                lastWasSpace = true;
                continue;
            }

            lastWasSpace = false;
            if (c == '=')
            {
                if (padding == 0 ? data % 4 < 2 : padding != 1 || data % 4 != 2)
                {
                    return (DatatypeError.InvalidLexicalForm, i, 0);
                }

                padding++;
                continue;
            }

            if (Alphabet.IndexOf(c, StringComparison.Ordinal) < 0)
            {
                return (DatatypeError.InvalidCharacter, i, 0);
            }

            if (padding > 0)
            {
                return (DatatypeError.InvalidLexicalForm, i, 0);
            }

            data++;
            lastDataOffset = i;
        }

        var tail = data % 4;
        if ((lexical.Length > 0 && lexical[^1] == ' ') || (tail == 0 ? 0 : 4 - tail) != padding)
        {
            return (DatatypeError.InvalidLexicalForm, lexical.Length, 0);
        }

        if (
            padding > 0
            && Alphabet.IndexOf(lexical[lastDataOffset], StringComparison.Ordinal) % (padding == 1 ? 4 : 16) != 0
        )
        {
            return (DatatypeError.InvalidLexicalForm, lastDataOffset, 0);
        }

        return (DatatypeError.None, lexical.Length, ((data + padding) / 4 * 3) - padding);
    }
}
