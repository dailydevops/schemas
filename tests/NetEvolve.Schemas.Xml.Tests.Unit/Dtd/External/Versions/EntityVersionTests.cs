namespace NetEvolve.Schemas.Xml.Tests.Unit.Dtd.External.Versions;

using System.Text.RegularExpressions;
using System.Threading;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Tests.Unit.Dtd.External.General;
using NetEvolve.Schemas.Xml.Tests.Unit.Dtd.External.Loader;
using static NetEvolve.Schemas.Xml.Tests.Unit.Dtd.External.General.GeneralHarness;

/// <summary>
/// Versions of entities and the DTD (XML 1.1, sections 4.3.4 and 2.8): every version pair of a document and an external
/// entity, and the 1.1 rules inside the internal subset, an external subset, and an external parameter entity.
/// </summary>
public class EntityVersionTests
{
    private const string Decl10 = "<?xml version=\"1.0\" encoding=\"UTF-8\"?>";
    private const string Decl11 = "<?xml version=\"1.1\" encoding=\"UTF-8\"?>";
    private const string ParameterUri = "http://example.org/doc/p.ent";
    private const string SubsetDocument = "<!DOCTYPE doc SYSTEM \"ext.dtd\"><doc>&i;</doc>";
    private const string ParameterDeclarations = "<!ENTITY % p SYSTEM \"p.ent\">%p;";

    private static GeneralRun ReadDoc(string version, string body, IResourceResolver resolver) =>
        Read($"<?xml version=\"{version}\"?>" + body, Options(LoaderHarness.Open(resolver)).WithXml11Processing(true));

    // The reader reports a normalized line end as a node of its own; the tests compare the text as one run.
    private static string Flat(GeneralRun run) => Regex.Replace(run.Events, "'\\|[TRC]'", string.Empty);

    private static RecordingResolver Subset(string text) =>
        new RecordingResolver().Add("http://example.org/doc/ext.dtd", LoaderHarness.Utf8(text));

    private static RecordingResolver Parameter(string text) =>
        new RecordingResolver().Add(ParameterUri, LoaderHarness.Utf8(text));

    [Test]
    [Arguments("1.0", Decl10, null)]
    [Arguments("1.0", Decl11, "XML0010")]
    [Arguments("1.0", "", null)]
    [Arguments("1.1", Decl10, null)]
    [Arguments("1.1", Decl11, null)]
    [Arguments("1.1", "", null)]
    public async Task EveryVersionPair_OfADocumentAndAnExternalEntity_IsAcceptedOrRejected(
        string document,
        string declaration,
        string? code,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var run = ReadDoc(document, Doc(ExternalE, "&e;"), Serving(declaration + "x"));

        await Assert.That(run.Code).IsEqualTo(code);
        await Assert.That(run.Status).IsEqualTo(code is null ? XmlReadStatus.Completed : XmlReadStatus.Error);
    }

    [Test]
    public async Task Entity_OfVersion11_ReportsTheNextLineCharactersAsLineEnds(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var run = ReadDoc("1.1", Doc(ExternalE, "&e;"), Serving(Decl11 + "a\u0085b\U00002028c\r\u0085d\re\r\nf"));

        await Assert.That(Flat(run)).IsEqualTo("<doc|T'a\nb\nc\nd\ne\nf'|/doc");
    }

    [Test]
    [Arguments("1.1", "")]
    [Arguments("1.1", Decl10)]
    [Arguments("1.0", "")]
    [Arguments("1.0", Decl10)]
    public async Task Entity_OfVersion10_KeepsTheNextLineCharacters(
        string document,
        string declaration,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var run = ReadDoc(document, Doc(ExternalE, "&e;"), Serving(declaration + "a\u0085b\U00002028c\r\nd"));

        await Assert.That(Flat(run)).IsEqualTo("<doc|T'a\u0085b\U00002028c\nd'|/doc");
    }

    [Test]
    [Arguments("\u007F")]
    [Arguments("\u0084")]
    [Arguments("\u009F")]
    [Arguments("\u0001")]
    [Arguments("\u000B")]
    public async Task Entity_OfVersion11_RejectsALiteralRestrictedCharacter(
        string character,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var run = ReadDoc("1.1", Doc(ExternalE, "&e;"), Serving(Decl11 + "a" + character + "b"));

        await Assert.That(run.Code).IsEqualTo("XML0002");
    }

    [Test]
    public async Task Entity_OfVersion10_InADocumentOfVersion11_RejectsTheRestrictedCharacters(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        // The W3C suite (ibm-1-1-not-wf-P77-ibm77n04 and others) expects a fatal error, see #2488.
        var run = ReadDoc("1.1", Doc(ExternalE, "&e;"), Serving(Decl10 + "\u007F\u009F"));

        await Assert.That(run.Code).IsEqualTo("XML0002");
    }

    [Test]
    public async Task Entity_OfVersion10_InADocumentOfVersion10_AcceptsTheControlCharactersOfVersion10(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var run = ReadDoc("1.0", Doc(ExternalE, "&e;"), Serving(Decl10 + "\u007F\u0085\u009F"));

        await Assert.That(run.Status).IsEqualTo(XmlReadStatus.Completed);
        await Assert.That(Flat(run)).IsEqualTo("<doc|T'\u007F\u0085\u009F'|/doc");
    }

    [Test]
    public async Task EntityValue_InTheInternalSubsetOfVersion11_NormalizesTheNextLineCharactersWhenDeclared(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var run = ReadDoc("1.1", Doc("<!ENTITY i \"a\u0085b\U00002028c\">", "&i;"), new RecordingResolver());

        await Assert.That(Flat(run)).IsEqualTo("<doc|T'a\nb\nc'|/doc");
    }

