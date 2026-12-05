namespace NetEvolve.Schemas.XPath.Tests.Unit.Formatting.Dates;

using System.Threading.Tasks;

/// <summary>Roman year presentation with a width, and the digit pattern of the fractional seconds (QT3 format-dateTime and millisecs cases).</summary>
public class FormatDateTimeQt3Tests
{
    [Test]
    [Arguments("0004-01-01T12:00:00", "[Yi,3-3]", "iv ")]
    [Arguments("1004-01-01T12:00:00", "[Yi,4-4]", "miv ")]
    [Arguments("0817-01-01T12:00:00", "[Yi,3-3]", "dcccxvii")]
    [Arguments("1004-01-01T12:00:00", "[Yi,3-3]", "iv ")]
    [Arguments("1055-01-01T12:00:00", "[Yi,3-3]", "lv ")]
    [Arguments("1004-01-01T12:00:00", "[YI,6]", "MIV   ")]
    public async Task Year_AsRomanNumeral_IsPaddedWithSpacesToTheMinimumWidth(
        string value,
        string picture,
        string expected
    ) => await Assert.That(FormatDateTimeHarness.Format("format-dateTime", value, picture)).IsEqualTo(expected);

    [Test]
    [Arguments("12:01:01.123", "[f99#]", "123")]
    [Arguments("12:01:01.12", "[f99#]", "12")]
    [Arguments("12:01:01.135", "[f0'0'0]", "1'3'5")]
    [Arguments("12:01:01.135", "[f00'0]", "13'5")]
    [Arguments("12:01:01.1352", "[f0'0'0]", "1'3'5")]
    [Arguments("12:01:01.123", "[f111,2-2]", "123")]
    [Arguments("12:01:01.123", "[f٠~٠~٠]", "١~٢~٣")]
    [Arguments("12:01:01.189", "[f٠#,3-3]", "١٨٩")]
    [Arguments("12:01:01.1", "[f1###,3-3]", "100")]
    [Arguments("12:01:01.5", "[f1###,2-3]", "50")]
    [Arguments("09:15:06.006", "[f,*-2]", "0")]
    [Arguments("09:15:06.456", "[f001,1-1]", "456")]
    public async Task Fraction_FollowsTheDigitPatternAndTheWidthModifier(
        string value,
        string picture,
        string expected
    ) => await Assert.That(FormatDateTimeHarness.Format("format-time", value, picture)).IsEqualTo(expected);

    [Test]
    [Arguments("[f#99]")]
    [Arguments("[f9#9]")]
    [Arguments("[f9x9]")]
    [Arguments("[f'9]")]
    [Arguments("[f9'']")]
    [Arguments("[f9٠]")]
    public async Task Fraction_WithAnOptionalDigitBeforeAMandatoryOne_RaisesFOFD1340(string picture) =>
        await Assert
            .That(FormatDateTimeHarness.Format("format-time", "12:01:01.123", picture))
            .IsEqualTo("error:FOFD1340");
}
