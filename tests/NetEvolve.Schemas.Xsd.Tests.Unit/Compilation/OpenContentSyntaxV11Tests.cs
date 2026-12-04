namespace NetEvolve.Schemas.Xsd.Tests.Unit.Compilation;

using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using static NetEvolve.Schemas.Xsd.Tests.Unit.Compilation.CompilationFixture;

/// <summary>Open content and wildcard name syntax rules of Structures 1.1.</summary>
public class OpenContentSyntaxV11Tests
{
    private static string Open(string mode, string processContents) =>
        $"<xs:openContent mode=\"{mode}\"><xs:any namespace=\"http://open.com/\" processContents=\"{processContents}\"/></xs:openContent>";

    private static string Pair(string baseOpen, string derivedOpen) =>
        $"<xs:complexType name=\"B\">{baseOpen}<xs:sequence><xs:element name=\"a\" maxOccurs=\"unbounded\"/></xs:sequence></xs:complexType>"
        + $"<xs:complexType name=\"R\"><xs:complexContent><xs:restriction base=\"t:B\">{derivedOpen}<xs:sequence><xs:element name=\"a\" maxOccurs=\"unbounded\"/></xs:sequence></xs:restriction></xs:complexContent></xs:complexType>";

    [Test]
    [Arguments("strict", "strict", 0)]
    [Arguments("strict", "lax", 1)]
    [Arguments("lax", "strict", 0)]
    [Arguments("lax", "skip", 1)]
    [Arguments("skip", "skip", 0)]
    public async Task Restriction_OpenContentMustNotAssessMoreWeaklyThanTheBase(
        string baseProcess,
        string process,
        int expected
    )
    {
        var compilation = Compile(Schema(Pair(Open("suffix", baseProcess), Open("suffix", process))), XsdVersion.V11);

        await Assert
            .That(Describe(compilation).Split('\n', StringSplitOptions.RemoveEmptyEntries).Length)
            .IsEqualTo(expected);
    }

    [Test]
    [Arguments("none", 1)]
    [Arguments("suffix", 0)]
    public async Task OpenContent_WithModeNone_MustNotHaveAnyChild(string mode, int expected)
    {
        var compilation = Compile(
            Schema(
                $"<xs:complexType name=\"c\">{Open(mode, "lax")}<xs:sequence><xs:element name=\"a\"/></xs:sequence></xs:complexType>"
            ),
            XsdVersion.V11
        );

        await Assert.That(Codes(compilation).FindAll(c => c == XsdRuleCodes.SrcCt).Count).IsEqualTo(expected);
    }

    [Test]
    [Arguments("id=\"a\"", "id=\" a \"", 1)]
    [Arguments("id=\"a\"", "id=\"b\"", 0)]
    public async Task Id_IsUniqueAfterWhitespaceCollapse(string first, string second, int expected)
    {
        var compilation = Compile(
            Schema($"<xs:element name=\"d\" {first}/><xs:element name=\"e\" {second}/>"),
            XsdVersion.V11
        );

        await Assert
            .That(Describe(compilation).Split('\n', StringSplitOptions.RemoveEmptyEntries).Length)
            .IsEqualTo(expected);
    }

    [Test]
    [Arguments("minOccurs=\"1\"", 1)]
    [Arguments("maxOccurs=\"unbounded\"", 1)]
    [Arguments("", 0)]
    public async Task OpenContent_AnyChild_HasNoOccurrenceAttributes(string occurs, int expected)
    {
        var compilation = Compile(
            Schema(
                $"<xs:complexType name=\"c\"><xs:openContent><xs:any namespace=\"##other\" {occurs}/></xs:openContent><xs:sequence/></xs:complexType>"
            ),
            XsdVersion.V11
        );

        await Assert
            .That(Describe(compilation).Split('\n', StringSplitOptions.RemoveEmptyEntries).Length)
            .IsEqualTo(expected);
    }

    [Test]
    [Arguments("maxOccurs=\"2\"", 1)]
    [Arguments("", 0)]
    public async Task DefaultOpenContent_AnyChild_HasNoOccurrenceAttributes(string occurs, int expected)
    {
        var compilation = Compile(
            Schema($"<xs:defaultOpenContent><xs:any namespace=\"##other\" {occurs}/></xs:defaultOpenContent>"),
            XsdVersion.V11
        );

        await Assert
            .That(Describe(compilation).Split('\n', StringSplitOptions.RemoveEmptyEntries).Length)
            .IsEqualTo(expected);
    }

    [Test]
    [Arguments("xml:xml:lang", 1)]
    [Arguments("xml:lang", 0)]
    public async Task NotQName_MustBeAQName(string name, int expected)
    {
        var compilation = Compile(
            Schema(
                $"<xs:complexType name=\"c\"><xs:sequence/><xs:anyAttribute notNamespace=\"http://www.w3.org/2001/XMLSchema-instance\" notQName=\"{name}\"/></xs:complexType>"
            ),
            XsdVersion.V11
        );

        await Assert
            .That(Describe(compilation).Split('\n', StringSplitOptions.RemoveEmptyEntries).Length)
            .IsEqualTo(expected);
    }
}
