namespace NetEvolve.Schemas.Xml.Tests.Unit.Datatypes.Floating;

using System;
using NetEvolve.Schemas.Testing.Allocations;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.Core;
using NetEvolve.Schemas.Xml.Datatypes.Floating;

/// <summary>Float and double parsing of at most 19 significant digits with a small exponent allocates nothing (AP-8 and the allocation budget of the datatype design).</summary>
public class XsdFloatingAllocationTests
{
    private const int Warmups = 50;

    [Test]
    [Arguments("1.5")]
    [Arguments("15")]
    [Arguments("1E3")]
    [Arguments("-0.5")]
    [Arguments("+2.25e-3")]
    [Arguments("0")]
    [Arguments("-0.0")]
    [Arguments("0.000")]
    [Arguments("100")]
    [Arguments("12345678901234567")]
    [Arguments("9999999999999999999")]
    [Arguments("0.1234567890123456789")]
    [Arguments("1E19")]
    [Arguments("1E-19")]
    [Arguments("9.999999999999999999E19")]
    [Arguments("1.7976931348623157E0")]
    [Arguments("NaN")]
    [Arguments("INF")]
    [Arguments("-INF")]
    public async Task ParseDouble_ShortLexicalForm_AllocatesNothing(string lexical)
    {
        var result = XsdFloatingPoint.ParseDouble(lexical, XsdVersion.V11);

        AllocationAssert.NoAllocation(
            () => _ = XsdFloatingPoint.ParseDouble(lexical, XsdVersion.V11),
            warmups: Warmups
        );

        await Assert.That(result.Success).IsTrue();
    }

    [Test]
    [Arguments("1.5")]
    [Arguments("15")]
    [Arguments("1E3")]
    [Arguments("-0.5")]
    [Arguments("9999999999999999999")]
    [Arguments("1E19")]
    [Arguments("1E-19")]
    public async Task ParseSingle_ShortLexicalForm_AllocatesNothing(string lexical)
    {
        var result = XsdFloatingPoint.ParseSingle(lexical, XsdVersion.V11);

        AllocationAssert.NoAllocation(
            () => _ = XsdFloatingPoint.ParseSingle(lexical, XsdVersion.V11),
            warmups: Warmups
        );

        await Assert.That(result.Success).IsTrue();
    }

    [Test]
    [Arguments("1.5")]
    [Arguments("15")]
    [Arguments("1E3")]
    [Arguments("2.5E-2")]
    public async Task Descriptor_Parse_ShortLexicalForm_AllocatesNothing(string lexical)
    {
        var d = (IDatatypeDescriptor<double>)BuiltInDatatypes.For(XsdVersion.V11).Get("double");
        var f = (IDatatypeDescriptor<float>)BuiltInDatatypes.For(XsdVersion.V11).Get("float");

        AllocationAssert.NoAllocation(() => _ = d.Parse(lexical), warmups: Warmups);
        AllocationAssert.NoAllocation(() => _ = f.Parse(lexical), warmups: Warmups);

        await Assert.That(d.Parse(lexical).Success).IsTrue();
    }

    [Test]
    [Arguments("3.4028235E38")]
    [Arguments("1.4E-45")]
    [Arguments("1E-30")]
    [Arguments("1E30")]
    [Arguments("1.7976931348623157E308")]
    [Arguments("4.9E-324")]
    [Arguments("2.2250738585072014E-308")]
    [Arguments("1E400")]
    [Arguments("1E-400")]
    [Arguments("-123456789012345678E-200")]
    public async Task ParseDouble_WideExponentWindow_AllocatesNothing(string lexical)
    {
        ArgumentNullException.ThrowIfNull(lexical);
        var result = XsdFloatingPoint.ParseDouble(lexical, XsdVersion.V11);

        AllocationAssert.NoAllocation(
            () => _ = XsdFloatingPoint.ParseDouble(lexical, XsdVersion.V11),
            warmups: Warmups
        );

        await Assert.That(result.Success).IsTrue();
    }

