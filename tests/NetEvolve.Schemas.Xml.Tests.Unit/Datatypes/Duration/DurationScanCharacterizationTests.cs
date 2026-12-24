namespace NetEvolve.Schemas.Xml.Tests.Unit.Datatypes.Duration;

using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.Decimals;
using NetEvolve.Schemas.Xml.Datatypes.Duration;

/// <summary>
/// Pins the observable result of <see cref="XsdDuration.Parse(ReadOnlySpan{char}, DurationKind)"/> for every lexical space,
/// including error kinds and offsets, so that the scanner can be restructured without a behavior change.
/// </summary>
public class DurationScanCharacterizationTests
{
    [Test]
    // Months, seconds and canonical form of every accepted form.
    [Arguments("P1Y", DurationKind.Duration, 12L, "0", "P1Y")]
    [Arguments("PT1H", DurationKind.Duration, 0L, "3600", "PT1H")]
    [Arguments("P1Y2M3DT4H5M6S", DurationKind.Duration, 14L, "273906", "P1Y2M3DT4H5M6S")]
    [Arguments("-P1Y2M3DT4H5M6S", DurationKind.Duration, -14L, "-273906", "-P1Y2M3DT4H5M6S")]
    [Arguments("P1M", DurationKind.Duration, 1L, "0", "P1M")]
    [Arguments("PT1M", DurationKind.Duration, 0L, "60", "PT1M")]
    [Arguments("P1D", DurationKind.Duration, 0L, "86400", "P1D")]
    [Arguments("P0D", DurationKind.Duration, 0L, "0", "PT0S")]
    [Arguments("-P0D", DurationKind.Duration, 0L, "0", "PT0S")]
    [Arguments("PT0S", DurationKind.Duration, 0L, "0", "PT0S")]
    [Arguments("-PT0S", DurationKind.Duration, 0L, "0", "PT0S")]
    [Arguments("PT1.5S", DurationKind.Duration, 0L, "1.5", "PT1.5S")]
    [Arguments("PT1.50S", DurationKind.Duration, 0L, "1.5", "PT1.5S")]
    [Arguments("PT0.5S", DurationKind.Duration, 0L, "0.5", "PT0.5S")]
    [Arguments("PT10.0S", DurationKind.Duration, 0L, "10", "PT10S")]
    [Arguments("P9999999999999999D", DurationKind.Duration, 0L, "863999999999999913600", "P9999999999999999D")]
    [Arguments("P99999999999999999D", DurationKind.Duration, 0L, "8639999999999999913600", "P99999999999999999D")]
    [Arguments("P099999999999999999D", DurationKind.Duration, 0L, "8639999999999999913600", "P99999999999999999D")]
    [Arguments("P00099999999999999999D", DurationKind.Duration, 0L, "8639999999999999913600", "P99999999999999999D")]
    [Arguments("P0000000000000000000000000000000000000000D", DurationKind.Duration, 0L, "0", "PT0S")]
    [Arguments("P00000000000000000000000000000000000000001D", DurationKind.Duration, 0L, "86400", "P1D")]
    [Arguments("P99999999999999999Y", DurationKind.Duration, 1199999999999999988L, "0", "P99999999999999999Y")]
    [Arguments("P099999999999999999Y", DurationKind.Duration, 1199999999999999988L, "0", "P99999999999999999Y")]
    [Arguments(
        "P99999999999999999Y99999999999999999M",
        DurationKind.Duration,
        1299999999999999987L,
        "0",
        "P108333333333333332Y3M"
    )]
    [Arguments("P99999999999999999M", DurationKind.Duration, 99999999999999999L, "0", "P8333333333333333Y3M")]
    [Arguments("PT99999999999999999H", DurationKind.Duration, 0L, "359999999999999996400", "P4166666666666666DT15H")]
    [Arguments("PT99999999999999999M", DurationKind.Duration, 0L, "5999999999999999940", "P69444444444444DT10H39M")]
    [Arguments("PT99999999999999999S", DurationKind.Duration, 0L, "99999999999999999", "P1157407407407DT9H46M39S")]
    [Arguments("PT099999999999999999S", DurationKind.Duration, 0L, "99999999999999999", "P1157407407407DT9H46M39S")]
    [Arguments("PT00000000000000000S", DurationKind.Duration, 0L, "0", "PT0S")]
    [Arguments("PT000000000000000000S", DurationKind.Duration, 0L, "0", "PT0S")]
    [Arguments("PT999999999999S", DurationKind.Duration, 0L, "999999999999", "P11574074DT1H46M39S")]
    [Arguments("PT1000000000000S", DurationKind.Duration, 0L, "1000000000000", "P11574074DT1H46M40S")]
    [Arguments("PT1000000000001S", DurationKind.Duration, 0L, "1000000000001", "P11574074DT1H46M41S")]
    [Arguments("PT1000000000000.5S", DurationKind.Duration, 0L, "1000000000000.5", "P11574074DT1H46M40.5S")]
    [Arguments("P1000000000000D", DurationKind.Duration, 0L, "86400000000000000", "P1000000000000D")]
    [Arguments("P1000000000001D", DurationKind.Duration, 0L, "86400000000086400", "P1000000000001D")]
    [Arguments("PT1000000000000H", DurationKind.Duration, 0L, "3600000000000000", "P41666666666DT16H")]
    [Arguments("PT1000000000001H", DurationKind.Duration, 0L, "3600000000003600", "P41666666666DT17H")]
    [Arguments("PT1000000000000M", DurationKind.Duration, 0L, "60000000000000", "P694444444DT10H40M")]
    [Arguments("PT1000000000001M", DurationKind.Duration, 0L, "60000000000060", "P694444444DT10H41M")]
    [Arguments(
        "P1000000000001DT1000000000001H1000000000001M1000000000001.999999999999999999S",
        DurationKind.Duration,
        0L,
        "90061000000090061.999999999999999999",
        "P1042372685186DT5H27M41.999999999999999999S"
    )]
    [Arguments(
        "P1000000000000DT1000000000000H1000000000000M1000000000000.999999999999999999S",
        DurationKind.Duration,
        0L,
        "90061000000000000.999999999999999999",
        "P1042372685185DT4H26M40.999999999999999999S"
    )]
    [Arguments(
        "P1000000000000DT1000000000000H1000000000000M1000000000000S",
        DurationKind.Duration,
        0L,
        "90061000000000000",
        "P1042372685185DT4H26M40S"
    )]
    [Arguments("PT0.1S", DurationKind.Duration, 0L, "0.1", "PT0.1S")]
    [Arguments("PT0.12S", DurationKind.Duration, 0L, "0.12", "PT0.12S")]
    [Arguments("PT0.123456789012345678S", DurationKind.Duration, 0L, "0.123456789012345678", "PT0.123456789012345678S")]
    [Arguments(
        "PT0.1234567890123456789S",
        DurationKind.Duration,
        0L,
        "0.1234567890123456789",
        "PT0.1234567890123456789S"
    )]
    [Arguments(
        "PT0.12345678901234567890S",
        DurationKind.Duration,
        0L,
        "0.1234567890123456789",
        "PT0.1234567890123456789S"
    )]
    [Arguments("PT1.123456789012345678S", DurationKind.Duration, 0L, "1.123456789012345678", "PT1.123456789012345678S")]
    [Arguments(
        "PT1.1234567890123456789S",
        DurationKind.Duration,
        0L,
        "1.1234567890123456789",
        "PT1.1234567890123456789S"
    )]
    [Arguments("PT0.000000000000000000S", DurationKind.Duration, 0L, "0", "PT0S")]
    [Arguments("PT0.0000000000000000000S", DurationKind.Duration, 0L, "0", "PT0S")]
    [Arguments(
        "PT0.0000000000000000001S",
        DurationKind.Duration,
        0L,
        "0.0000000000000000001",
        "PT0.0000000000000000001S"
    )]
    [Arguments(
        "PT0.0000000000000000001S",
        DurationKind.Duration,
        0L,
        "0.0000000000000000001",
        "PT0.0000000000000000001S"
    )]
    [Arguments("PT5.999999999999999999S", DurationKind.Duration, 0L, "5.999999999999999999", "PT5.999999999999999999S")]
    [Arguments(
        "PT5.9999999999999999999S",
        DurationKind.Duration,
        0L,
        "5.9999999999999999999",
        "PT5.9999999999999999999S"
    )]
    [Arguments(
        "PT99999999999999999.999999999999999999S",
        DurationKind.Duration,
        0L,
        "99999999999999999.999999999999999999",
        "P1157407407407DT9H46M39.999999999999999999S"
    )]
    [Arguments(
        "PT99999999999999999.9999999999999999999S",
        DurationKind.Duration,
        0L,
        "99999999999999999.9999999999999999999",
        "P1157407407407DT9H46M39.9999999999999999999S"
    )]
    [Arguments(
        "PT99999999999.9999999S",
        DurationKind.Duration,
        0L,
        "99999999999.9999999",
        "P1157407DT9H46M39.9999999S"
    )]
    [Arguments("PT184467440737S", DurationKind.Duration, 0L, "184467440737", "P2135039DT19H45M37S")]
    [Arguments(
        "PT184467440737.09551615S",
        DurationKind.Duration,
        0L,
        "184467440737.09551615",
        "P2135039DT19H45M37.09551615S"
    )]
    [Arguments(
        "PT184467440737.09551616S",
        DurationKind.Duration,
        0L,
        "184467440737.09551616",
        "P2135039DT19H45M37.09551616S"
    )]
    [Arguments(
        "PT18446744073.709551615S",
        DurationKind.Duration,
        0L,
        "18446744073.709551615",
        "P213503DT23H34M33.709551615S"
    )]
    [Arguments(
        "PT18446744073.709551616S",
        DurationKind.Duration,
        0L,
        "18446744073.709551616",
        "P213503DT23H34M33.709551616S"
    )]
    [Arguments(
        "PT1844674407.3709551615S",
        DurationKind.Duration,
        0L,
        "1844674407.3709551615",
        "P21350DT9H33M27.3709551615S"
    )]
    [Arguments(
        "PT1844674407.3709551616S",
        DurationKind.Duration,
        0L,
        "1844674407.3709551616",
        "P21350DT9H33M27.3709551616S"
    )]
    [Arguments(
        "P12Y11M30DT23H59M59.1234567S",
        DurationKind.Duration,
        155L,
        "2678399.1234567",
        "P12Y11M30DT23H59M59.1234567S"
    )]
    [Arguments("P1Y2M3DT4H5M6.7S", DurationKind.Duration, 14L, "273906.7", "P1Y2M3DT4H5M6.7S")]
    [Arguments("P0Y0M0DT0H0M0.0S", DurationKind.Duration, 0L, "0", "PT0S")]
    [Arguments("P0001Y0002M0003DT0004H0005M0006.0700S", DurationKind.Duration, 14L, "273906.07", "P1Y2M3DT4H5M6.07S")]
    [Arguments("P00000000000000000000001Y", DurationKind.Duration, 12L, "0", "P1Y")]
    [Arguments("P01D", DurationKind.Duration, 0L, "86400", "P1D")]
    [Arguments("PT007S", DurationKind.Duration, 0L, "7", "PT7S")]
    [Arguments("PT0S", DurationKind.Duration, 0L, "0", "PT0S")]
    [Arguments("P1DT0S", DurationKind.Duration, 0L, "86400", "P1D")]
    [Arguments("-P1DT0.25S", DurationKind.Duration, 0L, "-86400.25", "-P1DT0.25S")]
    [Arguments("P1Y13M", DurationKind.Duration, 25L, "0", "P2Y1M")]
    [Arguments("P0Y100M", DurationKind.Duration, 100L, "0", "P8Y4M")]
    [Arguments("PT100H", DurationKind.Duration, 0L, "360000", "P4DT4H")]
    [Arguments("PT100M", DurationKind.Duration, 0L, "6000", "PT1H40M")]
    [Arguments("PT100S", DurationKind.Duration, 0L, "100", "PT1M40S")]
    [Arguments("P100D", DurationKind.Duration, 0L, "8640000", "P100D")]
    [Arguments("PT24H", DurationKind.Duration, 0L, "86400", "P1D")]
    [Arguments("PT60M", DurationKind.Duration, 0L, "3600", "PT1H")]
    [Arguments("PT60S", DurationKind.Duration, 0L, "60", "PT1M")]
    [Arguments("P1Y", DurationKind.YearMonth, 12L, "0", "P1Y")]
    [Arguments("P1M", DurationKind.YearMonth, 1L, "0", "P1M")]
    [Arguments("P99999999999999999Y", DurationKind.YearMonth, 1199999999999999988L, "0", "P99999999999999999Y")]
    [Arguments("P099999999999999999Y", DurationKind.YearMonth, 1199999999999999988L, "0", "P99999999999999999Y")]
    [Arguments(
        "P99999999999999999Y99999999999999999M",
        DurationKind.YearMonth,
        1299999999999999987L,
        "0",
        "P108333333333333332Y3M"
    )]
    [Arguments("P99999999999999999M", DurationKind.YearMonth, 99999999999999999L, "0", "P8333333333333333Y3M")]
    [Arguments("P00000000000000000000001Y", DurationKind.YearMonth, 12L, "0", "P1Y")]
    [Arguments("P1Y13M", DurationKind.YearMonth, 25L, "0", "P2Y1M")]
    [Arguments("P0Y100M", DurationKind.YearMonth, 100L, "0", "P8Y4M")]
    [Arguments("PT1H", DurationKind.DayTime, 0L, "3600", "PT1H")]
    [Arguments("PT1M", DurationKind.DayTime, 0L, "60", "PT1M")]
    [Arguments("P1D", DurationKind.DayTime, 0L, "86400", "P1D")]
    [Arguments("P0D", DurationKind.DayTime, 0L, "0", "PT0S")]
    [Arguments("-P0D", DurationKind.DayTime, 0L, "0", "PT0S")]
    [Arguments("PT0S", DurationKind.DayTime, 0L, "0", "PT0S")]
    [Arguments("-PT0S", DurationKind.DayTime, 0L, "0", "PT0S")]
    [Arguments("PT1.5S", DurationKind.DayTime, 0L, "1.5", "PT1.5S")]
    [Arguments("PT1.50S", DurationKind.DayTime, 0L, "1.5", "PT1.5S")]
    [Arguments("PT0.5S", DurationKind.DayTime, 0L, "0.5", "PT0.5S")]
    [Arguments("PT10.0S", DurationKind.DayTime, 0L, "10", "PT10S")]
    [Arguments("P9999999999999999D", DurationKind.DayTime, 0L, "863999999999999913600", "P9999999999999999D")]
    [Arguments("P99999999999999999D", DurationKind.DayTime, 0L, "8639999999999999913600", "P99999999999999999D")]
    [Arguments("P099999999999999999D", DurationKind.DayTime, 0L, "8639999999999999913600", "P99999999999999999D")]
    [Arguments("P00099999999999999999D", DurationKind.DayTime, 0L, "8639999999999999913600", "P99999999999999999D")]
    [Arguments("P0000000000000000000000000000000000000000D", DurationKind.DayTime, 0L, "0", "PT0S")]
    [Arguments("P00000000000000000000000000000000000000001D", DurationKind.DayTime, 0L, "86400", "P1D")]
    [Arguments("PT99999999999999999H", DurationKind.DayTime, 0L, "359999999999999996400", "P4166666666666666DT15H")]
    [Arguments("PT99999999999999999M", DurationKind.DayTime, 0L, "5999999999999999940", "P69444444444444DT10H39M")]
    [Arguments("PT99999999999999999S", DurationKind.DayTime, 0L, "99999999999999999", "P1157407407407DT9H46M39S")]
    [Arguments("PT099999999999999999S", DurationKind.DayTime, 0L, "99999999999999999", "P1157407407407DT9H46M39S")]
    [Arguments("PT00000000000000000S", DurationKind.DayTime, 0L, "0", "PT0S")]
    [Arguments("PT000000000000000000S", DurationKind.DayTime, 0L, "0", "PT0S")]
    [Arguments("PT999999999999S", DurationKind.DayTime, 0L, "999999999999", "P11574074DT1H46M39S")]
    [Arguments("PT1000000000000S", DurationKind.DayTime, 0L, "1000000000000", "P11574074DT1H46M40S")]
    [Arguments("PT1000000000001S", DurationKind.DayTime, 0L, "1000000000001", "P11574074DT1H46M41S")]
    [Arguments("PT1000000000000.5S", DurationKind.DayTime, 0L, "1000000000000.5", "P11574074DT1H46M40.5S")]
    [Arguments("P1000000000000D", DurationKind.DayTime, 0L, "86400000000000000", "P1000000000000D")]
    [Arguments("P1000000000001D", DurationKind.DayTime, 0L, "86400000000086400", "P1000000000001D")]
    [Arguments("PT1000000000000H", DurationKind.DayTime, 0L, "3600000000000000", "P41666666666DT16H")]
    [Arguments("PT1000000000001H", DurationKind.DayTime, 0L, "3600000000003600", "P41666666666DT17H")]
    [Arguments("PT1000000000000M", DurationKind.DayTime, 0L, "60000000000000", "P694444444DT10H40M")]
    [Arguments("PT1000000000001M", DurationKind.DayTime, 0L, "60000000000060", "P694444444DT10H41M")]
    [Arguments(
        "P1000000000001DT1000000000001H1000000000001M1000000000001.999999999999999999S",
        DurationKind.DayTime,
        0L,
        "90061000000090061.999999999999999999",
        "P1042372685186DT5H27M41.999999999999999999S"
    )]
    [Arguments(
        "P1000000000000DT1000000000000H1000000000000M1000000000000.999999999999999999S",
        DurationKind.DayTime,
        0L,
        "90061000000000000.999999999999999999",
        "P1042372685185DT4H26M40.999999999999999999S"
    )]
    [Arguments(
        "P1000000000000DT1000000000000H1000000000000M1000000000000S",
        DurationKind.DayTime,
        0L,
        "90061000000000000",
        "P1042372685185DT4H26M40S"
    )]
    [Arguments("PT0.1S", DurationKind.DayTime, 0L, "0.1", "PT0.1S")]
    [Arguments("PT0.12S", DurationKind.DayTime, 0L, "0.12", "PT0.12S")]
    [Arguments("PT0.123456789012345678S", DurationKind.DayTime, 0L, "0.123456789012345678", "PT0.123456789012345678S")]
    [Arguments(
        "PT0.1234567890123456789S",
        DurationKind.DayTime,
        0L,
        "0.1234567890123456789",
        "PT0.1234567890123456789S"
    )]
    [Arguments(
        "PT0.12345678901234567890S",
        DurationKind.DayTime,
        0L,
        "0.1234567890123456789",
        "PT0.1234567890123456789S"
    )]
    [Arguments("PT1.123456789012345678S", DurationKind.DayTime, 0L, "1.123456789012345678", "PT1.123456789012345678S")]
    [Arguments(
        "PT1.1234567890123456789S",
        DurationKind.DayTime,
        0L,
        "1.1234567890123456789",
        "PT1.1234567890123456789S"
    )]
    [Arguments("PT0.000000000000000000S", DurationKind.DayTime, 0L, "0", "PT0S")]
    [Arguments("PT0.0000000000000000000S", DurationKind.DayTime, 0L, "0", "PT0S")]
    [Arguments(
        "PT0.0000000000000000001S",
        DurationKind.DayTime,
        0L,
        "0.0000000000000000001",
        "PT0.0000000000000000001S"
    )]
    [Arguments(
        "PT0.0000000000000000001S",
        DurationKind.DayTime,
        0L,
        "0.0000000000000000001",
        "PT0.0000000000000000001S"
    )]
    [Arguments("PT5.999999999999999999S", DurationKind.DayTime, 0L, "5.999999999999999999", "PT5.999999999999999999S")]
    [Arguments(
        "PT5.9999999999999999999S",
        DurationKind.DayTime,
        0L,
        "5.9999999999999999999",
        "PT5.9999999999999999999S"
    )]
    [Arguments(
        "PT99999999999999999.999999999999999999S",
        DurationKind.DayTime,
        0L,
        "99999999999999999.999999999999999999",
        "P1157407407407DT9H46M39.999999999999999999S"
    )]
    [Arguments(
        "PT99999999999999999.9999999999999999999S",
        DurationKind.DayTime,
        0L,
        "99999999999999999.9999999999999999999",
        "P1157407407407DT9H46M39.9999999999999999999S"
    )]
    [Arguments("PT99999999999.9999999S", DurationKind.DayTime, 0L, "99999999999.9999999", "P1157407DT9H46M39.9999999S")]
    [Arguments("PT184467440737S", DurationKind.DayTime, 0L, "184467440737", "P2135039DT19H45M37S")]
    [Arguments(
        "PT184467440737.09551615S",
        DurationKind.DayTime,
        0L,
        "184467440737.09551615",
        "P2135039DT19H45M37.09551615S"
    )]
    [Arguments(
        "PT184467440737.09551616S",
        DurationKind.DayTime,
        0L,
        "184467440737.09551616",
        "P2135039DT19H45M37.09551616S"
    )]
    [Arguments(
        "PT18446744073.709551615S",
        DurationKind.DayTime,
        0L,
        "18446744073.709551615",
        "P213503DT23H34M33.709551615S"
    )]
    [Arguments(
        "PT18446744073.709551616S",
        DurationKind.DayTime,
        0L,
        "18446744073.709551616",
        "P213503DT23H34M33.709551616S"
    )]
    [Arguments(
        "PT1844674407.3709551615S",
        DurationKind.DayTime,
        0L,
        "1844674407.3709551615",
        "P21350DT9H33M27.3709551615S"
    )]
    [Arguments(
        "PT1844674407.3709551616S",
        DurationKind.DayTime,
        0L,
        "1844674407.3709551616",
        "P21350DT9H33M27.3709551616S"
    )]
    [Arguments("P01D", DurationKind.DayTime, 0L, "86400", "P1D")]
    [Arguments("PT007S", DurationKind.DayTime, 0L, "7", "PT7S")]
    [Arguments("PT0S", DurationKind.DayTime, 0L, "0", "PT0S")]
    [Arguments("P1DT0S", DurationKind.DayTime, 0L, "86400", "P1D")]
    [Arguments("-P1DT0.25S", DurationKind.DayTime, 0L, "-86400.25", "-P1DT0.25S")]
    [Arguments("PT100H", DurationKind.DayTime, 0L, "360000", "P4DT4H")]
    [Arguments("PT100M", DurationKind.DayTime, 0L, "6000", "PT1H40M")]
    [Arguments("PT100S", DurationKind.DayTime, 0L, "100", "PT1M40S")]
    [Arguments("P100D", DurationKind.DayTime, 0L, "8640000", "P100D")]
    [Arguments("PT24H", DurationKind.DayTime, 0L, "86400", "P1D")]
    [Arguments("PT60M", DurationKind.DayTime, 0L, "3600", "PT1H")]
    [Arguments("PT60S", DurationKind.DayTime, 0L, "60", "PT1M")]
    public async Task Parse_AcceptedForm_KeepsValueAndCanonicalForm(
        string lexical,
        DurationKind kind,
        long months,
        string seconds,
        string canonical
    )
    {
        var result = XsdDuration.Parse(lexical.AsSpan(), kind);

        await Assert.That(result.Success).IsTrue();
        await Assert.That(result.Value.Months).IsEqualTo(months);
        await Assert.That(result.Value.Seconds).IsEqualTo(XsdDecimal.Parse(seconds).Value);
        await Assert.That(result.Value.Seconds.ToString()).IsEqualTo(seconds);
        await Assert.That(result.Value.ToString(kind)).IsEqualTo(canonical);
    }

