namespace NetEvolve.Schemas.XPath.Tests.Unit.Formatting.Dates;

using System.Threading.Tasks;

/// <summary>The seconds and the fraction of a time: the padding of the digits, the digit families, and a fraction longer than a stack buffer.</summary>
public class FormatDateTimeFractionTests
{
    private const string Time = "09:15:06.456";

    [Test]
    [Arguments("[f,200]", 200)]
    [Arguments("[f,256]", 256)]
    [Arguments("[f,257]", 257)]
    [Arguments("[f,300-400]", 300)]
    public async Task Fraction_PaddedToTheMinimumWidth_WithZeros(string picture, int width)
    {
        var expected = "456".PadRight(width, '0');

        await Assert.That(FormatDateTimeHarness.Format("format-time", Time, picture)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("[f٠٠٠٠٠]", "٤٥٦٠٠")]
    [Arguments("[f๐๐๐๐]", "๔๕๖๐")]
    [Arguments("[f٠٠]", "٤٥")]
    public async Task Fraction_InAnotherDigitFamily_IsPaddedAndTruncatedInThatFamily(string picture, string expected) =>
        await Assert.That(FormatDateTimeHarness.Format("format-time", Time, picture)).IsEqualTo(expected);

    [Test]
    [Arguments("09:15:06", "[f]", "0")]
    [Arguments("09:15:06", "[f001]", "000")]
    [Arguments("09:15:06.5", "[f01]", "50")]
    [Arguments("09:15:06.50", "[f]", "5")]
    [Arguments("09:15:00.007", "[s01].[f]", "00.007")]
    [Arguments("09:15:59.999", "[s].[f,2-2]", "59.99")]
    public async Task Fraction_AndWholeSeconds_OfTheValue(string value, string picture, string expected) =>
        await Assert.That(FormatDateTimeHarness.Format("format-time", value, picture)).IsEqualTo(expected);

    [Test]
    public async Task Fraction_LongerThanTheStackBuffer_IsWrittenInFull()
    {
        var fraction = new string('1', 80);
        var value = $"09:15:06.{fraction}";

        await Assert.That(FormatDateTimeHarness.Format("format-time", value, "[s]")).IsEqualTo("06");
        await Assert.That(FormatDateTimeHarness.Format("format-time", value, "[f,*]")).IsEqualTo(fraction);
        await Assert.That(FormatDateTimeHarness.Format("format-time", value, "[f,3-3]")).IsEqualTo("111");
    }
}
