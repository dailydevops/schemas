namespace NetEvolve.Schemas.Xml.Tests.Unit.Writer;

using System;
using System.Buffers;
using System.Text;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.Xml.Writer;

/// <summary>Pins the canonicalization of document subsets against the node-set rules of the three recommendations.</summary>
public class XmlSubsetCanonicalizerTests
{
    private static string Run(
        string xml,
        Func<XmlNode, bool> included,
        XmlCanonicalizationMethod method,
        params string[] inclusivePrefixes
    )
    {
        var tree = XmlDocumentLoader.Load(xml.AsSpan());
        var buffer = new ArrayBufferWriter<byte>();
        XmlSubsetCanonicalizer.Canonicalize(
            tree.Document,
            included,
            method,
            buffer,
            inclusivePrefixes.Length == 0 ? null : inclusivePrefixes
        );

        return new UTF8Encoding(false).GetString(buffer.WrittenSpan);
    }

    // Includes every node that is, or lies below, an element with the given local name.
    private static Func<XmlNode, bool> Below(string local) =>
        node =>
        {
            for (var n = node; !n.IsEmpty; n = n.Parent)
            {
                if (n.Kind == XmlNodeKind.Element && n.Tree!.Names.GetString(n.Name.Local) == local)
                {
                    return true;
                }
            }

            return false;
        };

    // Excludes the elements with the given local name but keeps everything else.
    private static Func<XmlNode, bool> Without(string local) =>
        node => !(node.Kind == XmlNodeKind.Element && node.Tree!.Names.GetString(node.Name.Local) == local);

    [Test]
    public async Task Inclusive_SubtreeOfInnerElement_RendersInheritedNamespacesAndSortsAttributes()
    {
        var actual = Run(
            "<a xmlns=\"urn:a\" xmlns:p=\"urn:p\"><b><c z=\"2\" p:x=\"1\">t&amp;&gt;</c></b></a>",
            Below("c"),
            XmlCanonicalizationMethod.Xml10
        );

        await Assert.That(actual).IsEqualTo("<c xmlns=\"urn:a\" xmlns:p=\"urn:p\" z=\"2\" p:x=\"1\">t&amp;&gt;</c>");
    }

    [Test]
    public async Task Inclusive_OmittedMiddleElement_DoesNotRepeatNamespacesOfTheIncludedAncestor()
    {
        var actual = Run("<a xmlns=\"urn:a\"><b><c/></b></a>", Without("b"), XmlCanonicalizationMethod.Xml10);

        await Assert.That(actual).IsEqualTo("<a xmlns=\"urn:a\"><c></c></a>");
    }

    [Test]
    public async Task Inclusive_DefaultNamespaceUndeclaration_RendersEmptyDefaultNamespace()
    {
        var actual = Run("<a xmlns=\"urn:a\"><b xmlns=\"\"/></a>", static _ => true, XmlCanonicalizationMethod.Xml10);

        await Assert.That(actual).IsEqualTo("<a xmlns=\"urn:a\"><b xmlns=\"\"></b></a>");
    }

    [Test]
    public async Task Inclusive_XmlLangAndSpaceOfOmittedAncestors_AreInherited()
    {
        var actual = Run(
            "<a xml:lang=\"en\" xml:space=\"preserve\"><b xml:lang=\"de\"><c/></b></a>",
            Below("c"),
            XmlCanonicalizationMethod.Xml10
        );

        await Assert.That(actual).IsEqualTo("<c xml:lang=\"de\" xml:space=\"preserve\"></c>");
    }

    [Test]
    public async Task Xml10_XmlIdOfOmittedAncestor_IsInherited()
    {
        var actual = Run("<a xml:id=\"i\"><c/></a>", Below("c"), XmlCanonicalizationMethod.Xml10);

        await Assert.That(actual).IsEqualTo("<c xml:id=\"i\"></c>");
    }

    [Test]
    public async Task Xml11_XmlIdOfOmittedAncestor_IsNotInherited()
    {
        var actual = Run("<a xml:id=\"i\" xml:lang=\"en\"><c/></a>", Below("c"), XmlCanonicalizationMethod.Xml11);

        await Assert.That(actual).IsEqualTo("<c xml:lang=\"en\"></c>");
    }

    [Test]
    public async Task Xml11_XmlBaseOfOmittedAncestors_IsJoinedIntoOneValue()
    {
        var actual = Run(
            "<a xml:base=\"http://ex.org/dir/a/\"><b xml:base=\"../sub/\"><c xml:base=\"f.xml\"/></b></a>",
            Below("c"),
            XmlCanonicalizationMethod.Xml11
        );

        await Assert.That(actual).IsEqualTo("<c xml:base=\"http://ex.org/dir/sub/f.xml\"></c>");
    }

    [Test]
    public async Task Exclusive_OmittedAncestors_RenderOnlyVisiblyUtilizedNamespaces()
    {
        var actual = Run(
            "<a xmlns:p=\"urn:p\" xmlns:q=\"urn:q\"><p:b><c/></p:b></a>",
            Below("b"),
            XmlCanonicalizationMethod.Exclusive10
        );

        await Assert.That(actual).IsEqualTo("<p:b xmlns:p=\"urn:p\"><c></c></p:b>");
    }

    [Test]
    public async Task Exclusive_InclusiveNamespacePrefixes_AreRenderedOnTheSubsetRoot()
    {
        var actual = Run(
            "<a xmlns:p=\"urn:p\" xmlns:q=\"urn:q\"><p:b><c/></p:b></a>",
            Below("b"),
            XmlCanonicalizationMethod.Exclusive10,
            "q"
        );

        await Assert.That(actual).IsEqualTo("<p:b xmlns:p=\"urn:p\" xmlns:q=\"urn:q\"><c></c></p:b>");
    }

    [Test]
    public async Task Exclusive_XmlAttributesOfOmittedAncestors_AreNotInherited()
    {
        var actual = Run("<a xml:lang=\"en\"><c/></a>", Below("c"), XmlCanonicalizationMethod.Exclusive10);

        await Assert.That(actual).IsEqualTo("<c></c>");
    }

    [Test]
    public async Task Comments_AreKeptOnlyByTheWithCommentsMethods()
    {
        const string xml = "<!--p--><a><!--in--><b/></a><!--e-->";

        await Assert
            .That(Run(xml, static _ => true, XmlCanonicalizationMethod.Xml10WithComments))
            .IsEqualTo("<!--p-->\n<a><!--in--><b></b></a>\n<!--e-->");
        await Assert.That(Run(xml, static _ => true, XmlCanonicalizationMethod.Xml10)).IsEqualTo("<a><b></b></a>");
    }

    [Test]
    public async Task Canonicalize_WithoutExclusiveMethodButPrefixes_Throws() =>
        await Assert
            .That(() => Run("<a/>", static _ => true, XmlCanonicalizationMethod.Xml10, "p"))
            .Throws<ArgumentOutOfRangeException>();
}
