namespace NetEvolve.Schemas.Schematron.Tests.Unit.Loading.XInclude;

using NetEvolve.Schemas.Schematron.Tests.Unit.Loading.Inclusion;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Loading.XInclude.XIncludeFixture;

/// <summary>The language fixup of XInclude 1.0, section 4.5.6: an included top-level element states the language in its scope.</summary>
public class XIncludeLanguageTests
{
    private static string Run(string including, string part, string attributes = "")
    {
        var files = new FakeResources().Add("file:///a/part.xml", part);
        var outcome = XIncludeFixture.Run(
            including.Replace("{inc}", Inc("part.xml", attributes), StringComparison.Ordinal),
            files
        );
        return Dump(FirstChildElement(outcome.Document));
    }

    private const string Plain = "<root xmlns:xi=\"" + Xi + "\">{inc}</root>";
    private const string English = "<root xmlns:xi=\"" + Xi + "\" xml:lang=\"en\">{inc}</root>";

    [Test]
    public async Task Fixup_SourceWithoutLanguageInEnglishContext_GetsTheEmptyLanguage() =>
        await Assert.That(Run(English, "<p/>")).IsEqualTo("<p base=\"part.xml\" lang=\"\"></p>");

    [Test]
    public async Task Fixup_SourceLanguageInContextWithoutLanguage_IsStated() =>
        await Assert.That(Run(Plain, "<p xml:lang=\"de\"/>")).IsEqualTo("<p lang=\"de\" base=\"part.xml\"></p>");

    [Test]
    public async Task Fixup_InheritedSourceLanguage_IsStated() =>
        await Assert
            .That(Run(Plain, "<r xml:lang=\"fr\"><p/></r>", " xpointer=\"element(/1/1)\""))
            .IsEqualTo("<p base=\"part.xml\" lang=\"fr\"></p>");

    [Test]
    public async Task Fixup_EqualLanguages_AddNothing() =>
        await Assert
            .That(Run(English, "<r xml:lang=\"en\"><p/></r>", " xpointer=\"element(/1/1)\""))
            .IsEqualTo("<p base=\"part.xml\"></p>");

    [Test]
    public async Task Fixup_LanguageOfTheIncludeElement_IsTheContext() =>
        await Assert.That(Run(Plain, "<p/>", " xml:lang=\"en\"")).IsEqualTo("<p base=\"part.xml\" lang=\"\"></p>");

    [Test]
    public async Task Fixup_NestedElements_AreNotChanged() =>
        await Assert.That(Run(English, "<p><q/></p>")).IsEqualTo("<p base=\"part.xml\" lang=\"\"><q></q></p>");
}
