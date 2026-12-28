namespace NetEvolve.Schemas.Xml.Tests.Unit.Datatypes.Floating;

using System;
using System.Globalization;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.Decimals;
using NetEvolve.Schemas.Xml.Datatypes.Floating;

/// <summary>Characterization of the double parse for 16 to 19 digit mantissas and of the mantissa scan of long forms (#1002).</summary>
public class XsdFloatingSeventeenDigitTests
{
    [Test]
    public async Task ParseDouble_OfMantissasBetweenSixteenAndNineteenDigits_MatchesTheRuntimeParser()
    {
        var random = new Random(1002);
        var checkedForms = 0;
        for (var digits = 16; digits <= 19; digits++)
        {
            for (var round = 0; round < 4000; round++)
            {
                var text = new char[digits];
                text[0] = (char)('1' + random.Next(9));
                for (var i = 1; i < digits; i++)
                {
                    text[i] = (char)('0' + random.Next(10));
                }

                // Midpoint-like tails exercise the ties-to-even and sticky decisions.
                if (round % 5 == 0)
                {
                    text[^1] = round % 2 == 0 ? '5' : '1';
                    text[^2] = '0';
                }

                var point = random.Next(0, digits + 1);
                var mantissa = new string(text);
                var form = point == digits ? mantissa : mantissa[..point] + "." + mantissa[point..];
                if (point == 0)
                {
                    form = "0" + form;
                }

                var exponent = random.Next(-40, 41);
                var lexical = round % 3 == 0 ? form : form + (exponent < 0 ? "E" : "E+") + exponent;
                var expected = double.Parse(lexical, NumberStyles.Float, CultureInfo.InvariantCulture);
                var actual = XsdFloatingPoint.ParseDouble(lexical, XsdVersion.V11);

                await Assert.That(actual.Success).IsTrue();
                await Assert
                    .That(BitConverter.DoubleToInt64Bits(actual.Value))
                    .IsEqualTo(BitConverter.DoubleToInt64Bits(expected));
                checkedForms++;
            }
        }

        await Assert.That(checkedForms).IsEqualTo(16000);
    }

    [Test]
    [Arguments("0.30000000000000004")]
    [Arguments("0.17976931348623157")]
    [Arguments("12345678901234567E-17")]
    [Arguments("9007199254740993E-3")]
    public async Task ParseDouble_OfSeventeenDigitForms_GivesTheRuntimeBits(string lexical)
    {
        var expected = double.Parse(lexical, NumberStyles.Float, CultureInfo.InvariantCulture);

        await Assert
            .That(BitConverter.DoubleToInt64Bits(XsdFloatingPoint.ParseDouble(lexical, XsdVersion.V11).Value))
            .IsEqualTo(BitConverter.DoubleToInt64Bits(expected));
    }

    [Test]
    public async Task ParseDouble_OfMalformedMantissas_ReportsTheErrorAndOffsetOfXsdDecimal()
    {
        var forms = new System.Collections.Generic.List<string>();
        foreach (var length in new[] { 1, 5, 19, 20, 24, 25, 33, 40, 64, 100, 800 })
        {
            var digits = new string('7', length);
            forms.Add(digits + "x");
            forms.Add("x" + digits);
            forms.Add(digits + "..5");
            forms.Add(digits + ".5.");
            forms.Add(digits + ".");
            forms.Add("." + digits);
            forms.Add("-." + digits + ".");
            forms.Add("+" + digits[..(length / 2)] + " " + digits[(length / 2)..]);
            forms.Add(new string('0', length) + "." + new string('0', length));
            forms.Add("-" + new string('0', length) + "." + new string('0', length) + "1");
            forms.Add(digits + new string('0', length));
            forms.Add("0." + new string('0', length) + "5");
            forms.Add(new string('9', XsdDecimal.DefaultMaxDigits) + "1");
            forms.Add(new string('9', XsdDecimal.DefaultMaxDigits - 1) + ".1" + "1");
            forms.Add("\u0661" + digits);
            forms.Add(digits + "\u0661");
        }

        foreach (var form in forms)
        {
            var expected = XsdDecimal.Parse(form);
            var actual = XsdFloatingPoint.ParseDouble(form, XsdVersion.V11);

            await Assert.That(actual.Success).IsEqualTo(expected.Success);
            if (!expected.Success)
            {
                await Assert.That(actual.Error).IsEqualTo(expected.Error);
                await Assert.That(actual.ErrorOffset).IsEqualTo(expected.ErrorOffset);
            }
        }
    }

    [Test]
    public async Task ParseDouble_OfLongFormsWithZerosAroundTheSignificantDigits_MatchesTheRuntimeParser()
    {
        foreach (var length in new[] { 20, 24, 31, 32, 33, 47, 64, 129, 800 })
        {
            foreach (
                var form in new[]
                {
                    new string('0', length) + "1" + new string('0', length),
                    "0." + new string('0', length) + "1" + new string('0', 3),
                    new string('1', length) + "." + new string('0', length),
                    "." + new string('0', length) + new string('3', 20) + new string('0', length),
                    "-" + new string('2', length) + "." + new string('5', length),
                    "+" + new string('0', length) + "." + new string('0', length),
                }
            )
            {
                var lexical =
                    form.Length > XsdDecimal.DefaultMaxDigits ? form[..(XsdDecimal.DefaultMaxDigits - 1)] : form;
                var expected = double.Parse(lexical, NumberStyles.Float, CultureInfo.InvariantCulture);
                var actual = XsdFloatingPoint.ParseDouble(lexical, XsdVersion.V11);

                await Assert.That(actual.Success).IsTrue();
                await Assert
                    .That(BitConverter.DoubleToInt64Bits(actual.Value))
                    .IsEqualTo(BitConverter.DoubleToInt64Bits(expected));
            }
        }
    }
}
