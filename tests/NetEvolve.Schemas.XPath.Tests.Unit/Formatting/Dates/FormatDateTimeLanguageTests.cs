namespace NetEvolve.Schemas.XPath.Tests.Unit.Formatting.Dates;

using System.Threading.Tasks;

/// <summary>
/// The localized names of <c>format-date</c>, <c>format-dateTime</c>, and <c>format-time</c> (#83): the months, the days, the day
/// periods, and the eras of English, German, French, Spanish, Italian, and Dutch, the abbreviation by a maximum width, the case
/// presentations, the matching of the language tag, and the <c>[Language: en]</c> fallback for every other language.
/// </summary>
public class FormatDateTimeLanguageTests
{
    // 2003-03-03 is a Monday, 2003-08-04 is a Monday, 2003-09-07 is a Sunday.
    [Test]
    [Arguments("de", "2003-03-03", "[FNn], [D1]. [MNn] [Y]", "Montag, 3. März 2003")]
    [Arguments("de", "2003-09-07", "[FNn] [MNn]", "Sonntag September")]
    [Arguments("de", "2003-03-03", "[FN] [MN]", "MONTAG MÄRZ")]
    [Arguments("de", "2003-03-03", "[Fn] [Mn]", "montag märz")]
    [Arguments("de", "2003-03-03", "[FNn,*-3] [MNn,*-3]", "Mo Mär")]
    [Arguments("de", "2003-03-03", "[FNn,*-1] [MNn,*-2]", "M Mä")]
    [Arguments("fr", "2003-08-04", "[FNn] [D] [MNn]", "Lundi 4 Août")]
    [Arguments("fr", "2003-08-04", "[MN]", "AOÛT")]
    [Arguments("fr", "2003-08-04", "[MNn,*-3]", "Aoû")]
    [Arguments("fr", "2003-09-07", "[FNn,*-4] [MNn,*-5]", "Dim. Sept.")]
    [Arguments("fr", "2003-12-25", "[MNn]", "Décembre")]
    [Arguments("es", "2003-09-07", "[FNn] [D] de [Mn] de [Y]", "Domingo 7 de septiembre de 2003")]
    [Arguments("es", "2003-03-05", "[FN] [MN]", "MIÉRCOLES MARZO")]
    [Arguments("es", "2003-03-08", "[FNn,*-3]", "Sáb")]
    [Arguments("es", "2003-09-07", "[MNn,*-4]", "Sept")]
    [Arguments("it", "2003-03-03", "[FNn] [D] [Mn]", "Lunedì 3 marzo")]
    [Arguments("it", "2003-03-03", "[FN]", "LUNEDÌ")]
    [Arguments("it", "2003-09-07", "[FNn,*-3] [MNn,*-3]", "Dom Set")]
    [Arguments("nl", "2003-09-07", "[FNn] [D] [Mn]", "Zondag 7 september")]
    [Arguments("nl", "2003-09-07", "[FNn,*-2]", "Zo")]
    [Arguments("nl", "2003-03-03", "[MNn,*-3]", "Mrt")]
    [Arguments("nl", "2003-03-31", "[MNn,*-4]", "Mrt")]
    [Arguments("en", "2003-09-07", "[FNn], [MNn] [D1o]", "Sunday, September 7th")]
    [Arguments("en", "2003-09-07", "[FNn,*-3] [MNn,*-3]", "Sun Sep")]
    public async Task Names_OfASupportedLanguage_AreLocalized(
        string language,
        string value,
        string picture,
        string expected
    ) =>
        await Assert
            .That(FormatDateTimeHarness.Format("format-date", value, picture, language, null))
            .IsEqualTo(expected);

    [Test]
    [Arguments("de", "09:15:06", "[Pn]|[PNn]|[PN]", "am|AM|AM")]
    [Arguments("de", "15:15:06", "[Pn]|[PNn]|[PN]", "pm|PM|PM")]
    [Arguments("fr", "09:15:06", "[P]", "am")]
    [Arguments("es", "09:15:06", "[PNn]", "a. m.")]
    [Arguments("es", "15:15:06", "[PN]", "P. M.")]
    [Arguments("es", "15:15:06", "[Pn]", "p. m.")]
    [Arguments("it", "00:00:00", "[PN]", "AM")]
    [Arguments("it", "12:00:00", "[Pn]", "pm")]
    [Arguments("nl", "11:59:59", "[PNn]", "a.m.")]
    [Arguments("nl", "23:59:59", "[Pn]", "p.m.")]
    [Arguments("es", "15:15:06", "[P,1-1]", "p")]
    [Arguments("en", "15:15:06", "[PNn]", "Pm")]
    public async Task DayPeriods_OfASupportedLanguage_AreLocalized(
        string language,
        string value,
        string picture,
        string expected
    ) =>
        await Assert
            .That(FormatDateTimeHarness.Format("format-time", value, picture, language, null))
            .IsEqualTo(expected);

