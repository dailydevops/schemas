namespace NetEvolve.Schemas.Xml.Tests.Unit.Dtd.Declarations;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Dtd.Declarations;
using NetEvolve.Schemas.Xml.Dtd.External.Subset;
using NetEvolve.Schemas.Xml.Limits;
using NetEvolve.Schemas.Xml.Reader.References;
using NetEvolve.Schemas.Xml.Tests.Unit.Dtd.External.Loader;
using NetEvolve.Schemas.Xml.Tests.Unit.Dtd.External.Subset;
using NetEvolve.Schemas.Xml.Text.CharClasses;

/// <summary>
/// The names of references (productions 68 and 69) follow the name edition. The declared names are valid in both
/// editions; only the referenced name carries U+0132, a Fifth Edition name character outside every Appendix B class.
/// </summary>
public class NameEditionReferenceTests
{
    private const string Ij = "\u0132";

    [Test]
    public async Task TryParseReference_NameOnlyTheFifthEditionAllows_FollowsTheEdition(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var text = "&a" + Ij + ";";

        var fifth = XmlReferenceResolver.TryParseReference(text, out _, out _);
        var second = XmlReferenceResolver.TryParseReference(text, out _, out _, NameEdition.Xml10SecondEdition);

        await Assert.That(fifth).IsEqualTo(XmlErrorCodes.XML0008);
        await Assert.That(second).IsEqualTo(XmlErrorCodes.XML0016);
    }

    [Test]
    [Arguments("<!ENTITY e 'x&a" + Ij + ";'>")]
    public async Task InternalSubset_ReferenceInAnEntityValue_FollowsTheEdition(
        string subset,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(subset);

        await Assert.That(Internal(subset, NameEdition.Xml10FifthEdition)).IsNull();
        await Assert.That(Internal(subset, NameEdition.Xml10SecondEdition)).IsNotNull();
    }

    [Test]
    [Arguments("<!ENTITY % p 'x'>%p" + Ij + ";")]
    [Arguments("<!ENTITY % p 'x'><!ENTITY e 'a%p" + Ij + ";'>")]
    [Arguments("<!ENTITY % p 'x'><!ENTITY e 'a&b" + Ij + ";'>")]
    [Arguments("<!ENTITY % p 'x'>\n%p" + Ij + ";\n<!ELEMENT a ANY>")]
    public async Task ExternalSubset_ReferenceName_FollowsTheEdition(string subset, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(subset);

        await Assert.That(External(subset, NameEdition.Xml10FifthEdition)).IsNull();
        await Assert.That(External(subset, NameEdition.Xml10SecondEdition)).IsNotNull();
    }

    [Test]
    public async Task XmlId_ValueOnlyTheFifthEditionAllows_FollowsTheEdition(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var xml = "<a xml:id='b" + Ij + "'/>";
        var options = XmlReaderOptions.Default.WithXmlId(true);

        await Assert.That(Code(options, xml)).IsNull();
        await Assert.That(Code(options.WithNameEdition(NameEdition.Xml10SecondEdition), xml)).IsEqualTo("XML8001");
    }

    private static string? Internal(string subset, NameEdition edition)
    {
        var info = new XmlDoctypeInfo("a".AsSpan(), default, default, subset.AsSpan());

        return DtdSubsetParser.Parse(in info, XmlReaderLimits.Default, null, null, edition, out _)?.Alias;
    }

    private static string? External(string subset, NameEdition edition)
    {
        var limits = XmlReaderLimits.Default;
        var reader = new ExternalSubsetReader(LoaderHarness.Open(SubsetHarness.Serving(subset)), limits);
        var info = new XmlDoctypeInfo("a".AsSpan(), default, "ext.dtd".AsSpan(), default);

        return DtdSubsetParser.Parse(in info, limits, reader, SubsetHarness.DocumentUri, edition, out _)?.Alias;
    }

    private static string? Code(XmlReaderOptions options, string xml)
    {
        try
        {
            _ = NetEvolve.Schemas.Xml.Model.Loading.XmlDocumentLoader.Load(xml.AsSpan(), options);
            return null;
        }
        catch (XmlParseException exception)
        {
            return exception.Diagnostic?.Code.Alias ?? "unknown";
        }
    }
}
