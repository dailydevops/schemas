namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Documents;

using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>unparsed-entity-uri</c> and <c>unparsed-entity-public-id</c> (XSLT 2.0, 16.6.3 and 16.6.4; XSLT 3.0, 20.4): the system and
/// public identifier of an unparsed entity of the document type of the document that holds the context node or the second argument,
/// the empty string for an unknown name, and visible only with the XSLT 2.0 host flag (#44).
/// </summary>
public class UnparsedEntityTests
{
    private const string Xml =
        "<!DOCTYPE doc [<!NOTATION gif SYSTEM \"image/gif\"><!ENTITY pic SYSTEM \"pic.gif\" NDATA gif>"
        + "<!ENTITY pub PUBLIC \"-//PUB\" \"pub.gif\" NDATA gif><!ENTITY text \"parsed\">]><doc><a/></doc>";

    private const XPathHostRequirements Host = XPathHostRequirements.Xslt20Host;

    [Test]
    [Arguments("unparsed-entity-uri('pic')", "string:pic.gif")]
    [Arguments("unparsed-entity-uri('pub')", "string:pub.gif")]
    [Arguments("unparsed-entity-public-id('pub')", "string:-//PUB")]
    [Arguments("unparsed-entity-public-id('pic')", "string:")]
    [Arguments("unparsed-entity-uri('missing')", "string:")]
    [Arguments("unparsed-entity-public-id('missing')", "string:")]
    [Arguments("unparsed-entity-uri('text')", "string:")]
    public async Task Call_WithTheDocumentAsContextItem_ReadsTheDeclaration(string expression, string expected) =>
        await Assert.That(DocumentsHarness.Run(expression, contextXml: Xml, host: Host)).IsEqualTo(expected);

    [Test]
    public async Task Call_WithAnInnerContextNode_ReadsTheDocumentOfTheNode() =>
        await Assert
            .That(DocumentsHarness.Run("/doc/a/unparsed-entity-uri('pic')", contextXml: Xml, host: Host))
            .IsEqualTo("string:pic.gif");

    [Test]
    public async Task Call_WithTheDocumentAsSecondArgument_ReadsTheDeclaration() =>
        await Assert
            .That(
                DocumentsHarness.Run(
                    "unparsed-entity-uri('pic', /)",
                    contextXml: Xml,
                    version: XPathVersion.V30,
                    host: Host
                )
            )
            .IsEqualTo("string:pic.gif");

    [Test]
    public async Task Call_WithoutDtdProcessing_ReturnsTheEmptyString()
    {
        using var context = new XPathEvaluationContext();
        context.SetContextItem(XdmItem.FromNode(new XPathNode(XmlDocumentLoader.Load(Xml.AsSpan()).Document)));

        await Assert.That(DocumentsHarness.Run("unparsed-entity-uri('pic')", context, host: Host)).IsEqualTo("string:");
    }

    [Test]
    public async Task Call_WithoutAContextItem_RaisesXpdy0002() =>
        await Assert.That(DocumentsHarness.Run("unparsed-entity-uri('pic')", host: Host)).IsEqualTo("error:XPDY0002");

    [Test]
    [Arguments("unparsed-entity-uri('pic')")]
    [Arguments("unparsed-entity-public-id('pub')")]
    public async Task Call_WithoutTheXslt20HostFlag_IsUnknown(string expression) =>
        await Assert.That(DocumentsHarness.Run(expression, contextXml: Xml)).IsEqualTo("error:XPST0017");
}
