namespace NetEvolve.Schemas.XPath.Tests.Unit.Formatting.Dates;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Formatting.Dates;

/// <summary>The name tables of the date formatting (#83): the registry, the shape of every table, and the casing helper.</summary>
public class DateNamesRegistryTests
{
    public static IEnumerable<Func<string>> Languages() =>
        DateNamesRegistry.Languages().Select(l => (Func<string>)(() => l));

    private static bool Plain(string name) => name.Length > 0 && char.IsUpper(name[0]) && name.Trim() == name;

    [Test]
    public async Task Languages_AreTheDocumentedSet() =>
        await Assert.That(DateNamesRegistry.Languages()).IsEquivalentTo(["en", "de", "fr", "es", "it", "nl"]);

    [Test]
    [MethodDataSource(nameof(Languages))]
    public async Task Table_HasEveryName(string language)
    {
        var names = DateNamesRegistry.Resolve(language, out var fallback);

        await Assert.That(fallback).IsFalse();
        await Assert.That(names.Language).IsEqualTo(language);
        await Assert.That(names.Months.Length).IsEqualTo(12);
        await Assert.That(names.MonthAbbreviations.Length).IsEqualTo(12);
        await Assert.That(names.Days.Length).IsEqualTo(7);
        await Assert.That(names.DayAbbreviations.Length).IsEqualTo(7);
        await Assert.That(names.DayPeriods.Length).IsEqualTo(2);
        await Assert.That(names.Eras.Length).IsEqualTo(2);
        await Assert
            .That(
                names
                    .Months.Concat(names.MonthAbbreviations)
                    .Concat(names.Days)
                    .Concat(names.DayAbbreviations)
                    .All(Plain)
            )
            .IsTrue();
        await Assert.That(names.Months.Distinct().Count()).IsEqualTo(12);
        await Assert.That(names.Days.Distinct().Count()).IsEqualTo(7);
    }

    [Test]
    [MethodDataSource(nameof(Languages))]
    public async Task Table_AbbreviationsAreNotLongerThanTheName(string language)
    {
        var names = DateNamesRegistry.Resolve(language, out _);

        for (var i = 0; i < 12; i++)
        {
            await Assert.That(names.MonthAbbreviations[i].Length).IsLessThanOrEqualTo(names.Months[i].Length);
        }

        for (var i = 0; i < 7; i++)
        {
            await Assert.That(names.DayAbbreviations[i].Length).IsLessThanOrEqualTo(names.Days[i].Length);
        }
    }

    [Test]
    [Arguments(null, "en", false)]
    [Arguments("", "en", false)]
    [Arguments("EN-us", "en", false)]
    [Arguments("it", "it", false)]
    [Arguments("NL-be", "nl", false)]
    [Arguments("ja", "en", true)]
    [Arguments("e", "en", true)]
    [Arguments("1e", "en", true)]
    [Arguments("en-", "en", true)]
    public async Task Resolve_SelectsByThePrimarySubtag(string? tag, string expected, bool fallback)
    {
        var names = DateNamesRegistry.Resolve(tag, out var actual);

        await Assert.That(names.Language).IsEqualTo(expected);
        await Assert.That(actual).IsEqualTo(fallback);
    }

    [Test]
    [Arguments("März", "MÄRZ", "märz")]
    [Arguments("Août", "AOÛT", "août")]
    [Arguments("Lunedì", "LUNEDÌ", "lunedì")]
    [Arguments("Sábado", "SÁBADO", "sábado")]
    [Arguments("ß÷×", "ß÷×", "ß÷×")]
    [Arguments("ÿ", "ÿ", "ÿ")]
    [Arguments("Ñ-ñ", "Ñ-Ñ", "ñ-ñ")]
    [Arguments("", "", "")]
    public async Task Casing_MapsAsciiAndLatin1Letters(string text, string upper, string lower)
    {
        await Assert.That(DateCasing.Upper(text)).IsEqualTo(upper);
        await Assert.That(DateCasing.Lower(text)).IsEqualTo(lower);
    }

    [Test]
    public async Task Casing_UnchangedText_IsTheSameInstance()
    {
        const string text = "SAME";

        await Assert.That(ReferenceEquals(DateCasing.Upper(text), text)).IsTrue();
    }
}
