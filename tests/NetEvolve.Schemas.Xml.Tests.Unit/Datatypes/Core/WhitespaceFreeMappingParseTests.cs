namespace NetEvolve.Schemas.Xml.Tests.Unit.Datatypes.Core;

using System.Text;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.Core;
using NetEvolve.Schemas.Xml.Datatypes.DateTime;
using NetEvolve.Schemas.Xml.Datatypes.Decimals;
using NetEvolve.Schemas.Xml.Datatypes.Duration;

/// <summary>
/// Characterization of span parsing for the mappings that accept no white space: a white space character inserted at
/// every position of a valid form, in both XSD versions, and malformed forms with and without surrounding white space.
/// </summary>
public class WhitespaceFreeMappingParseTests
{
    private static readonly char[] _whitespace = [' ', '\t', '\n', '\r'];

    private static (bool Success, DatatypeError Error, int Offset, object? Value) Run(
        XsdVersion version,
        string type,
        string lexical
    )
    {
        var descriptor = BuiltInDatatypes.For(version).Get(type);
        switch (descriptor)
        {
            case IDatatypeDescriptor<XsdDecimal> d:
            {
                var r = d.Parse(lexical.AsSpan());
                return (r.Success, r.Error, r.ErrorOffset, r.Success ? r.Value : null);
            }
            case IDatatypeDescriptor<double> d:
            {
                var r = d.Parse(lexical.AsSpan());
                return (r.Success, r.Error, r.ErrorOffset, r.Success ? r.Value : null);
            }
            case IDatatypeDescriptor<float> d:
            {
                var r = d.Parse(lexical.AsSpan());
                return (r.Success, r.Error, r.ErrorOffset, r.Success ? r.Value : null);
            }
            case IDatatypeDescriptor<XsdDuration> d:
            {
                var r = d.Parse(lexical.AsSpan());
                return (r.Success, r.Error, r.ErrorOffset, r.Success ? r.Value : null);
            }
            case IDatatypeDescriptor<XsdDateTime> d:
            {
                var r = d.Parse(lexical.AsSpan());
                return (r.Success, r.Error, r.ErrorOffset, r.Success ? r.Value : null);
            }
            default:
                throw new InvalidOperationException(descriptor.GetType().ToString());
        }
    }

    private static string Describe((bool Success, DatatypeError Error, int Offset, object? Value) r) =>
        r.Success
            ? "ok"
            : (
                r.Error == DatatypeError.InvalidCharacter ? "C"
                : r.Error == DatatypeError.InvalidLexicalForm ? "L"
                : r.Error.ToString()
            ) + r.Offset.ToString(System.Globalization.CultureInfo.InvariantCulture);

    [Test]
    [Arguments(XsdVersion.V10)]
    [Arguments(XsdVersion.V11)]
    public async Task Parse_WhitespaceInsertedAtEveryPosition_KeepsKindAndOffset(XsdVersion version)
    {
        // Expected per insertion position 0..length: "ok" at both ends (collapsed), else kind (C, L) and offset.
        (string Type, string Lexical, string Expected)[] cases =
        [
            ("decimal", "-12.50", "ok C1 C2 C3 C4 C5 ok"),
            ("double", "-1.5E3", "ok C1 C2 C3 C4 C5 ok"),
            ("float", "1.5E3", "ok C1 C2 C3 C4 ok"),
            ("duration", "P1Y2M3DT4H5M6.7S", "ok C1 C2 C3 C4 C5 C6 C7 C8 C9 C10 C11 C12 C13 C14 C15 ok"),
            (
                "dateTime",
                "2024-05-17T13:45:30.5+05:30",
                "ok L0 L0 L0 L4 L5 L5 L7 L8 L8 L10 L11 L11 L13 L14 L14 L16 L17 L17 L19 L20 L21 L22 L22 L24 L25 L25 ok"
            ),
            ("date", "2024-05-17", "ok L0 L0 L0 L4 L5 L5 L7 L8 L8 ok"),
            ("time", "13:45:30Z", "ok L0 L2 L3 L3 L5 L6 L6 L8 ok"),
            ("gYear", "2024", "ok L0 L0 L0 ok"),
            ("double", "INF", "ok C0 C0 ok"),
            ("double", "NaN", "ok C0 C0 ok"),
        ];

        foreach (var (type, lexical, expected) in cases)
        {
            var actual = new StringBuilder();
            for (var position = 0; position <= lexical.Length; position++)
            {
                string? first = null;
                foreach (var space in _whitespace)
                {
                    var described = Describe(Run(version, type, lexical.Insert(position, space.ToString())));
                    first ??= described;
                    await Assert.That(described).IsEqualTo(first);
                }

                _ = actual.Append(actual.Length == 0 ? "" : " ").Append(first);
            }

            await Assert.That(actual.ToString()).IsEqualTo(expected);
        }
    }

