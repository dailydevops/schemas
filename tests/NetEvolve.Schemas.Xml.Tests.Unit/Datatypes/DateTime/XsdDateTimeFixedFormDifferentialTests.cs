namespace NetEvolve.Schemas.Xml.Tests.Unit.Datatypes.DateTime;

using System;
using System.Text;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.DateTime;

public class XsdDateTimeFixedFormDifferentialTests
{
    private static readonly string[] Seeds =
    [
        "2024-05-17T13:45:30",
        "2024-05-17T13:45:30Z",
        "2024-05-17T13:45:30+05:30",
        "2024-05-17T13:45:30-14:00",
        "0000-01-01T00:00:00",
        "2024-02-29T24:00:00Z",
        "2023-12-31T24:00:00",
        "-0001-12-31T24:00:00",
    ];

    private const string Alphabet = "0123456789-:TZz+.+ 9";

    [Test]
    [Arguments(XsdVersion.V10)]
    [Arguments(XsdVersion.V11)]
    public async Task Parse_MutatedFixedForms_MatchTheGeneralScanner(XsdVersion version)
    {
        var random = new Random(2641);
        var builder = new StringBuilder();
        var checkedForms = 0;
        string? mismatch = null;
        for (var i = 0; i < 200_000; i++)
        {
            _ = builder.Clear().Append(Seeds[random.Next(Seeds.Length)]);
            var mutations = random.Next(0, 4);
            for (var m = 0; m < mutations; m++)
            {
                switch (random.Next(3))
                {
                    case 0 when builder.Length > 0:
                        builder[random.Next(builder.Length)] = Alphabet[random.Next(Alphabet.Length)];
                        break;
                    case 1 when builder.Length > 0:
                        _ = builder.Remove(random.Next(builder.Length), 1);
                        break;
                    default:
                        _ = builder.Insert(random.Next(builder.Length + 1), Alphabet[random.Next(Alphabet.Length)]);
                        break;
                }
            }

            var lexical = builder.ToString();
            var actual = XsdDateTime.Parse(lexical.AsSpan(), XsdDateTimeKind.DateTime, version);
            var expected = XsdDateTime.ParseGeneral(lexical.AsSpan(), XsdDateTimeKind.DateTime, version);

            if (
                actual.Success != expected.Success
                || actual.Error != expected.Error
                || actual.ErrorOffset != expected.ErrorOffset
                || !actual.Value.Equals(expected.Value)
            )
            {
                mismatch ??= lexical;
            }

            checkedForms++;
        }

        await Assert.That(mismatch).IsNull();
        await Assert.That(checkedForms).IsEqualTo(200_000);
    }

    [Test]
    public async Task Parse_EveryDateOfAYear_MatchesTheGeneralScanner()
    {
        foreach (var year in new[] { "1900", "2000", "2023", "2024", "0001", "9999" })
        {
            for (var month = 0; month <= 13; month++)
            {
                for (var day = 0; day <= 32; day++)
                {
                    var lexical = $"{year}-{month:D2}-{day:D2}T23:59:59+14:00";
                    var actual = XsdDateTime.Parse(lexical.AsSpan(), XsdDateTimeKind.DateTime, XsdVersion.V11);
                    var expected = XsdDateTime.ParseGeneral(lexical.AsSpan(), XsdDateTimeKind.DateTime, XsdVersion.V11);

                    await Assert.That(actual.Success).IsEqualTo(expected.Success).Because(lexical);
                    await Assert.That(actual.Value).IsEqualTo(expected.Value).Because(lexical);
                }
            }
        }
    }
}
