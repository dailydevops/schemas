namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Documents;

using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Dtd.Contracts;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Context;

/// <summary>Pins <c>dtd-validation</c> and <c>strip-space</c> of a document load (#2986, slice 2).</summary>
public class DocumentLoadDtdAndSpaceTests
{
    private const string Uri = "urn:test:doc.xml";
    private const string DtdUri = "urn:test:doc.dtd";

    private const string ValidDoc = "<!DOCTYPE a [<!ELEMENT a (b)><!ELEMENT b EMPTY>]><a><b/></a>";
    private const string InvalidDoc = "<!DOCTYPE a [<!ELEMENT a (b)><!ELEMENT b EMPTY>]><a><c/></a>";
    private const string DefaultedDoc = "<!DOCTYPE a [<!ELEMENT a EMPTY><!ATTLIST a x CDATA \"dv\">]><a/>";
    private const string NoDoctypeDoc = "<a><b/></a>";
    private const string SpaceDoc = "<a> <b/> <c>x</c> <d xml:space=\"preserve\"> </d></a>";

    private static readonly XPathDocumentLoadOptions Validating = XPathDocumentLoadOptions.Default.WithDtdValidation(
        true
    );

    private static XmlDocumentTree? Load(
        DocumentsHarness.FakeResolver resolver,
        XPathDocumentLoadOptions options,
        DocumentPool? pool = null,
        XmlReaderOptions? reader = null
    ) =>
        (pool ?? new DocumentPool()).GetDocument(resolver, Uri, null, Uri, reader ?? XmlReaderOptions.Default, options);

    private static int WhitespaceTextNodes(XmlNode node)
    {
        var count = 0;
        for (var child = node.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            if (child.Kind == XmlNodeKind.Text && child.StringValue.AsSpan().Trim().IsEmpty)
            {
                count++;
            }
            else if (child.Kind == XmlNodeKind.Element)
            {
                count += WhitespaceTextNodes(child);
            }
        }

        return count;
    }

    [Test]
    public async Task DtdValidation_AValidDocument_Loads()
    {
        var resolver = new DocumentsHarness.FakeResolver().Add(Uri, ValidDoc);

        var tree = Load(resolver, Validating);

        await Assert.That(tree).IsNotNull();
        await Assert.That(resolver.Calls).IsEqualTo(1);
    }

    [Test]
    public async Task DtdValidation_AnInvalidDocument_FailsTheLoad()
    {
        var resolver = new DocumentsHarness.FakeResolver().Add(Uri, InvalidDoc);

        await Assert.That(Load(resolver, Validating)).IsNull();
    }

    [Test]
    public async Task DtdValidation_NoDoctype_FailsTheLoad_AndDefaultOptionsLoadTheSameBytes()
    {
        var resolver = new DocumentsHarness.FakeResolver().Add(Uri, NoDoctypeDoc);

        await Assert.That(Load(resolver, Validating)).IsNull();
        await Assert.That(Load(resolver, XPathDocumentLoadOptions.Default)).IsNotNull();
    }

    [Test]
    public async Task DtdValidation_AddsTheDefaultedAttributes()
    {
        var resolver = new DocumentsHarness.FakeResolver().Add(Uri, DefaultedDoc);

        var tree = Load(resolver, Validating);

        await Assert.That(tree).IsNotNull();
        await Assert.That(DefaultOf(tree)).IsEqualTo("dv");
    }

    private static string? DefaultOf(XmlDocumentTree tree)
    {
        for (var child = tree.Document.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            if (child.Kind == XmlNodeKind.Element)
            {
                return child.FirstAttribute.IsEmpty ? null : child.FirstAttribute.StringValue;
            }
        }

        return null;
    }

    [Test]
    public async Task DtdValidation_AnExternalSubset_IsNeverRequested_AndTheLoadFails()
    {
        var resolver = new DocumentsHarness.FakeResolver()
            .Add(Uri, "<!DOCTYPE a SYSTEM \"" + DtdUri + "\"><a/>")
            .Add(DtdUri, "<!ELEMENT a EMPTY>");
        var reader = XmlReaderOptions.Default.WithExternalAccess(
            DtdValidationOptions.Default.WithResolver(resolver).WithAllowExternalSubset(true)
        );

        var tree = Load(resolver, Validating, reader: reader);

        await Assert.That(tree).IsNull();
        await Assert.That(resolver.Calls).IsEqualTo(1);
    }

    [Test]
    public async Task DtdValidation_TheEntityExpansionLimitOfTheHostStillApplies()
    {
        const string bomb =
            "<!DOCTYPE a [<!ELEMENT a (#PCDATA)><!ENTITY x \"0123456789\"><!ENTITY y \"&x;&x;&x;&x;&x;&x;&x;&x;&x;&x;\">]><a>&y;&y;&y;&y;&y;</a>";
        var resolver = new DocumentsHarness.FakeResolver().Add(Uri, bomb);
        var small = XmlReaderOptions.Default.WithLimits(XmlReaderLimits.Default.WithMaxEntityExpansionCharacters(100));

        await Assert.That(Load(resolver, Validating, reader: small)).IsNull();
        await Assert.That(Load(resolver, Validating)).IsNotNull();
    }