    [Test]
    [Arguments("decimal", "-12.50")]
    [Arguments("double", "-1.5E3")]
    [Arguments("double", "NaN")]
    [Arguments("float", "1.5E3")]
    [Arguments("duration", "P1Y2M3DT4H5M6.7S")]
    [Arguments("dateTime", "2024-05-17T13:45:30.5+05:30")]
    [Arguments("date", "2024-05-17")]
    [Arguments("time", "13:45:30Z")]
    [Arguments("gYear", "2024")]
    public async Task Parse_SurroundingWhitespace_YieldsTheValueOfTheTrimmedForm(string type, string lexical)
    {
        var expected = Run(XsdVersion.V11, type, lexical);
        await Assert.That(expected.Success).IsTrue();
        foreach (var padded in new[] { $" {lexical} ", $"\t{lexical}\n", $"\r\n {lexical}\t\t" })
        {
            var actual = Run(XsdVersion.V11, type, padded);
            await Assert.That(actual.Success).IsTrue();
            await Assert.That(actual.Value).IsEqualTo(expected.Value);
        }
    }

    [Test]
    [Arguments("decimal", "", "L0")]
    [Arguments("decimal", " ", "L1")]
    [Arguments("decimal", " 1.5x ", "C4")]
    [Arguments("decimal", "1.5x", "C3")]
    [Arguments("decimal", "1.5E3", "C3")]
    [Arguments("decimal", " . ", "L3")]
    [Arguments("double", "", "L0")]
    [Arguments("double", " 1.5x ", "C4")]
    [Arguments("double", "1.5x", "C3")]
    [Arguments("double", " 1e ", "L4")]
    [Arguments("double", "inf", "C0")]
    [Arguments("float", " 1.5x ", "C4")]
    [Arguments("float", "1.5x", "C3")]
    [Arguments("duration", "", "L0")]
    [Arguments("duration", " P ", "L3")]
    [Arguments("duration", "P", "L1")]
    [Arguments("duration", " P1Y2X ", "C5")]
    [Arguments("duration", "P1Y2X", "C4")]
    [Arguments("dateTime", "", "L0")]
    [Arguments("dateTime", " 2024-13-01T00:00:00 ", "L8")]
    [Arguments("dateTime", "2024-13-01T00:00:00", "L7")]
    [Arguments("dateTime", " 2024-05-17 ", "L12")]
    [Arguments("date", " 2024-02-30 ", "L12")]
    [Arguments("date", "2024-02-30", "L10")]
    [Arguments("time", " 25:00:00 ", "L7")]
    [Arguments("gYear", " 24 ", "L1")]
    public async Task Parse_MalformedForm_ReportsKindAndOffsetOfTheNormalizedText(
        string type,
        string lexical,
        string expected
    )
    {
        foreach (var version in new[] { XsdVersion.V10, XsdVersion.V11 })
        {
            await Assert.That(Describe(Run(version, type, lexical))).IsEqualTo(expected);
        }
    }

    [Test]
    [Arguments("decimal", " 1.5 ")]
    [Arguments("decimal", "1 .5")]
    [Arguments("double", " 1.5E3 ")]
    [Arguments("double", "1 .5")]
    [Arguments("float", " 1.5E3 ")]
    [Arguments("duration", " P1Y ")]
    [Arguments("duration", "P1 Y")]
    [Arguments("dateTime", " 2024-05-17T13:45:30 ")]
    [Arguments("dateTime", "2024-05-17 T13:45:30")]
    public async Task Validate_AgreesWithParse(string type, string lexical)
    {
        var descriptor = BuiltInDatatypes.For(XsdVersion.V11).Get(type);
        await Assert
            .That(descriptor.Validate(lexical.AsSpan()).IsValid)
            .IsEqualTo(Run(XsdVersion.V11, type, lexical).Success);
    }
}