    [Test]
    public async Task InternalSubset_OfVersion11_TreatsEveryLineEndAsWhiteSpaceAndOneLineEnd(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var run = ReadDoc(
            "1.1",
            Doc("<!ENTITY\u0085j\r\u0085\"b\r\u0085c\rd\r\ne\"\u0085>\r\n", "&j;"),
            new RecordingResolver()
        );

        await Assert.That(run.Status).IsEqualTo(XmlReadStatus.Completed);
        await Assert.That(Flat(run)).IsEqualTo("<doc|T'b\nc\nd\ne'|/doc");
    }

    [Test]
    public async Task EntityValue_InTheInternalSubsetOfVersion10_KeepsTheNextLineCharacters(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var run = ReadDoc("1.0", Doc("<!ENTITY i \"a\u0085b\U00002028c\">", "&i;"), new RecordingResolver());

        await Assert.That(Flat(run)).IsEqualTo("<doc|T'a\u0085b\U00002028c'|/doc");
    }

    [Test]
    [Arguments("1.1")]
    [Arguments("1.0")]
    public async Task EntityValue_WithAReferenceToTheNextLineCharacter_IsNotNormalized(
        string document,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var run = ReadDoc(document, Doc("<!ENTITY i \"a&#x85;b&#x2028;c\">", "&i;"), new RecordingResolver());

        await Assert.That(Flat(run)).IsEqualTo("<doc|T'a\u0085b\U00002028c'|/doc");
    }

    [Test]
    [Arguments("1.1", "XML0002")]
    [Arguments("1.0", null)]
    public async Task InternalSubset_WithALiteralControlCharacter_FollowsTheVersion(
        string document,
        string? code,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var run = ReadDoc(document, "<!DOCTYPE doc [<!--\u0090-->]><doc/>", new RecordingResolver());

        await Assert.That(run.Code).IsEqualTo(code);
    }

    [Test]
    [Arguments("1.1", null)]
    [Arguments("1.0", "XML0009")]
    public async Task EntityValue_WithAReferenceToARestrictedCharacter_FollowsTheVersion(
        string document,
        string? code,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var run = ReadDoc(document, Doc("<!ENTITY i \"a&#x1;b\">", string.Empty), new RecordingResolver());

        await Assert.That(run.Code).IsEqualTo(code);
    }

    [Test]
    [Arguments("")]
    [Arguments(Decl11)]
    public async Task ExternalSubset_OfADocumentOfVersion11_UsesVersion11(
        string declaration,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var run = ReadDoc("1.1", SubsetDocument, Subset(declaration + "<!ENTITY i \"a\u0085b\"><!ENTITY r \"&#x1;\">"));

        await Assert.That(run.Status).IsEqualTo(XmlReadStatus.Completed);
        await Assert.That(Flat(run)).IsEqualTo("<doc|T'a\nb'|/doc");
    }

    [Test]
    public async Task ExternalSubset_OfADocumentOfVersion10_RejectsATextDeclarationOfVersion11(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var run = ReadDoc("1.0", SubsetDocument, Subset(Decl11 + "<!ENTITY i \"x\">"));

        await Assert.That(run.Code).IsEqualTo("XML0010");
    }

    [Test]
    [Arguments("", "a\u0085b")]
    [Arguments(Decl10, "a\u0085b")]
    [Arguments(Decl11, "a\nb")]
    public async Task ExternalParameterEntity_InADocumentOfVersion11_UsesItsOwnVersion(
        string declaration,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var run = ReadDoc(
            "1.1",
            Doc(ParameterDeclarations, "&i;"),
            Parameter(declaration + "<!ENTITY i \"a\u0085b\">")
        );

        await Assert.That(run.Status).IsEqualTo(XmlReadStatus.Completed);
        await Assert.That(Flat(run)).IsEqualTo($"<doc|T'{expected}'|/doc");
    }

    [Test]
    [Arguments("", "XML0009")]
    [Arguments(Decl11, null)]
    public async Task ExternalParameterEntity_WithAReferenceToARestrictedCharacter_FollowsItsOwnVersion(
        string declaration,
        string? code,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var run = ReadDoc(
            "1.1",
            Doc(ParameterDeclarations, string.Empty),
            Parameter(declaration + "<!ENTITY i \"&#x1;\">")
        );

        await Assert.That(run.Code).IsEqualTo(code);
    }

    [Test]
    public async Task ExternalParameterEntity_OfVersion11_InADocumentOfVersion10_IsXml0010(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var run = ReadDoc("1.0", Doc(ParameterDeclarations, string.Empty), Parameter(Decl11 + "<!ENTITY i \"x\">"));

        await Assert.That(run.Code).IsEqualTo("XML0010");
    }

    [Test]
    public async Task Entity_NestedInAnEntityOfVersion11_KeepsItsOwnVersion(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // e.ent (1.1) includes f.ent (1.0, no declaration): the inner entity keeps the next line character.
        var resolver = new RecordingResolver()
            .Add(EntityUri, LoaderHarness.Utf8(Decl11 + "a\u0085b&f;c\u0085d"))
            .Add("http://example.org/doc/f.ent", LoaderHarness.Utf8("x\u0085y"));

        var run = ReadDoc("1.1", Doc(ExternalE + "<!ENTITY f SYSTEM \"f.ent\">", "&e;"), resolver);

        await Assert.That(Flat(run)).IsEqualTo("<doc|T'a\nbx\u0085yc\nd'|/doc");
    }
}