    [Test]
    [Arguments("3.4028235E38")]
    [Arguments("1.4E-45")]
    [Arguments("1E-30")]
    [Arguments("1E30")]
    [Arguments("1E39")]
    [Arguments("1E-50")]
    [Arguments("1.17549435E-38")]
    public async Task ParseSingle_WideExponentWindow_AllocatesNothing(string lexical)
    {
        ArgumentNullException.ThrowIfNull(lexical);
        var result = XsdFloatingPoint.ParseSingle(lexical, XsdVersion.V11);

        AllocationAssert.NoAllocation(
            () => _ = XsdFloatingPoint.ParseSingle(lexical, XsdVersion.V11),
            warmups: Warmups
        );

        await Assert.That(result.Success).IsTrue();
    }

    [Test]
    [Arguments("1.00000000000000011102230246251565404236316680908203126")]
    [Arguments("3.14159265358979323846264338327950288419716939937510")]
    [Arguments("123456789012345678901234567890E-10")]
    [Arguments("-0.000000000000000000000000000123456789012345678901234567890")]
    [Arguments("1.7976931348623158079372897140530341507993413271003782693617377898E308")]
    [Arguments("2.4703282292062327208E-324")]
    [Arguments("18446744073709551616")]
    public async Task ParseDouble_MoreThanNineteenDigits_AllocatesNothing(string lexical)
    {
        ArgumentNullException.ThrowIfNull(lexical);
        var result = XsdFloatingPoint.ParseDouble(lexical, XsdVersion.V11);

        AllocationAssert.NoAllocation(
            () => _ = XsdFloatingPoint.ParseDouble(lexical, XsdVersion.V11),
            warmups: Warmups
        );

        await Assert.That(result.Success).IsTrue();
    }

    [Test]
    [Arguments("3.4028235677973366E38")]
    [Arguments("16777217.00000000000000000000001")]
    [Arguments(
        "1.40129846432481707092372958328991613128026194187651577175706828388979108268586060148663818836212158203125E-45"
    )]
    [Arguments("123456789012345678901234567890E-10")]
    public async Task ParseSingle_MoreThanNineteenDigits_AllocatesNothing(string lexical)
    {
        ArgumentNullException.ThrowIfNull(lexical);
        var result = XsdFloatingPoint.ParseSingle(lexical, XsdVersion.V11);

        AllocationAssert.NoAllocation(
            () => _ = XsdFloatingPoint.ParseSingle(lexical, XsdVersion.V11),
            warmups: Warmups
        );

        await Assert.That(result.Success).IsTrue();
    }

    [Test]
    public async Task ParseDouble_LongForms_AllocatesNothing()
    {
        // 800 and 4096 digits: the scanner keeps 800 digits in a stack buffer and the rounding uses stack limbs.
        var forms = new[]
        {
            "1." + new string('3', 799) + "E-3",
            "-" + new string('7', 4096) + "E-4100",
            "0." + new string('0', 1000) + new string('9', 2000) + "E5",
            new string('5', 1500) + "E-1500",
        };

        foreach (var lexical in forms)
        {
            var result = XsdFloatingPoint.ParseDouble(lexical, XsdVersion.V11);

            AllocationAssert.NoAllocation(
                () => _ = XsdFloatingPoint.ParseDouble(lexical, XsdVersion.V11),
                warmups: Warmups
            );

            await Assert.That(result.Success).IsTrue();
        }
    }

    [Test]
    public async Task ParseSingle_LongForms_AllocatesNothing()
    {
        var lexical = "1." + new string('3', 2000) + "E-3";
        var result = XsdFloatingPoint.ParseSingle(lexical, XsdVersion.V11);

        AllocationAssert.NoAllocation(
            () => _ = XsdFloatingPoint.ParseSingle(lexical, XsdVersion.V11),
            warmups: Warmups
        );

        await Assert.That(result.Success).IsTrue();
    }

    [Test]
    public async Task ParseDouble_BeyondTheFastPath_StillRoundsCorrectly()
    {
        var wide = XsdFloatingPoint.ParseDouble(
            "1.00000000000000011102230246251565404236316680908203126",
            XsdVersion.V11
        );
        var far = XsdFloatingPoint.ParseDouble("1E-30", XsdVersion.V11);

        await Assert.That((ulong)BitConverter.DoubleToInt64Bits(wide.Value)).IsEqualTo(0x3FF0000000000001UL);
        await Assert.That(far.Value).IsEqualTo(1E-30);
    }
}
