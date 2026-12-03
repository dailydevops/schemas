namespace NetEvolve.Schemas.XPath.Tests.Unit.Formatting.Dates;

using System;
using System.Linq;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Formatting.Dates;

/// <summary>The parsing of the picture string of <c>format-dateTime</c>: literals, escapes, markers, and the width and presentation modifiers.</summary>
public class DatePictureTests
{
    private static DatePicture Parse(string picture) =>
        DatePicture.TryParse(picture, out var result, out var problem)
            ? result!
            : throw new InvalidOperationException(problem);

    private static string? Problem(string picture) =>
        DatePicture.TryParse(picture, out _, out var problem) ? null : problem;

    [Test]
    public async Task TryParse_EmptyPicture_HasNoParts() => await Assert.That(Parse(string.Empty).Parts).IsEmpty();

    [Test]
    public async Task TryParse_EscapedBrackets_AreLiteralText()
    {
        var parts = Parse("[[a]] [[[Y]]]").Parts;

        await Assert.That(parts.Count).IsEqualTo(3);
        await Assert.That(parts[0]).IsEqualTo("[a] [");
        await Assert.That(((DatePicture.Marker)parts[1]).Component).IsEqualTo('Y');
        await Assert.That(parts[2]).IsEqualTo("]");
    }

    [Test]
    public async Task TryParse_LiteralsAndMarkers_KeepTheirOrder()
    {
        var parts = Parse("on [D01] of [MNn]!").Parts;

        await Assert
            .That(parts.Select(p => p is string text ? text : ((DatePicture.Marker)p).Component.ToString()))
            .IsEquivalentTo(["on ", "D", " of ", "M", "!"]);
    }

    [Test]
    [Arguments("[ Y 0 0 0 1 ]", 4)]
    [Arguments("[\tD\n01\r]", 2)]
    public async Task TryParse_WhiteSpaceInsideAMarker_IsIgnored(string picture, int digits)
    {
        var marker = (DatePicture.Marker)Parse(picture).Parts.Single();

        await Assert.That(marker.Integer!.MinimumDigits).IsEqualTo(digits);
    }

    [Test]
    public async Task TryParse_MarkerLongerThanTheStackBuffer_IsParsed()
    {
        var padding = new string(' ', 300);
        var marker = (DatePicture.Marker)Parse($"[Y{padding}0001{padding}]").Parts.Single();

        await Assert.That(marker.Integer!.MinimumDigits).IsEqualTo(4);
    }

    [Test]
    [Arguments("[Y,2-4]", 2, 4, true)]
    [Arguments("[Y,*-3]", 0, 3, true)]
    [Arguments("[Y,5-*]", 5, 0, true)]
    [Arguments("[Y,*]", 0, 0, true)]
    [Arguments("[Y,3]", 3, 0, true)]
    [Arguments("[Y,1000]", 1000, 0, true)]
    [Arguments("[Y,0007]", 7, 0, true)]
    [Arguments("[Y]", 0, 0, false)]
    [Arguments("[Y,a]", 0, 0, false)]
    public async Task TryParse_WidthModifier(string picture, int min, int max, bool hasWidth)
    {
        var marker = (DatePicture.Marker)Parse(picture).Parts.Single();

        await Assert.That(marker.Min).IsEqualTo(min);
        await Assert.That(marker.Max).IsEqualTo(max);
        await Assert.That(marker.HasWidth).IsEqualTo(hasWidth);
    }

    [Test]
    [Arguments("[Y,0]")]
    [Arguments("[Y,1001]")]
    [Arguments("[Y,99999999999]")]
    [Arguments("[Y,2-0]")]
    [Arguments("[Y,2-1001]")]
    [Arguments("[Y,5-2]")]
    public async Task TryParse_InvalidWidthModifier_IsAProblem(string picture) =>
        await Assert.That(Problem(picture)).IsNotNull();

    [Test]
    [Arguments("[")]
    [Arguments("[Y")]
    [Arguments("[Y[")]
    [Arguments("a]")]
    [Arguments("[]")]
    [Arguments("[X]")]
    [Arguments("[ ]")]
    [Arguments("[Y1,2-]")]
    public async Task TryParse_InvalidPicture_IsAProblem(string picture) =>
        await Assert.That(Problem(picture)).IsNotNull();

