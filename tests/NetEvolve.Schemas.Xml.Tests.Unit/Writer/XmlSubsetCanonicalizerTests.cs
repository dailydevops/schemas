namespace NetEvolve.Schemas.Xml.Tests.Unit.Writer;

using System;
using System.Buffers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.Xml.Text.NameTable;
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

    // Includes the named elements, their attributes and no text, like the XPath subsets of the recommendations.
    private static Func<XmlNode, bool> Elements(params string[] locals) =>
        node =>
        {
            var element = node.Kind == XmlNodeKind.Attribute ? node.Parent : node;
            return !element.IsEmpty
                && element.Kind == XmlNodeKind.Element
                && Array.IndexOf(locals, element.Tree!.Names.GetString(element.Name.Local)) >= 0;
        };

    private const string Section22Input1 =
        "<n0:local xmlns:n0=\"foo:bar\" xmlns:n3=\"ftp://example.org\">\n   <n1:elem2 xmlns:n1=\"http://example.net\" xml:lang=\"en\">\n       <n3:stuff xmlns:n3=\"ftp://example.org\"/>\n   </n1:elem2>\n</n0:local>";

    private const string Section22Input2 =
        "<n2:pdu xmlns:n1=\"http://example.com\" xmlns:n2=\"http://foo.example\" xml:lang=\"fr\" xml:space=\"retain\">\n   <n1:elem2 xmlns:n1=\"http://example.net\" xml:lang=\"en\">\n       <n3:stuff xmlns:n3=\"ftp://example.org\"/>\n   </n1:elem2>\n</n2:pdu>";

    // Exclusive XML Canonicalization 1.0 section 2.1, input 2 (whitespace unwrapped from the spec's line breaks).
    [Test]
    public async Task Spec_ExclusiveSection21_Input2_CanonicalXmlRendersTheEnvelopeNamespace()
    {
        const string xml =
            "<n0:pdu xmlns:n0=\"http://a.example\">\n   <n1:elem1 xmlns:n1=\"http://b.example\">\n       content\n   </n1:elem1>\n</n0:pdu>";

        await Assert
            .That(Run(xml, Below("elem1"), XmlCanonicalizationMethod.Xml10))
            .IsEqualTo(
                "<n1:elem1 xmlns:n0=\"http://a.example\" xmlns:n1=\"http://b.example\">\n       content\n   </n1:elem1>"
            );
    }

    [Test]
    public async Task Spec_ExclusiveSection22_Input1_CanonicalXml() =>
        await Assert
            .That(Run(Section22Input1, Below("elem2"), XmlCanonicalizationMethod.Xml10))
            .IsEqualTo(
                "<n1:elem2 xmlns:n0=\"foo:bar\" xmlns:n1=\"http://example.net\" xmlns:n3=\"ftp://example.org\" xml:lang=\"en\">\n       <n3:stuff></n3:stuff>\n   </n1:elem2>"
            );

    [Test]
    public async Task Spec_ExclusiveSection22_Input2_CanonicalXml() =>
        await Assert
            .That(Run(Section22Input2, Below("elem2"), XmlCanonicalizationMethod.Xml10))
            .IsEqualTo(
                "<n1:elem2 xmlns:n1=\"http://example.net\" xmlns:n2=\"http://foo.example\" xml:lang=\"en\" xml:space=\"retain\">\n       <n3:stuff xmlns:n3=\"ftp://example.org\"></n3:stuff>\n   </n1:elem2>"
            );

    [Test]
    [Arguments(Section22Input1)]
    [Arguments(Section22Input2)]
    public async Task Spec_ExclusiveSection22_ExclusiveCanonicalizationIsIdenticalForBothInputs(string xml)
    {
        ArgumentNullException.ThrowIfNull(xml);

        await Assert
            .That(Run(xml, Below("elem2"), XmlCanonicalizationMethod.Exclusive10))
            .IsEqualTo(
                "<n1:elem2 xmlns:n1=\"http://example.net\" xml:lang=\"en\">\n       <n3:stuff xmlns:n3=\"ftp://example.org\"></n3:stuff>\n   </n1:elem2>"
            );
    }

    // Canonical XML 1.1 section 3.8 (document subsets and XML attributes). The DTD default xml:space="preserve" of the
    // example is written as an explicit attribute; the subset is selected by name instead of id().
    [Test]
    public async Task Spec_Xml11Section38_XmlBaseFixUpJoinsOmittedAncestorsAndInheritsXmlSpace()
    {
        const string xml =
            "<doc xmlns=\"http://www.ietf.org\" xmlns:w3c=\"http://www.w3.org\" xml:base=\"something/else\"><e1><e2 xmlns=\"\" xml:id=\"abc\" xml:base=\"bar/\" xml:space=\"preserve\"><e3 id=\"E3\" xml:base=\"foo\"/></e2></e1></doc>";

        await Assert
            .That(Run(xml, Elements("e1", "e3"), XmlCanonicalizationMethod.Xml11))
            .IsEqualTo(
                "<e1 xmlns=\"http://www.ietf.org\" xmlns:w3c=\"http://www.w3.org\" xml:base=\"something/else\"><e3 xmlns=\"\" id=\"E3\" xml:base=\"something/bar/foo\" xml:space=\"preserve\"></e3></e1>"
            );
    }

    [Test]
    public async Task Xml11_ExcludedOwnXmlBase_IsNotJoinedIntoTheFixedUpValue()
    {
        var actual = Run(
            "<a xml:base=\"http://ex.org/dir/\"><b xml:base=\"sub/\"/></a>",
            node => node.Kind == XmlNodeKind.Element && node.Tree!.Names.GetString(node.Name.Local) == "b",
            XmlCanonicalizationMethod.Xml11
        );

        await Assert.That(actual).IsEqualTo("<b xml:base=\"http://ex.org/dir/\"></b>");
    }

    [Test]
    public async Task Xml11_XmlBaseOnElementWithIncludedParent_IsKeptUnchanged()
    {
        var actual = Run(
            "<a xml:base=\"http://ex.org/dir/\"><b xml:base=\"sub/\"/></a>",
            static _ => true,
            XmlCanonicalizationMethod.Xml11
        );

        await Assert.That(actual).IsEqualTo("<a xml:base=\"http://ex.org/dir/\"><b xml:base=\"sub/\"></b></a>");
    }

    [Test]
    public async Task ExcludedAttribute_IsNotRendered()
    {
        var actual = Run(
            "<a x=\"1\" y=\"2\"/>",
            static node => node.Kind != XmlNodeKind.Attribute || node.Tree!.Names.GetString(node.Name.Local) == "y",
            XmlCanonicalizationMethod.Xml10
        );

        await Assert.That(actual).IsEqualTo("<a y=\"2\"></a>");
    }

    [Test]
    public async Task TextAndProcessingInstructions_AreEscapedAndRendered()
    {
        var actual = Run(
            "<a><?pi data?><?empty?>x&lt;&amp;&gt;</a>",
            static _ => true,
            XmlCanonicalizationMethod.Xml10
        );

        await Assert.That(actual).IsEqualTo("<a><?pi data?><?empty?>x&lt;&amp;&gt;</a>");
    }

    [Test]
    public async Task Canonicalize_NullPredicate_Throws() =>
        await Assert
            .That(() =>
                XmlSubsetCanonicalizer.Canonicalize(
                    XmlDocumentLoader.Load("<a/>".AsSpan()).Document,
                    null!,
                    XmlCanonicalizationMethod.Xml10,
                    new ArrayBufferWriter<byte>()
                )
            )
            .Throws<ArgumentNullException>();

    [Test]
    public async Task Canonicalize_NullOutput_Throws() =>
        await Assert
            .That(() =>
                XmlSubsetCanonicalizer.Canonicalize(
                    XmlDocumentLoader.Load("<a/>".AsSpan()).Document,
                    static _ => true,
                    XmlCanonicalizationMethod.Xml10,
                    null!
                )
            )
            .Throws<ArgumentNullException>();

    [Test]
    public async Task Canonicalize_EmptyRoot_Throws() =>
        await Assert
            .That(() =>
                XmlSubsetCanonicalizer.Canonicalize(
                    default,
                    static _ => true,
                    XmlCanonicalizationMethod.Xml10,
                    new ArrayBufferWriter<byte>()
                )
            )
            .Throws<ArgumentNullException>();

    [Test]
    [Arguments(XmlCanonicalizationMethod.None)]
    [Arguments((XmlCanonicalizationMethod)99)]
    public async Task Canonicalize_UnsupportedMethod_ThrowsForParameterMethod(XmlCanonicalizationMethod method) =>
        await Assert
            .That(() => Run("<a/>", static _ => true, method))
            .Throws<ArgumentOutOfRangeException>()
            .WithMessageContaining("(Parameter 'method')", StringComparison.Ordinal);

    [Test]
    public async Task Canonicalize_WithoutExclusiveMethodButPrefixes_Throws() =>
        await Assert
            .That(() => Run("<a/>", static _ => true, XmlCanonicalizationMethod.Xml10, "p"))
            .Throws<ArgumentOutOfRangeException>();

    // RFC 3986 section 5.2 reference resolution of the xml:base chain of omitted ancestors.
    [Test]
    [Arguments("http://h/a/b/c?x#f", "../d/./e/..", "http://h/a/d/")]
    [Arguments("http://h/a?q1", "", "http://h/a?q1")]
    [Arguments("http://h/a?q1", "?q2", "http://h/a?q2")]
    [Arguments("http://h/a/b", "/x/../y", "http://h/y")]
    [Arguments("http://h", "x", "http://h/x")]
    [Arguments("http://h/a", "//other/p", "http://other/p")]
    [Arguments("http://h/a", "ftp://z/q/./r#f", "ftp://z/q/r#f")]
    [Arguments("http://h/a", "#f", "http://h/a#f")]
    [Arguments("http://h/a/b/c", ".", "http://h/a/b/")]
    [Arguments("http://h/a/b/c", "..", "http://h/a/")]
    [Arguments("http://h/a/b", "../../../x", "http://h/x")]
    [Arguments("dir/a", "b", "dir/b")]
    public async Task Xml11_XmlBaseJoin_FollowsRfc3986(string outer, string inner, string expected)
    {
        ArgumentNullException.ThrowIfNull(outer);
        ArgumentNullException.ThrowIfNull(inner);

        var actual = Run(
            $"<a xml:base=\"{outer}\"><b xml:base=\"{inner}\"><c/></b></a>",
            Below("c"),
            XmlCanonicalizationMethod.Xml11
        );

        await Assert.That(actual).IsEqualTo($"<c xml:base=\"{expected}\"></c>");
    }

    [Test]
    public async Task Xml11_IncludedAncestorWithXmlBase_IsNotJoinedIntoTheOmittedDescendantBase()
    {
        var actual = Run(
            "<a xml:base=\"http://h/x/\"><b xml:base=\"y/\"><c/></b></a>",
            Without("b"),
            XmlCanonicalizationMethod.Xml11
        );

        await Assert.That(actual).IsEqualTo("<a xml:base=\"http://h/x/\"><c xml:base=\"y/\"></c></a>");
    }

    [Test]
    public async Task Xml11_OwnXmlBaseWithoutAncestorBase_IsKeptAndEmptyValueIsDropped()
    {
        await Assert
            .That(Run("<a><b xml:base=\"s/\"/></a>", Below("b"), XmlCanonicalizationMethod.Xml11))
            .IsEqualTo("<b xml:base=\"s/\"></b>");
        await Assert
            .That(Run("<a><b xml:base=\"\"/></a>", Below("b"), XmlCanonicalizationMethod.Xml11))
            .IsEqualTo("<b></b>");
    }

    [Test]
    public async Task Attributes_AreOrderedByCodePointNotByUtf16CodeUnit()
    {
        var actual = Run(
            "<a \U00010401=\"3\" \U00010400=\"2\" Ａ=\"1\" ab=\"5\" a=\"4\"/>",
            static _ => true,
            XmlCanonicalizationMethod.Xml10
        );

        await Assert.That(actual).IsEqualTo("<a a=\"4\" ab=\"5\" Ａ=\"1\" \U00010400=\"2\" \U00010401=\"3\"></a>");
    }

    [Test]
    public async Task AttributeAndTextControlCharacters_AreEscaped()
    {
        var actual = Run(
            "<a v=\"&#9;&#10;&#13;&quot;&lt;&amp;&gt;\">&#13;\"&gt;</a>",
            static _ => true,
            XmlCanonicalizationMethod.Xml10
        );

        await Assert.That(actual).IsEqualTo("<a v=\"&#x9;&#xA;&#xD;&quot;&lt;&amp;>\">&#xD;\"&gt;</a>");
    }

    [Test]
    public async Task Exclusive_DefaultNamespaceAndAttributePrefixes_AreRendered()
    {
        await Assert
            .That(Run("<a xmlns=\"urn:d\"><b/></a>", Below("b"), XmlCanonicalizationMethod.Exclusive10, "#default"))
            .IsEqualTo("<b xmlns=\"urn:d\"></b>");
        await Assert
            .That(
                Run(
                    "<a xmlns:p=\"urn:p\" xml:lang=\"en\"><b p:x=\"1\"/></a>",
                    static _ => true,
                    XmlCanonicalizationMethod.Exclusive10WithComments
                )
            )
            .IsEqualTo("<a xml:lang=\"en\"><b xmlns:p=\"urn:p\" p:x=\"1\"></b></a>");
    }

    [Test]
    public async Task Xml11WithComments_KeepsCommentsAndFixesUpXmlBase()
    {
        var below = Below("b");
        var actual = Run(
            "<a xml:base=\"http://h/\"><!--c--><b/></a>",
            node => node.Kind == XmlNodeKind.Comment || below(node),
            XmlCanonicalizationMethod.Xml11WithComments
        );

        await Assert.That(actual).IsEqualTo("<!--c--><b xml:base=\"http://h/\"></b>");
    }

    [Test]
    public async Task Inclusive_OmittedMiddleElementWithOrdinaryAttributes_DoesNotInheritThem()
    {
        var actual = Run("<a q=\"1\"><b r=\"2\"><c/></b></a>", Without("b"), XmlCanonicalizationMethod.Xml10);

        await Assert.That(actual).IsEqualTo("<a q=\"1\"><c></c></a>");
    }

    [Test]
    public async Task Exclusive_UndeclaredInclusivePrefix_IsIgnored()
    {
        var actual = Run("<a><b/></a>", Below("b"), XmlCanonicalizationMethod.Exclusive10, "zz");

        await Assert.That(actual).IsEqualTo("<b></b>");
    }

    [Test]
    public async Task Canonicalize_VeryDeepTree_DoesNotOverflowTheStack(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        const int depth = 200_000;
        var names = new SpanInterningNameTable(1000);
        var name = names.Intern("", "a", "");
        using var builder = new XmlTreeBuilder(names);
        for (var i = 0; i < depth; i++)
        {
            builder.StartElement(name, default);
        }

        for (var i = 0; i < depth; i++)
        {
            builder.EndElement(name);
        }

        var tree = builder.Complete();
        var buffer = new ArrayBufferWriter<byte>();

        XmlSubsetCanonicalizer.Canonicalize(tree.Document, static _ => true, XmlCanonicalizationMethod.Xml10, buffer);

        // Every level renders "<a>" and "</a>".
        await Assert.That(buffer.WrittenCount).IsEqualTo(depth * 7);
    }
}