    [Test]
    public async Task DtdValidation_DoesNotShareAPooledTreeWithAPlainLoad()
    {
        var resolver = new DocumentsHarness.FakeResolver().Add(Uri, NoDoctypeDoc);
        var pool = new DocumentPool();

        var plain = Load(resolver, XPathDocumentLoadOptions.Default, pool);
        var validated = Load(resolver, Validating, pool);

        await Assert.That(plain).IsNotNull();
        await Assert.That(validated).IsNull();
    }

    [Test]
    [Arguments(XPathSpaceStripping.Conditional, 4, 1)]
    [Arguments(XPathSpaceStripping.None, 4, 0)]
    [Arguments(XPathSpaceStripping.All, 1, 0)]
    public async Task StripSpace_AppliesTheValueAndTheHostFilterOnlyForConditional(
        XPathSpaceStripping value,
        int whitespaceNodes,
        int filterCalls
    )
    {
        var resolver = new DocumentsHarness.FakeResolver().Add(Uri, SpaceDoc);
        var calls = 0;
        var pool = new DocumentPool
        {
            Filter = tree =>
            {
                calls++;
                return tree;
            },
        };

        var tree = Load(resolver, XPathDocumentLoadOptions.Default.WithStripSpace(value), pool);

        await Assert.That(tree).IsNotNull();
        await Assert.That(WhitespaceTextNodes(tree!.Document)).IsEqualTo(whitespaceNodes);
        await Assert.That(calls).IsEqualTo(filterCalls);
    }

    [Test]
    public async Task StripSpace_All_KeepsTheTextOfMixedContent()
    {
        var resolver = new DocumentsHarness.FakeResolver().Add(Uri, "<a> x <b/> </a>");

        var tree = Load(resolver, XPathDocumentLoadOptions.Default.WithStripSpace(XPathSpaceStripping.All));

        await Assert.That(tree).IsNotNull();
        await Assert.That(tree!.Document.StringValue).IsEqualTo(" x ");
    }

    [Test]
    public async Task StripSpace_DifferentValues_DoNotShareAPooledTree()
    {
        var resolver = new DocumentsHarness.FakeResolver().Add(Uri, SpaceDoc);
        var pool = new DocumentPool();

        var none = Load(resolver, XPathDocumentLoadOptions.Default.WithStripSpace(XPathSpaceStripping.None), pool);
        var all = Load(resolver, XPathDocumentLoadOptions.Default.WithStripSpace(XPathSpaceStripping.All), pool);

        await Assert.That(WhitespaceTextNodes(none!.Document)).IsEqualTo(4);
        await Assert.That(WhitespaceTextNodes(all!.Document)).IsEqualTo(1);
    }

    [Test]
    public async Task RetainLocation_IsAcceptedAndLoadsTheSameTree()
    {
        var resolver = new DocumentsHarness.FakeResolver().Add(Uri, SpaceDoc);

        var tree = Load(resolver, XPathDocumentLoadOptions.Default.WithRetainLocation(true));

        await Assert.That(tree).IsNotNull();
        await Assert.That(WhitespaceTextNodes(tree!.Document)).IsEqualTo(4);
    }

    [Test]
    public async Task StripSpace_All_KeepsCommentsInstructionsNamespacesAndDefaultedSpace()
    {
        const string xml =
            "<?pi data?><a xmlns:n=\"urn:test:n\" xml:space=\"preserve\"> <!--c--> <b xml:space=\"default\"> <c/> <![CDATA[ ]]> </b><?x y?> </a>";
        var resolver = new DocumentsHarness.FakeResolver().Add(Uri, xml);

        var tree = Load(resolver, XPathDocumentLoadOptions.Default.WithStripSpace(XPathSpaceStripping.All));

        await Assert.That(tree).IsNotNull();
        var a = tree!.Document.FirstChild.NextSibling;
        await Assert.That(a.Kind).IsEqualTo(XmlNodeKind.Element);
        await Assert.That(a.FirstNamespace.IsEmpty).IsFalse();

        // Within xml:space="preserve" the whitespace stays (before the comment, after it, and around the instruction); the
        // element b resets the scope to default, so only the one of its children is stripped.
        await Assert.That(WhitespaceTextNodes(a)).IsEqualTo(3);
    }

    [Test]
    public async Task StripSpace_All_KeepsTheCommentsAroundTheDocumentElement()
    {
        var resolver = new DocumentsHarness.FakeResolver().Add(Uri, "<!--before--><a> </a><!--after-->");

        var tree = Load(resolver, XPathDocumentLoadOptions.Default.WithStripSpace(XPathSpaceStripping.All));

        await Assert.That(tree).IsNotNull();
        await Assert.That(tree!.Document.FirstChild.Kind).IsEqualTo(XmlNodeKind.Comment);
        await Assert.That(WhitespaceTextNodes(tree.Document)).IsEqualTo(0);
    }

    [Test]
    public async Task DtdValidation_AMalformedDocument_FailsTheLoad()
    {
        var resolver = new DocumentsHarness.FakeResolver().Add(Uri, "<!DOCTYPE a [<!ELEMENT a EMPTY>]><a>");

        await Assert.That(Load(resolver, Validating)).IsNull();
    }
}