    [Test]
    [Arguments("[D1o]", true, false)]
    [Arguments("[D1c]", false, false)]
    [Arguments("[D1o(-er)]", true, false)]
    [Arguments("[D1c(-er)]", false, false)]
    [Arguments("[D1ot]", true, true)]
    [Arguments("[D1ct]", false, true)]
    [Arguments("[D1o(-er)t]", true, true)]
    [Arguments("[D1t]", false, true)]
    [Arguments("[D1a]", false, false)]
    [Arguments("[D1]", false, false)]
    public async Task TryParse_SecondModifier_OrdinalAndTraditional(string picture, bool ordinal, bool traditional)
    {
        var marker = (DatePicture.Marker)Parse(picture).Parts.Single();

        await Assert.That(marker.Integer!.Ordinal).IsEqualTo(ordinal);
        await Assert.That(marker.Traditional).IsEqualTo(traditional);
    }

    [Test]
    [Arguments("[YWw]", "WordsTitle")]
    [Arguments("[DW]", "WordsUpper")]
    [Arguments("[Dw]", "WordsLower")]
    [Arguments("[DI]", "RomanUpper")]
    [Arguments("[Di]", "RomanLower")]
    [Arguments("[DA]", "AlphaUpper")]
    [Arguments("[Da]", "AlphaLower")]
    [Arguments("[D1]", "Decimal")]
    [Arguments("[Dwo]", "WordsLower")]
    public async Task TryParse_Presentation_ChoosesTheSequence(string picture, string sequence)
    {
        var marker = (DatePicture.Marker)Parse(picture).Parts.Single();

        await Assert.That(marker.Integer!.Sequence.ToString()).IsEqualTo(sequence);
    }

    [Test]
    [Arguments("[MN]", "Upper")]
    [Arguments("[Mn]", "Lower")]
    [Arguments("[MNn]", "Title")]
    [Arguments("[FNn]", "Title")]
    [Arguments("[F]", "Title")]
    [Arguments("[P]", "Lower")]
    [Arguments("[PN]", "Upper")]
    [Arguments("[E1]", "Lower")]
    [Arguments("[C]", "Lower")]
    public async Task TryParse_NameComponents_HaveANameStyle(string picture, string style)
    {
        var marker = (DatePicture.Marker)Parse(picture).Parts.Single();

        await Assert.That(marker.Name.ToString()).IsEqualTo(style);
    }

    [Test]
    public async Task TryParse_NameOnANumericComponent_UsesTheDefaultNumbering()
    {
        var marker = (DatePicture.Marker)Parse("[YN]").Parts.Single();

        await Assert.That(marker.Name.ToString()).IsEqualTo("None");
        await Assert.That(marker.Integer!.Sequence.ToString()).IsEqualTo("Decimal");
    }

    [Test]
    [Arguments("[Z]", 2, ":", true)]
    [Arguments("[ZZ]", 2, ":", true)]
    [Arguments("[z]", 2, ":", true)]
    [Arguments("[Z0]", 1, ":", false)]
    [Arguments("[Z0000]", 2, "", true)]
    [Arguments("[z00~00]", 2, "~", true)]
    public async Task TryParse_TimeZone_ReadsTheDigitPattern(
        string picture,
        int hours,
        string separator,
        bool minutesRequired
    )
    {
        var marker = (DatePicture.Marker)Parse(picture).Parts.Single();

        await Assert.That(marker.Zone).IsNotNull();
        await Assert.That(marker.Zone!.HoursWidth).IsEqualTo(hours);
        await Assert.That(marker.Zone.Separator).IsEqualTo(separator);
        await Assert.That(marker.Zone.MinutesRequired).IsEqualTo(minutesRequired);
    }

    [Test]
    [Arguments("[ZZ]", true)]
    [Arguments("[Z]", false)]
    [Arguments("[zZ]", false)]
    public async Task TryParse_TimeZoneLetter_IsMilitaryForTheCapitalComponentOnly(string picture, bool military) =>
        await Assert.That(((DatePicture.Marker)Parse(picture).Parts.Single()).Military).IsEqualTo(military);

    [Test]
    public async Task TryParse_MinimumWidth_WidensADecimalPicture()
    {
        var marker = (DatePicture.Marker)Parse("[D1,3]").Parts.Single();

        await Assert.That(marker.Integer!.MinimumDigits).IsEqualTo(3);
    }
}