    [Test]
    [Arguments("", DurationKind.Duration, DatatypeError.InvalidLexicalForm, 0)]
    [Arguments("P", DurationKind.Duration, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("PT", DurationKind.Duration, DatatypeError.InvalidLexicalForm, 2)]
    [Arguments("-", DurationKind.Duration, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("-P", DurationKind.Duration, DatatypeError.InvalidLexicalForm, 2)]
    [Arguments("P1", DurationKind.Duration, DatatypeError.InvalidLexicalForm, 2)]
    [Arguments("P1YT", DurationKind.Duration, DatatypeError.InvalidLexicalForm, 4)]
    [Arguments("PT1", DurationKind.Duration, DatatypeError.InvalidLexicalForm, 3)]
    [Arguments("PT1.S", DurationKind.Duration, DatatypeError.InvalidLexicalForm, 4)]
    [Arguments("PT.5S", DurationKind.Duration, DatatypeError.InvalidLexicalForm, 2)]
    [Arguments("PT1.5M", DurationKind.Duration, DatatypeError.InvalidLexicalForm, 3)]
    [Arguments("PT1.5H", DurationKind.Duration, DatatypeError.InvalidLexicalForm, 3)]
    [Arguments("P1.5D", DurationKind.Duration, DatatypeError.InvalidLexicalForm, 2)]
    [Arguments("P1.5Y", DurationKind.Duration, DatatypeError.InvalidLexicalForm, 2)]
    [Arguments("P1Y1Y", DurationKind.Duration, DatatypeError.InvalidLexicalForm, 4)]
    [Arguments("P1M1Y", DurationKind.Duration, DatatypeError.InvalidLexicalForm, 4)]
    [Arguments("PT1M1H", DurationKind.Duration, DatatypeError.InvalidLexicalForm, 5)]
    [Arguments("PT1S1M", DurationKind.Duration, DatatypeError.InvalidLexicalForm, 5)]
    [Arguments("P1DT", DurationKind.Duration, DatatypeError.InvalidLexicalForm, 4)]
    [Arguments("PTT1S", DurationKind.Duration, DatatypeError.InvalidLexicalForm, 2)]
    [Arguments("P1DTT1S", DurationKind.Duration, DatatypeError.InvalidLexicalForm, 4)]
    [Arguments("PT1S1S", DurationKind.Duration, DatatypeError.InvalidLexicalForm, 5)]
    [Arguments("P1D1D", DurationKind.Duration, DatatypeError.InvalidLexicalForm, 4)]
    [Arguments("P1Y2D3M", DurationKind.Duration, DatatypeError.InvalidLexicalForm, 6)]
    [Arguments("PT-1S", DurationKind.Duration, DatatypeError.InvalidLexicalForm, 2)]
    [Arguments("P-1D", DurationKind.Duration, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("+P1D", DurationKind.Duration, DatatypeError.InvalidCharacter, 0)]
    [Arguments("p1d", DurationKind.Duration, DatatypeError.InvalidCharacter, 0)]
    [Arguments("P1d", DurationKind.Duration, DatatypeError.InvalidCharacter, 2)]
    [Arguments("P 1D", DurationKind.Duration, DatatypeError.InvalidCharacter, 1)]
    [Arguments(" P1D", DurationKind.Duration, DatatypeError.InvalidCharacter, 0)]
    [Arguments("P1D ", DurationKind.Duration, DatatypeError.InvalidCharacter, 3)]
    [Arguments("P1\u0009D", DurationKind.Duration, DatatypeError.InvalidCharacter, 2)]
    [Arguments("P\u0661D", DurationKind.Duration, DatatypeError.InvalidCharacter, 1)]
    [Arguments("P1Dx", DurationKind.Duration, DatatypeError.InvalidCharacter, 3)]
    [Arguments("xP1D", DurationKind.Duration, DatatypeError.InvalidCharacter, 0)]
    [Arguments("P1X", DurationKind.Duration, DatatypeError.InvalidCharacter, 2)]
    [Arguments("PT1X", DurationKind.Duration, DatatypeError.InvalidCharacter, 3)]
    [Arguments("P1,5D", DurationKind.Duration, DatatypeError.InvalidCharacter, 2)]
    [Arguments("P1.D", DurationKind.Duration, DatatypeError.InvalidLexicalForm, 3)]
    [Arguments("P.5D", DurationKind.Duration, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("PT1.5.5S", DurationKind.Duration, DatatypeError.InvalidLexicalForm, 5)]
    [Arguments("PT1..5S", DurationKind.Duration, DatatypeError.InvalidLexicalForm, 4)]
    [Arguments("P1YT1", DurationKind.Duration, DatatypeError.InvalidLexicalForm, 5)]
    [Arguments("P1Y2", DurationKind.Duration, DatatypeError.InvalidLexicalForm, 4)]
    [Arguments("P1Y2MT", DurationKind.Duration, DatatypeError.InvalidLexicalForm, 6)]
    [Arguments("P1YT1.5", DurationKind.Duration, DatatypeError.InvalidLexicalForm, 7)]
    [Arguments("PT0.S", DurationKind.Duration, DatatypeError.InvalidLexicalForm, 4)]
    [Arguments("PT1S.", DurationKind.Duration, DatatypeError.InvalidLexicalForm, 4)]
    [Arguments("PT1S\u000a", DurationKind.Duration, DatatypeError.InvalidCharacter, 4)]
    [Arguments("P999999999999999999D", DurationKind.Duration, DatatypeError.YearOrComponentCap, 1)]
    [Arguments("P111111111111111110D", DurationKind.Duration, DatatypeError.YearOrComponentCap, 1)]
    [Arguments("P100000000000000000D", DurationKind.Duration, DatatypeError.YearOrComponentCap, 1)]
    [Arguments("P999999999999999999Y", DurationKind.Duration, DatatypeError.YearOrComponentCap, 1)]
    [Arguments("P999999999999999999M", DurationKind.Duration, DatatypeError.YearOrComponentCap, 1)]
    [Arguments("P99999999999999999999M", DurationKind.Duration, DatatypeError.YearOrComponentCap, 1)]
    [Arguments("PT999999999999999999H", DurationKind.Duration, DatatypeError.YearOrComponentCap, 2)]
    [Arguments("PT999999999999999999M", DurationKind.Duration, DatatypeError.YearOrComponentCap, 2)]
    [Arguments("PT999999999999999999S", DurationKind.Duration, DatatypeError.YearOrComponentCap, 2)]
    [Arguments("P999999999999999999DX", DurationKind.Duration, DatatypeError.YearOrComponentCap, 1)]
    [Arguments("P999999999999999999Y1Y", DurationKind.Duration, DatatypeError.YearOrComponentCap, 1)]
    [Arguments("P999999999999999999D1D", DurationKind.Duration, DatatypeError.YearOrComponentCap, 1)]
    [Arguments("P999999999999999999.5D", DurationKind.Duration, DatatypeError.InvalidLexicalForm, 19)]
    [Arguments("P999999999999999999", DurationKind.Duration, DatatypeError.InvalidLexicalForm, 19)]
    [Arguments("PT999999999999999999S999999999999999999", DurationKind.Duration, DatatypeError.YearOrComponentCap, 2)]
    [Arguments("PT18446744073709551615S", DurationKind.Duration, DatatypeError.YearOrComponentCap, 2)]
    [Arguments("PT18446744073709551616S", DurationKind.Duration, DatatypeError.YearOrComponentCap, 2)]
    [Arguments("", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 0)]
    [Arguments("P", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("PT", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("-", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("-P", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 2)]
    [Arguments("P1", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 2)]
    [Arguments("P1YT", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 3)]
    [Arguments("PT1", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("PT1H", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("P1Y2M3DT4H5M6S", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 6)]
    [Arguments("-P1Y2M3DT4H5M6S", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 7)]
    [Arguments("PT1M", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("P1D", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 2)]
    [Arguments("P0D", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 2)]
    [Arguments("-P0D", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 3)]
    [Arguments("PT0S", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("-PT0S", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 2)]
    [Arguments("PT1.S", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("PT.5S", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("PT1.5M", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("PT1.5H", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("P1.5D", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 2)]
    [Arguments("P1.5Y", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 2)]
    [Arguments("PT1.5S", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("PT1.50S", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("PT0.5S", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("PT10.0S", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("P1Y1Y", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 4)]
    [Arguments("P1M1Y", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 4)]
    [Arguments("PT1M1H", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("PT1S1M", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("P1DT", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 2)]
    [Arguments("PTT1S", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("P1DTT1S", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 2)]
    [Arguments("PT1S1S", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("P1D1D", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 2)]
    [Arguments("P1Y2D3M", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 4)]
    [Arguments("PT-1S", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("P-1D", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("+P1D", DurationKind.YearMonth, DatatypeError.InvalidCharacter, 0)]
    [Arguments("p1d", DurationKind.YearMonth, DatatypeError.InvalidCharacter, 0)]
    [Arguments("P1d", DurationKind.YearMonth, DatatypeError.InvalidCharacter, 2)]
    [Arguments("P 1D", DurationKind.YearMonth, DatatypeError.InvalidCharacter, 1)]
    [Arguments(" P1D", DurationKind.YearMonth, DatatypeError.InvalidCharacter, 0)]
    [Arguments("P1D ", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 2)]
    [Arguments("P1\u0009D", DurationKind.YearMonth, DatatypeError.InvalidCharacter, 2)]
    [Arguments("P\u0661D", DurationKind.YearMonth, DatatypeError.InvalidCharacter, 1)]
    [Arguments("P1Dx", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 2)]
    [Arguments("xP1D", DurationKind.YearMonth, DatatypeError.InvalidCharacter, 0)]
    [Arguments("P1X", DurationKind.YearMonth, DatatypeError.InvalidCharacter, 2)]
    [Arguments("PT1X", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("P1,5D", DurationKind.YearMonth, DatatypeError.InvalidCharacter, 2)]
    [Arguments("P1.D", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 3)]
    [Arguments("P.5D", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("PT1.5.5S", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("PT1..5S", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("P1YT1", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 3)]
    [Arguments("P1Y2", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 4)]
    [Arguments("P1Y2MT", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 5)]
    [Arguments("P1YT1.5", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 3)]
    [Arguments("PT0.S", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("PT1S.", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("PT1S\u000a", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("P9999999999999999D", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 17)]
    [Arguments("P99999999999999999D", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 18)]
    [Arguments("P999999999999999999D", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 19)]
    [Arguments("P099999999999999999D", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 19)]
    [Arguments("P00099999999999999999D", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 21)]
    [Arguments(
        "P0000000000000000000000000000000000000000D",
        DurationKind.YearMonth,
        DatatypeError.InvalidLexicalForm,
        41
    )]
    [Arguments(
        "P00000000000000000000000000000000000000001D",
        DurationKind.YearMonth,
        DatatypeError.InvalidLexicalForm,
        42
    )]
    [Arguments("P111111111111111110D", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 19)]
    [Arguments("P100000000000000000D", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 19)]
    [Arguments("P999999999999999999Y", DurationKind.YearMonth, DatatypeError.YearOrComponentCap, 1)]
    [Arguments("P999999999999999999M", DurationKind.YearMonth, DatatypeError.YearOrComponentCap, 1)]
    [Arguments("P99999999999999999999M", DurationKind.YearMonth, DatatypeError.YearOrComponentCap, 1)]
    [Arguments("PT99999999999999999H", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("PT999999999999999999H", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("PT99999999999999999M", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("PT999999999999999999M", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("PT99999999999999999S", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("PT999999999999999999S", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("PT099999999999999999S", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("PT00000000000000000S", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("PT000000000000000000S", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("P999999999999999999DX", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 19)]
    [Arguments("P999999999999999999Y1Y", DurationKind.YearMonth, DatatypeError.YearOrComponentCap, 1)]
    [Arguments("P999999999999999999D1D", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 19)]
    [Arguments("P999999999999999999.5D", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 19)]
    [Arguments("P999999999999999999", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 19)]
    [Arguments("PT999999999999999999S999999999999999999", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("PT999999999999S", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("PT1000000000000S", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("PT1000000000001S", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("PT1000000000000.5S", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("P1000000000000D", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 14)]
    [Arguments("P1000000000001D", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 14)]
    [Arguments("PT1000000000000H", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("PT1000000000001H", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("PT1000000000000M", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("PT1000000000001M", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments(
        "P1000000000001DT1000000000001H1000000000001M1000000000001.999999999999999999S",
        DurationKind.YearMonth,
        DatatypeError.InvalidLexicalForm,
        14
    )]
    [Arguments(
        "P1000000000000DT1000000000000H1000000000000M1000000000000.999999999999999999S",
        DurationKind.YearMonth,
        DatatypeError.InvalidLexicalForm,
        14
    )]
    [Arguments(
        "P1000000000000DT1000000000000H1000000000000M1000000000000S",
        DurationKind.YearMonth,
        DatatypeError.InvalidLexicalForm,
        14
    )]
    [Arguments("PT0.1S", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("PT0.12S", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("PT0.123456789012345678S", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("PT0.1234567890123456789S", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("PT0.12345678901234567890S", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("PT1.123456789012345678S", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("PT1.1234567890123456789S", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("PT18446744073709551615S", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("PT18446744073709551616S", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("PT0.000000000000000000S", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("PT0.0000000000000000000S", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("PT0.0000000000000000001S", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("PT0.0000000000000000001S", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("PT5.999999999999999999S", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("PT5.9999999999999999999S", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("PT99999999999999999.999999999999999999S", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("PT99999999999999999.9999999999999999999S", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("PT99999999999.9999999S", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("PT184467440737S", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("PT184467440737.09551615S", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("PT184467440737.09551616S", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("PT18446744073.709551615S", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("PT18446744073.709551616S", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("PT1844674407.3709551615S", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("PT1844674407.3709551616S", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("P12Y11M30DT23H59M59.1234567S", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 9)]
    [Arguments("P1Y2M3DT4H5M6.7S", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 6)]
    [Arguments("P0Y0M0DT0H0M0.0S", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 6)]
    [Arguments("P0001Y0002M0003DT0004H0005M0006.0700S", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 15)]
    [Arguments("P01D", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 3)]
    [Arguments("PT007S", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("PT0S", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("P1DT0S", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 2)]
    [Arguments("-P1DT0.25S", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 3)]
    [Arguments("PT100H", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("PT100M", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("PT100S", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("P100D", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 4)]
    [Arguments("PT24H", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("PT60M", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("PT60S", DurationKind.YearMonth, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("", DurationKind.DayTime, DatatypeError.InvalidLexicalForm, 0)]
    [Arguments("P", DurationKind.DayTime, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("PT", DurationKind.DayTime, DatatypeError.InvalidLexicalForm, 2)]
    [Arguments("-", DurationKind.DayTime, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("-P", DurationKind.DayTime, DatatypeError.InvalidLexicalForm, 2)]
    [Arguments("P1", DurationKind.DayTime, DatatypeError.InvalidLexicalForm, 2)]
    [Arguments("P1Y", DurationKind.DayTime, DatatypeError.InvalidLexicalForm, 2)]
    [Arguments("P1YT", DurationKind.DayTime, DatatypeError.InvalidLexicalForm, 2)]
    [Arguments("PT1", DurationKind.DayTime, DatatypeError.InvalidLexicalForm, 3)]
    [Arguments("P1Y2M3DT4H5M6S", DurationKind.DayTime, DatatypeError.InvalidLexicalForm, 2)]
    [Arguments("-P1Y2M3DT4H5M6S", DurationKind.DayTime, DatatypeError.InvalidLexicalForm, 3)]
    [Arguments("P1M", DurationKind.DayTime, DatatypeError.InvalidLexicalForm, 2)]
    [Arguments("PT1.S", DurationKind.DayTime, DatatypeError.InvalidLexicalForm, 4)]
    [Arguments("PT.5S", DurationKind.DayTime, DatatypeError.InvalidLexicalForm, 2)]
    [Arguments("PT1.5M", DurationKind.DayTime, DatatypeError.InvalidLexicalForm, 3)]
    [Arguments("PT1.5H", DurationKind.DayTime, DatatypeError.InvalidLexicalForm, 3)]
    [Arguments("P1.5D", DurationKind.DayTime, DatatypeError.InvalidLexicalForm, 2)]
    [Arguments("P1.5Y", DurationKind.DayTime, DatatypeError.InvalidLexicalForm, 2)]
    [Arguments("P1Y1Y", DurationKind.DayTime, DatatypeError.InvalidLexicalForm, 2)]
    [Arguments("P1M1Y", DurationKind.DayTime, DatatypeError.InvalidLexicalForm, 2)]
    [Arguments("PT1M1H", DurationKind.DayTime, DatatypeError.InvalidLexicalForm, 5)]
    [Arguments("PT1S1M", DurationKind.DayTime, DatatypeError.InvalidLexicalForm, 5)]
    [Arguments("P1DT", DurationKind.DayTime, DatatypeError.InvalidLexicalForm, 4)]
    [Arguments("PTT1S", DurationKind.DayTime, DatatypeError.InvalidLexicalForm, 2)]
    [Arguments("P1DTT1S", DurationKind.DayTime, DatatypeError.InvalidLexicalForm, 4)]
    [Arguments("PT1S1S", DurationKind.DayTime, DatatypeError.InvalidLexicalForm, 5)]
    [Arguments("P1D1D", DurationKind.DayTime, DatatypeError.InvalidLexicalForm, 4)]
    [Arguments("P1Y2D3M", DurationKind.DayTime, DatatypeError.InvalidLexicalForm, 2)]
    [Arguments("PT-1S", DurationKind.DayTime, DatatypeError.InvalidLexicalForm, 2)]
    [Arguments("P-1D", DurationKind.DayTime, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("+P1D", DurationKind.DayTime, DatatypeError.InvalidCharacter, 0)]
    [Arguments("p1d", DurationKind.DayTime, DatatypeError.InvalidCharacter, 0)]
    [Arguments("P1d", DurationKind.DayTime, DatatypeError.InvalidCharacter, 2)]
    [Arguments("P 1D", DurationKind.DayTime, DatatypeError.InvalidCharacter, 1)]
    [Arguments(" P1D", DurationKind.DayTime, DatatypeError.InvalidCharacter, 0)]
    [Arguments("P1D ", DurationKind.DayTime, DatatypeError.InvalidCharacter, 3)]
    [Arguments("P1\u0009D", DurationKind.DayTime, DatatypeError.InvalidCharacter, 2)]
    [Arguments("P\u0661D", DurationKind.DayTime, DatatypeError.InvalidCharacter, 1)]
    [Arguments("P1Dx", DurationKind.DayTime, DatatypeError.InvalidCharacter, 3)]
    [Arguments("xP1D", DurationKind.DayTime, DatatypeError.InvalidCharacter, 0)]
    [Arguments("P1X", DurationKind.DayTime, DatatypeError.InvalidCharacter, 2)]
    [Arguments("PT1X", DurationKind.DayTime, DatatypeError.InvalidCharacter, 3)]
    [Arguments("P1,5D", DurationKind.DayTime, DatatypeError.InvalidCharacter, 2)]
    [Arguments("P1.D", DurationKind.DayTime, DatatypeError.InvalidLexicalForm, 3)]
    [Arguments("P.5D", DurationKind.DayTime, DatatypeError.InvalidLexicalForm, 1)]
    [Arguments("PT1.5.5S", DurationKind.DayTime, DatatypeError.InvalidLexicalForm, 5)]
    [Arguments("PT1..5S", DurationKind.DayTime, DatatypeError.InvalidLexicalForm, 4)]
    [Arguments("P1YT1", DurationKind.DayTime, DatatypeError.InvalidLexicalForm, 2)]
    [Arguments("P1Y2", DurationKind.DayTime, DatatypeError.InvalidLexicalForm, 2)]
    [Arguments("P1Y2MT", DurationKind.DayTime, DatatypeError.InvalidLexicalForm, 2)]
    [Arguments("P1YT1.5", DurationKind.DayTime, DatatypeError.InvalidLexicalForm, 2)]
    [Arguments("PT0.S", DurationKind.DayTime, DatatypeError.InvalidLexicalForm, 4)]
    [Arguments("PT1S.", DurationKind.DayTime, DatatypeError.InvalidLexicalForm, 4)]
    [Arguments("PT1S\u000a", DurationKind.DayTime, DatatypeError.InvalidCharacter, 4)]
    [Arguments("P999999999999999999D", DurationKind.DayTime, DatatypeError.YearOrComponentCap, 1)]
    [Arguments("P111111111111111110D", DurationKind.DayTime, DatatypeError.YearOrComponentCap, 1)]
    [Arguments("P100000000000000000D", DurationKind.DayTime, DatatypeError.YearOrComponentCap, 1)]
    [Arguments("P99999999999999999Y", DurationKind.DayTime, DatatypeError.InvalidLexicalForm, 18)]
    [Arguments("P999999999999999999Y", DurationKind.DayTime, DatatypeError.InvalidLexicalForm, 19)]
    [Arguments("P099999999999999999Y", DurationKind.DayTime, DatatypeError.InvalidLexicalForm, 19)]
    [Arguments("P99999999999999999Y99999999999999999M", DurationKind.DayTime, DatatypeError.InvalidLexicalForm, 18)]
    [Arguments("P99999999999999999M", DurationKind.DayTime, DatatypeError.InvalidLexicalForm, 18)]
    [Arguments("P999999999999999999M", DurationKind.DayTime, DatatypeError.InvalidLexicalForm, 19)]
    [Arguments("P99999999999999999999M", DurationKind.DayTime, DatatypeError.InvalidLexicalForm, 21)]
    [Arguments("PT999999999999999999H", DurationKind.DayTime, DatatypeError.YearOrComponentCap, 2)]
    [Arguments("PT999999999999999999M", DurationKind.DayTime, DatatypeError.YearOrComponentCap, 2)]
    [Arguments("PT999999999999999999S", DurationKind.DayTime, DatatypeError.YearOrComponentCap, 2)]
    [Arguments("P999999999999999999DX", DurationKind.DayTime, DatatypeError.YearOrComponentCap, 1)]
    [Arguments("P999999999999999999Y1Y", DurationKind.DayTime, DatatypeError.InvalidLexicalForm, 19)]
    [Arguments("P999999999999999999D1D", DurationKind.DayTime, DatatypeError.YearOrComponentCap, 1)]
    [Arguments("P999999999999999999.5D", DurationKind.DayTime, DatatypeError.InvalidLexicalForm, 19)]
    [Arguments("P999999999999999999", DurationKind.DayTime, DatatypeError.InvalidLexicalForm, 19)]
    [Arguments("PT999999999999999999S999999999999999999", DurationKind.DayTime, DatatypeError.YearOrComponentCap, 2)]
    [Arguments("PT18446744073709551615S", DurationKind.DayTime, DatatypeError.YearOrComponentCap, 2)]
    [Arguments("PT18446744073709551616S", DurationKind.DayTime, DatatypeError.YearOrComponentCap, 2)]
    [Arguments("P12Y11M30DT23H59M59.1234567S", DurationKind.DayTime, DatatypeError.InvalidLexicalForm, 3)]
    [Arguments("P1Y2M3DT4H5M6.7S", DurationKind.DayTime, DatatypeError.InvalidLexicalForm, 2)]
    [Arguments("P0Y0M0DT0H0M0.0S", DurationKind.DayTime, DatatypeError.InvalidLexicalForm, 2)]
    [Arguments("P0001Y0002M0003DT0004H0005M0006.0700S", DurationKind.DayTime, DatatypeError.InvalidLexicalForm, 5)]
    [Arguments("P00000000000000000000001Y", DurationKind.DayTime, DatatypeError.InvalidLexicalForm, 24)]
    [Arguments("P1Y13M", DurationKind.DayTime, DatatypeError.InvalidLexicalForm, 2)]
    [Arguments("P0Y100M", DurationKind.DayTime, DatatypeError.InvalidLexicalForm, 2)]
    public async Task Parse_RejectedForm_KeepsErrorKindAndOffset(
        string lexical,
        DurationKind kind,
        DatatypeError error,
        int offset
    )
    {
        var result = XsdDuration.Parse(lexical.AsSpan(), kind);

        await Assert.That(result.Success).IsFalse();
        await Assert.That(result.Error).IsEqualTo(error);
        await Assert.That(result.ErrorOffset).IsEqualTo(offset);
    }

    [Test]
    [Arguments(100)]
    [Arguments(4096)]
    public async Task Parse_LongFraction_IsAcceptedUpToTheDigitCap(int digits)
    {
        var fraction = new string('1', digits);

        var result = XsdDuration.Parse(("PT0." + fraction + "S").AsSpan());

        await Assert.That(result.Success).IsTrue();
        await Assert.That(result.Value.Months).IsEqualTo(0L);
        await Assert.That(result.Value.Seconds.ToString()).IsEqualTo("0." + fraction);
        await Assert.That(result.Value.Seconds.Scale).IsEqualTo(digits);
    }

    [Test]
    public async Task Parse_FractionBeyondTheDigitCap_ReportsTheFirstDigitOverTheCap()
    {
        var result = XsdDuration.Parse(("PT0." + new string('1', 4097) + "S").AsSpan());

        await Assert.That(result.Success).IsFalse();
        await Assert.That(result.Error).IsEqualTo(DatatypeError.DigitCap);
        await Assert.That(result.ErrorOffset).IsEqualTo(4100);
    }
}