    [Test]
    [Arguments("de", "[ENn]", "-0044-03-15", "v. Chr.")]
    [Arguments("de", "[ENn]", "2003-03-15", "n. Chr.")]
    [Arguments("de", "[EN]", "-0044-03-15", "V. CHR.")]
    [Arguments("fr", "[ENn]", "-0044-03-15", "av. J.-C.")]
    [Arguments("fr", "[ENn]", "2003-03-15", "ap. J.-C.")]
    [Arguments("es", "[ENn]", "-0044-03-15", "a. C.")]
    [Arguments("es", "[ENn]", "2003-03-15", "d. C.")]
    [Arguments("it", "[ENn]", "-0044-03-15", "a.C.")]
    [Arguments("it", "[ENn]", "2003-03-15", "d.C.")]
    [Arguments("nl", "[ENn]", "-0044-03-15", "v.Chr.")]
    [Arguments("nl", "[ENn]", "2003-03-15", "n.Chr.")]
    [Arguments("en", "[EN]", "-0044-03-15", "BC")]
    [Arguments("en", "[EN]", "2003-03-15", "AD")]
    public async Task Eras_OfASupportedLanguage_AreLocalized(
        string language,
        string picture,
        string value,
        string expected
    ) =>
        await Assert
            .That(FormatDateTimeHarness.Format("format-date", value, picture, language, null))
            .IsEqualTo(expected);

    [Test]
    [Arguments("2003-03-03T14:05:09", "[FNn], [D1]. [MNn] [Y] [H01]:[m01] [PN]", "Montag, 3. März 2003 14:05 PM")]
    public async Task DateTime_InGerman_MixesNamesAndNumbers(string value, string picture, string expected) =>
        await Assert
            .That(FormatDateTimeHarness.Format("format-dateTime", value, picture, "de", null))
            .IsEqualTo(expected);

    [Test]
    [Arguments("de")]
    [Arguments("DE")]
    [Arguments("de-AT")]
    [Arguments("de-de")]
    [Arguments("de-Latn-DE")]
    [Arguments("de-1996")]
    public async Task Language_TagsOfAGermanVariant_SelectGermanWithoutAMarker(string language) =>
        await Assert
            .That(FormatDateTimeHarness.Format("format-date", "2003-03-03", "[MNn]", language, null))
            .IsEqualTo("März");

    [Test]
    [Arguments("ja")]
    [Arguments("pt-BR")]
    [Arguments("xib")]
    [Arguments("zh-Hans")]
    [Arguments("de-")]
    [Arguments("-de")]
    [Arguments("de--AT")]
    [Arguments("d3")]
    [Arguments("deutschland")]
    [Arguments("de-abcdefghi")]
    [Arguments("de AT")]
    [Arguments("dé")]
    [Arguments("-")]
    public async Task Language_WithoutATableOrNotWellFormed_FallsBackToEnglishWithTheMarker(string language) =>
        await Assert
            .That(FormatDateTimeHarness.Format("format-date", "2003-03-03", "[MNn]", language, null))
            .IsEqualTo("[Language: en]March");

    [Test]
    [Arguments("fr", "CB", "[Calendar: AD]Mars")]
    [Arguments("fr", "ISO", "Mars")]
    [Arguments("ja", "CB", "[Language: en][Calendar: AD]March")]
    public async Task LanguageAndCalendar_FallBackIndependently(string language, string calendar, string expected) =>
        await Assert
            .That(FormatDateTimeHarness.Format("format-date", "2003-03-03", "[MNn]", language, calendar))
            .IsEqualTo(expected);

    [Test]
    public async Task Language_Absent_IsTheDefaultEnglish() =>
        await Assert
            .That(FormatDateTimeHarness.Format("format-date", "2003-03-03", "[FNn] [MNn]", null, null))
            .IsEqualTo("Monday March");

    [Test]
    public async Task TwoArguments_UseEnglish() =>
        await Assert
            .That(FormatDateTimeHarness.Format("format-date", "2003-03-03", "[FNn] [MNn]"))
            .IsEqualTo("Monday March");

    [Test]
    [Arguments("de", "format-date", "2003-03-03", "[Y]-[M01]-[D01]", "2003-03-03")]
    [Arguments("fr", "format-time", "00:00:00", "[H01]:[m01]:[s01]", "00:00:00")]
    public async Task NumericComponents_DoNotDependOnTheLanguage(
        string language,
        string function,
        string value,
        string picture,
        string expected
    ) => await Assert.That(FormatDateTimeHarness.Format(function, value, picture, language, null)).IsEqualTo(expected);

    [Test]
    [Arguments("de")]
    [Arguments("fr")]
    [Arguments("xx")]
    public async Task ComponentNotAvailable_StaysAnErrorInEveryLanguage(string language) =>
        await Assert
            .That(FormatDateTimeHarness.Format("format-time", "10:00:00", "[MNn]", language, null))
            .IsEqualTo("error:FOFD1350");
}
